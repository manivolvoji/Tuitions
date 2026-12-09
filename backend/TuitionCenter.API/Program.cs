using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;
using TuitionManagement.API.Data;
using TuitionManagement.API.Models;
using TuitionManagement.API.BAL;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
if (args.Contains("--inspect-db", StringComparer.OrdinalIgnoreCase))
{
    var cs = builder.Configuration.GetConnectionString("Tuition") ?? throw new InvalidOperationException("MySQL connection is not configured.");
    await using var dbConnection = new MySqlConnection(cs);
    await dbConnection.OpenAsync();
    await using var command = new MySqlCommand("SELECT TABLE_NAME FROM information_schema.tables WHERE table_schema = DATABASE() ORDER BY TABLE_NAME", dbConnection);
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync()) Console.WriteLine(reader.GetString(0));
    return;
}
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Configure Jwt:Key using a secret store or environment variable.");
var connection = builder.Configuration.GetConnectionString("Tuition") ?? throw new InvalidOperationException("Configure the Tuition connection string using a secret store or environment variable.");
builder.Services.AddDbContext<TuitionDbContext>(o => o.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36)), mysql => mysql.MigrationsHistoryTable("tuition_ef_migrations_history")));
builder.Services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<TeacherManagementService>();
builder.Services.AddScoped<ClassManagementService>();
builder.Services.AddScoped<SubjectManagementService>();
builder.Services.AddScoped<StudentPortalService>();
builder.Services.AddScoped<TeacherPortalService>();
builder.Services.AddScoped<TimetableManagementService>();
builder.Services.AddScoped<ExaminationService>();
builder.Services.AddScoped<FeeManagementService>();
builder.Services.AddScoped<EnquiryService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<StudyMaterialService>();
builder.Services.AddScoped<OnlineClassService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<TeacherAttendanceService>();
CentreClock.Configure(builder.Configuration["Centre:TimeZone"], builder.Configuration["Centre:TeacherLateAfter"], builder.Configuration.GetValue<int?>("Centre:TeacherEditWindowDays"));
builder.Services.AddScoped<CoreWorkflowService>();
builder.Services.AddScoped<IPasswordResetNotifier, PasswordResetNotifier>();
builder.Services.AddSingleton<SafeUploadStore>();
builder.Services.AddControllers();
builder.Services.AddRateLimiter(options => options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
    partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
    factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true })));
builder.Services.AddRateLimiter(options => options.AddPolicy("password-recovery", context => RateLimitPartition.GetFixedWindowLimiter(
    partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
    factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true })));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"]).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => { o.TokenValidationParameters = new TokenValidationParameters { ValidateIssuerSigningKey=true,IssuerSigningKey=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),ValidateIssuer=false,ValidateAudience=false,ClockSkew=TimeSpan.FromSeconds(30),RoleClaimType=ClaimTypes.Role,NameClaimType=ClaimTypes.NameIdentifier }; });
builder.Services.AddAuthorization(o => { foreach(var role in new[]{"Admin","Teacher","Student"}) o.AddPolicy(role,p=>p.RequireRole(role)); o.AddPolicy("AdminOrTeacher",p=>p.RequireRole("Admin","Teacher")); }); builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen();
var app = builder.Build();
app.Use(async (ctx,next) => { try { await next(); } catch (Exception ex) { app.Logger.LogError(ex,"Unhandled request failure"); ctx.Response.StatusCode=500; await ctx.Response.WriteAsJsonAsync(new {success=false,message="An unexpected error occurred",data=(object?)null,errors=Array.Empty<string>()}); } });
app.UseCors(); app.UseRateLimiter(); if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseAuthentication();
app.Use(async (context, next) =>
{
    await next();
    if (context.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE")) return;
    try
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TuitionDbContext>();
        int? actor = int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
        var entityId = context.Request.RouteValues.TryGetValue("id", out var routeId) ? routeId?.ToString() : null;
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actor,
            Action = context.Request.Method,
            Entity = context.Request.Path.Value is { Length: > 0 } path ? path[..Math.Min(path.Length, 255)] : "unknown",
            EntityId = entityId is { Length: > 100 } ? entityId[..100] : entityId,
            Details = $"HTTP {context.Response.StatusCode}",
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(CancellationToken.None);
    }
    catch (Exception ex) { app.Logger.LogError(ex, "Could not write the HTTP audit event"); }
});
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health",()=>Results.Ok(new {success=true,message="API is running",data=new {status="healthy"},errors=Array.Empty<string>()}));
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TuitionDbContext>();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment() && !await db.Users.AnyAsync())
    {
        var classes = new[] { "Nursery", "LKG", "UKG", "Class 1", "Class 2", "Class 3", "Class 4", "Class 5", "Class 6", "Class 7", "Class 8", "Class 9", "Class 10" }
            .Select((name, index) => new ClassRoom { Name = name, Section = "A", AcademicYear = "2026-27", Capacity = index < 3 ? 20 : 30 }).ToArray();
        db.Classes.AddRange(classes);
        db.Subjects.AddRange(new[] { "English", "Telugu", "Hindi", "Mathematics", "Science", "Physics", "Chemistry", "Biology", "Social Studies", "Computer Science" }.Select(name => new Subject { Name = name }));
        var admin = new AppUser { Email = "admin@brightpath.local", PasswordHash = BCrypt.Net.BCrypt.HashPassword("BrightPath!2026"), FirstName = "Aarav", LastName = "Shah", Role = "Admin" };
        var teachers = new[] {
            new AppUser { Email = "teacher@brightpath.local", PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"), FirstName = "Maya", LastName = "Rao", Role = "Teacher" },
            new AppUser { Email = "teacher2@brightpath.local", PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"), FirstName = "Dev", LastName = "Patel", Role = "Teacher" },
            new AppUser { Email = "teacher3@brightpath.local", PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"), FirstName = "Leela", LastName = "Menon", Role = "Teacher" }
        };
        db.Users.Add(admin);
        db.Users.AddRange(teachers);
        await db.SaveChangesAsync();
        db.TeacherAssignments.AddRange(teachers.SelectMany((teacher, index) =>
            (index == 0 ? classes.Take(6) : classes.Skip(6)).Select(classRoom => new TeacherAssignment { TeacherUserId = teacher.Id, ClassRoomId = classRoom.Id })));
        await db.SaveChangesAsync();
        db.Announcements.Add(new Announcement { Title = "Welcome to BrightPath", Message = "A new term of learning begins. We are glad you are here.", CreatedByUserId = admin.Id });
        await db.SaveChangesAsync();
    }
    if (app.Environment.IsDevelopment())
    {
        var classrooms = await db.Classes.Where(c => c.IsActive).OrderBy(c => c.Id).ToArrayAsync();
        if (classrooms.Length > 0)
        {
            var firstNames = new[] { "Aanya", "Vihaan", "Ira", "Advait", "Anaya", "Arjun", "Diya", "Kabir", "Meera", "Reyansh", "Sara", "Vivaan", "Myra", "Aarav", "Tara" };
            var lastNames = new[] { "Shah", "Rao", "Patel", "Khan", "Das", "Iyer", "Nair", "Gupta", "Reddy", "Mehta", "Joshi", "Singh", "Kapoor", "Verma", "Menon" };
            for (var i = 1; i <= firstNames.Length; i++)
            {
                var email = $"student{i:00}@brightpath.local";
                var admissionNumber = $"STD2026{i:000}";
                if (await db.Users.AnyAsync(u => u.Email == email) || await db.Students.AnyAsync(s => s.AdmissionNumber == admissionNumber)) continue;
                var user = new AppUser
                {
                    Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword("StudentBright!26"),
                    FirstName = firstNames[i - 1], LastName = lastNames[i - 1], Role = "Student"
                };
                db.Students.Add(new Student
                {
                    AdmissionNumber = admissionNumber, User = user, ClassRoomId = classrooms[(i - 1) % classrooms.Length].Id,
                    ParentName = $"Parent {i:00}", ParentPhone = $"900000{i:0000}", Status = "Active"
                });
            }
            if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync();
        }
    }
    if (app.Environment.IsDevelopment())
    {
        var teacherCount = await db.Users.CountAsync(u => u.Role == "Teacher");
        var classrooms = await db.Classes.Where(c => c.IsActive).OrderBy(c => c.Id).ToArrayAsync();
        while (teacherCount < 3 && classrooms.Length > 0)
        {
            teacherCount++;
            var teacher = new AppUser
            {
                Email = $"teacher{teacherCount}@brightpath.local", PasswordHash = BCrypt.Net.BCrypt.HashPassword("TeachBright!26"),
                FirstName = teacherCount == 3 ? "Leela" : $"Teacher{teacherCount}", LastName = "Menon", Role = "Teacher"
            };
            db.Users.Add(teacher);
            await db.SaveChangesAsync();
            db.TeacherAssignments.AddRange(classrooms.Where((_, index) => index % teacherCount == 0)
                .Select(c => new TeacherAssignment { TeacherUserId = teacher.Id, ClassRoomId = c.Id }));
            await db.SaveChangesAsync();
        }
    }
}
app.Run();





