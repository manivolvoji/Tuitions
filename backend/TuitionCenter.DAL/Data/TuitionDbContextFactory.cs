using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TuitionCenter.DAL.Data;

/// <summary>
/// Used by the "dotnet ef" tools at design time, and shares the MySQL options with the app.
/// Set ConnectionStrings__Tuition before running "dotnet ef migrations add".
/// </summary>
public sealed class TuitionDbContextFactory : IDesignTimeDbContextFactory<TuitionDbContext>
{
    public const string MigrationsHistoryTable = "tuition_ef_migrations_history";

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseMySql(
            connectionString,
            new MySqlServerVersion(new Version(8, 0, 36)),
            mysql => mysql.MigrationsHistoryTable(MigrationsHistoryTable));

    public TuitionDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Tuition")
            ?? throw new InvalidOperationException("Set ConnectionStrings__Tuition before running EF design-time commands.");
        var options = new DbContextOptionsBuilder<TuitionDbContext>();
        Configure(options, connection);
        return new TuitionDbContext(options.Options);
    }
}
