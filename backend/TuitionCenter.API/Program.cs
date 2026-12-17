// Entry point of the Tuition Center API.
//
// Layers (each is its own project):
//   TuitionCenter.API  -> controllers, middleware, startup         (this project)
//   TuitionCenter.BAL  -> business rules and validation: one XxxBAL class per feature
//   TuitionCenter.DAL  -> XxxDAL classes calling stored procedures (ADO.NET); EF only for migrations/seed
// A request flows XxxController -> XxxBAL -> XxxDAL -> stored procedure -> MySQL.
// See backend/ARCHITECTURE.md for details.

using TuitionCenter.API.Extensions;
using TuitionCenter.API.Infrastructure;
using TuitionCenter.API.Middleware;
using TuitionCenter.BAL;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Interfaces;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Data;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Tuition")
    ?? throw new InvalidOperationException("Configure the Tuition connection string using a secret store or environment variable.");

// "dotnet run -- --inspect-db" lists the database tables and exits.
if (args.Contains("--inspect-db", StringComparer.OrdinalIgnoreCase))
{
    await DatabaseSetup.PrintTablesAsync(connectionString);
    return;
}

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Configure Jwt:Key using a secret store or environment variable.");

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Centre-local time settings used by attendance (time zone, late-after time, teacher edit window).
CentreClock.Configure(
    builder.Configuration["Centre:TimeZone"],
    builder.Configuration["Centre:TeacherLateAfter"],
    builder.Configuration.GetValue<int?>("Centre:TeacherEditWindowDays"));

// ---- Services ----
builder.Services.AddDataAccessLayer(connectionString);   // DAL: XxxDAL classes + stored procedures
builder.Services.AddBusinessLayer();                      // BAL: XxxBAL classes (business rules)
builder.Services.AddScoped<IPasswordResetNotifier, PasswordResetNotifier>();
builder.Services.AddSingleton<IUploadStorage, UploadFileStore>();

builder.Services.AddControllers();
builder.Services.AddApiRateLimits();
builder.Services.AddFrontendCors(builder.Configuration);
builder.Services.AddJwtAuthentication(jwtKey);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---- HTTP pipeline (order matters) ----
var app = builder.Build();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseCors();
app.UseRateLimiter();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseMiddleware<AuditMiddleware>();   // after authentication, so it knows who made the request
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new
{
    success = true,
    message = "API is running",
    data = new { status = "healthy" },
    errors = Array.Empty<string>(),
}));

// Apply database migrations; in Development also add demo data (see DatabaseSetup).
await DatabaseSetup.MigrateAndSeedAsync(app.Services, seedDemoData: app.Environment.IsDevelopment());

// Install the stored procedures from TuitionCenter.DAL/StoredProcedures/*.sql (dropped and re-created each start).
var procedures = await StoredProcedureDeployer.DeployAsync(connectionString);
app.Logger.LogInformation("Deployed {Count} stored procedures", procedures);

app.Run();
