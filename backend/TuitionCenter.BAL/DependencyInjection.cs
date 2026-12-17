using Microsoft.Extensions.DependencyInjection;

namespace TuitionCenter.BAL;

public static class DependencyInjection
{
    /// <summary>
    /// Registers every BAL class. They are scoped (one per HTTP request), like the DAL classes they
    /// use. Register the DAL as well (AddDataAccessLayer).
    /// </summary>
    public static IServiceCollection AddBusinessLayer(this IServiceCollection services)
    {
        services.AddScoped<AuthBAL>();
        services.AddScoped<ProfileBAL>();
        services.AddScoped<DashboardBAL>();

        // People
        services.AddScoped<StudentBAL>();
        services.AddScoped<TeacherBAL>();
        services.AddScoped<EnquiryBAL>();

        // Academics
        services.AddScoped<ClassBAL>();
        services.AddScoped<SubjectBAL>();
        services.AddScoped<TimetableBAL>();
        services.AddScoped<ExamBAL>();
        services.AddScoped<StudyMaterialBAL>();
        services.AddScoped<OnlineClassBAL>();

        // Operations
        services.AddScoped<AttendanceBAL>();
        services.AddScoped<TeacherAttendanceBAL>();
        services.AddScoped<FeeBAL>();
        services.AddScoped<AnnouncementBAL>();
        services.AddScoped<NotificationBAL>();
        services.AddScoped<AuditLogBAL>();
        services.AddScoped<ReportBAL>();
        services.AddScoped<UploadBAL>();

        // Portals (what a signed-in student / teacher sees about themselves)
        services.AddScoped<StudentPortalBAL>();
        services.AddScoped<TeacherPortalBAL>();
        return services;
    }
}
