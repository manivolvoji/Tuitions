using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Data;

namespace TuitionCenter.DAL;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the data access layer.
    /// Every request reads and writes through the DAL classes below, which call stored procedures with
    /// ADO.NET (<see cref="DbHelper"/>; procedures in StoredProcedures/*.sql).
    /// The EF Core DbContext is registered only so start-up can apply migrations and seed demo data
    /// (<see cref="DatabaseSetup"/>); no request uses it.
    /// </summary>
    public static IServiceCollection AddDataAccessLayer(this IServiceCollection services, string connectionString)
    {
        // Schema migrations and seed data only.
        services.AddDbContext<TuitionDbContext>(options => TuitionDbContextFactory.Configure(options, connectionString));

        // ADO.NET + stored procedures. DbHelper opens one pooled connection per call; DAL classes are scoped.
        services.AddSingleton(new DbHelper(connectionString));
        services.AddScoped<AuthDAL>();
        services.AddScoped<UserDAL>();
        services.AddScoped<StudentDAL>();
        services.AddScoped<TeacherDAL>();
        services.AddScoped<ClassDAL>();
        services.AddScoped<SubjectDAL>();
        services.AddScoped<TimetableDAL>();
        services.AddScoped<ExamDAL>();
        services.AddScoped<NotificationDAL>();
        services.AddScoped<FeeDAL>();
        services.AddScoped<EnquiryDAL>();
        services.AddScoped<AnnouncementDAL>();
        services.AddScoped<AttendanceDAL>();
        services.AddScoped<TeacherAttendanceDAL>();
        services.AddScoped<OnlineClassDAL>();
        services.AddScoped<HomeworkDAL>();
        services.AddScoped<StudyMaterialDAL>();
        services.AddScoped<ReportDAL>();
        services.AddScoped<AuditLogDAL>();
        return services;
    }
}
