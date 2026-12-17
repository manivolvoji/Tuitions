namespace TuitionCenter.BAL.Common;

/// <summary>
/// The centre's local clock. Attendance days, "today" and late check-ins follow the centre's
/// time zone (Centre:TimeZone, default Asia/Kolkata), not the server's or UTC.
/// </summary>
public static class CentreClock
{
    /// <summary>The centre's time zone (setting "Centre:TimeZone"; default Asia/Kolkata).</summary>
    public static TimeZoneInfo Zone { get; private set; } = FindZone("Asia/Kolkata");
    /// <summary>A teacher check-in after this centre-local time is Late (setting "Centre:TeacherLateAfter"; default 09:15).</summary>
    public static TimeOnly TeacherLateAfter { get; private set; } = new(9, 15);
    /// <summary>How many past days a teacher may record or change student attendance (setting "Centre:TeacherEditWindowDays"; default 7).</summary>
    public static int TeacherEditWindowDays { get; private set; } = 7;
    /// <summary>Attendance below this percentage is flagged as low.</summary>
    public const double LowAttendancePercent = 75;

    /// <summary>Applies the centre settings at start-up. Missing or invalid values keep the defaults.</summary>
    /// <param name="timeZone">An IANA or Windows time zone id (optional).</param>
    /// <param name="teacherLateAfter">A time as HH:mm (optional).</param>
    /// <param name="teacherEditWindowDays">A number of days (optional).</param>
    public static void Configure(string? timeZone, string? teacherLateAfter, int? teacherEditWindowDays)
    {
        if (!string.IsNullOrWhiteSpace(timeZone)) Zone = FindZone(timeZone);
        if (TimeOnly.TryParse(teacherLateAfter, out var late)) TeacherLateAfter = late;
        if (teacherEditWindowDays is >= 0 and <= 365) TeacherEditWindowDays = teacherEditWindowDays.Value;
    }

    /// <summary>The current centre-local date and time.</summary>
    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);
    /// <summary>The current centre-local date.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(Now);
    /// <summary>
    /// Midnight on the 1st of the current centre-local month, as UTC. Used wherever a figure is
    /// labelled "this month", so the dashboard and Reports count the same payments.
    /// </summary>
    public static DateTime MonthStartUtc
    {
        get
        {
            var now = Now;
            var localStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
            return TimeZoneInfo.ConvertTimeToUtc(localStart, Zone);
        }
    }
    /// <summary>Converts a UTC time to centre-local time.</summary>
    /// <param name="utc">A UTC time.</param>
    /// <returns>The centre-local time.</returns>
    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    /// <summary>Marks a time read from MySQL (which has no kind) as UTC, so it is serialised with a Z.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The same time, marked as UTC.</returns>
    public static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    /// <summary>Parses a month in yyyy-MM form; an empty value means the current centre-local month.</summary>
    /// <param name="month">A month as yyyy-MM (optional; defaults to the current month).</param>
    /// <param name="first">The first day of the parsed month.</param>
    /// <returns>True when the value was valid.</returns>
    public static bool TryParseMonth(string? month, out DateOnly first)
    {
        first = new DateOnly(Today.Year, Today.Month, 1);
        if (string.IsNullOrWhiteSpace(month)) return true;
        return DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out first);
    }

    private static TimeZoneInfo FindZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException)
        {
            return id == "Asia/Kolkata" ? TimeZoneInfo.FindSystemTimeZoneById("India Standard Time") : TimeZoneInfo.Utc;
        }
    }
}
