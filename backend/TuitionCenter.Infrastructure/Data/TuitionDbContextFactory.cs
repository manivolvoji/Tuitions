using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TuitionManagement.API.Data;
namespace TuitionManagement.API;
public sealed class TuitionDbContextFactory : IDesignTimeDbContextFactory<TuitionDbContext>
{
    public TuitionDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Tuition")
            ?? throw new InvalidOperationException("Set ConnectionStrings__Tuition before running EF design-time commands.");
        var options = new DbContextOptionsBuilder<TuitionDbContext>().UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36)), mysql => mysql.MigrationsHistoryTable("tuition_ef_migrations_history")).Options;
        return new TuitionDbContext(options);
    }
}

