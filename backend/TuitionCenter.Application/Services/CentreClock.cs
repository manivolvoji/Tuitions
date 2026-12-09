namespace TuitionManagement.API.BAL;

/// <summary>
/// The centre's local clock. Attendance days, "today" and late check-ins follow the centre's
/// time zone (Centre:TimeZone, default Asia/Kolkata), not the server's or UTC.
/// </summary>
public static class CentreClock
{
    public static TimeZoneInfo Zone { get; private set; } = FindZone("Asia/Kolkata");
    public static TimeOnly TeacherLateAfter { get; private set; } = new(9, 15);
    public static int TeacherEditWindowDays { get; private set; } = 7;
    public const double LowAttendancePercent = 75;

    public static void Configure(string? timeZone, string? teacherLateAfter, int? teacherEditWindowDays)
    {
        if (!string.IsNullOrWhiteSpace(timeZone)) Zone = FindZone(timeZone);
        if (TimeOnly.TryParse(teacherLateAfter, out var late)) TeacherLateAfter = late;
        if (teacherEditWindowDays is >= 0 and <= 365) TeacherEditWindowDays = teacherEditWindowDays.Value;
    }

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);
    public static DateOnly Today => DateOnly.FromDateTime(Now);
    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    public static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    public static bool TryParseMonth(string? month, out DateOnly first)
    {
        first = new DateOnly(Today.Year, Today.Month, 1);
        if (string.IsNullOrWhiteSpace(month)) return true;
        return DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out first);
    }

    private static TimeZoneInfo FindZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return id == "Asia/Kolkata" ? TimeZoneInfo.FindSystemTimeZoneById("India Standard Time") : TimeZoneInfo.Utc; }
    }
}
