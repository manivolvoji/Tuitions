using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

/// <summary>Teacher attendance: daily self check-in/check-out, admin register and overrides, monthly summaries.</summary>
public sealed class TeacherAttendanceService(IRepository<TeacherAttendance> records, IRepository<AppUser> users)
{
    public static readonly string[] Statuses = ["Present", "Late", "Half day", "Absent", "Leave"];
    private static bool Counts(string status) => status is "Present" or "Late" or "Half day";

    private static object View(TeacherAttendance? r) => r is null ? null! : new
    {
        r.Id, r.Date, r.Status, r.Remarks,
        checkInAtUtc = r.CheckInAtUtc is { } i ? CentreClock.AsUtc(i) : (DateTime?)null,
        checkOutAtUtc = r.CheckOutAtUtc is { } o ? CentreClock.AsUtc(o) : (DateTime?)null,
        hoursWorked = r.CheckInAtUtc is { } a && r.CheckOutAtUtc is { } b ? Math.Round((b - a).TotalHours, 1) : (double?)null
    };

    private Task<bool> IsActiveTeacher(int userId, CancellationToken ct) => users.Query.AnyAsync(u => u.Id == userId && u.Role == "Teacher" && u.IsActive, ct);

    public async Task<ServiceResult> Today(int teacherId, CancellationToken ct)
    {
        var today = CentreClock.Today;
        var record = await records.Query.AsNoTracking().SingleOrDefaultAsync(r => r.TeacherUserId == teacherId && r.Date == today, ct);
        var blocked = record is not null && record.CheckInAtUtc is null && record.Status is "Leave" or "Absent";
        return ApiReply.Create(200, "Today's attendance loaded", new
        {
            date = today, record = record is null ? null : View(record), lateAfter = CentreClock.TeacherLateAfter.ToString("HH:mm"), timeZone = CentreClock.Zone.Id,
            canCheckIn = record?.CheckInAtUtc is null && !blocked, canCheckOut = record?.CheckInAtUtc is not null && record.CheckOutAtUtc is null,
            blockedReason = blocked ? $"You are marked {record!.Status.ToLowerInvariant()} today. Ask an admin if this is wrong." : null
        });
    }

    public async Task<ServiceResult> CheckIn(int teacherId, CancellationToken ct)
    {
        if (!await IsActiveTeacher(teacherId, ct)) return ApiReply.Create(403, "Only active teachers can check in", success: false);
        var now = CentreClock.Now; var today = DateOnly.FromDateTime(now);
        var record = await records.Query.SingleOrDefaultAsync(r => r.TeacherUserId == teacherId && r.Date == today, ct);
        if (record?.CheckInAtUtc is not null) return ApiReply.Create(409, "You have already checked in today", success: false);
        if (record is not null && record.Status is "Leave" or "Absent") return ApiReply.Create(400, $"You are marked {record.Status.ToLowerInvariant()} today. Ask an admin if this is wrong.", success: false);
        if (record is null) { record = new TeacherAttendance { TeacherUserId = teacherId, Date = today }; records.Add(record); }
        record.CheckInAtUtc = DateTime.UtcNow;
        record.Status = TimeOnly.FromDateTime(now) > CentreClock.TeacherLateAfter ? "Late" : "Present";
        record.MarkedByUserId = teacherId; record.UpdatedAtUtc = DateTime.UtcNow;
        try { await records.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return ApiReply.Create(409, "You have already checked in today", success: false); }
        return ApiReply.Create(200, record.Status == "Late" ? $"Checked in late at {now:h:mm tt}" : $"Checked in at {now:h:mm tt}", View(record));
    }

    public async Task<ServiceResult> CheckOut(int teacherId, CancellationToken ct)
    {
        var today = CentreClock.Today;
        var record = await records.Query.SingleOrDefaultAsync(r => r.TeacherUserId == teacherId && r.Date == today, ct);
        if (record?.CheckInAtUtc is null) return ApiReply.Create(400, "Check in before checking out", success: false);
        if (record.CheckOutAtUtc is not null) return ApiReply.Create(409, "You have already checked out today", success: false);
        record.CheckOutAtUtc = DateTime.UtcNow; record.UpdatedAtUtc = DateTime.UtcNow;
        await records.SaveChangesAsync(ct);
        return ApiReply.Create(200, $"Checked out at {CentreClock.Now:h:mm tt}", View(record));
    }

    public async Task<ServiceResult> Mine(int teacherId, string? month, CancellationToken ct)
    {
        if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Create(400, "Use a month in the form yyyy-MM", success: false);
        var last = first.AddMonths(1).AddDays(-1);
        var rows = await records.Query.AsNoTracking().Where(r => r.TeacherUserId == teacherId && r.Date >= first && r.Date <= last).OrderByDescending(r => r.Date).ToListAsync(ct);
        return ApiReply.Create(200, "Attendance loaded", new { month = first.ToString("yyyy-MM"), records = rows.Select(View), summary = Summarise(rows) });
    }

    private static object Summarise(IReadOnlyCollection<TeacherAttendance> rows)
    {
        var attended = rows.Count(r => Counts(r.Status));
        var hours = rows.Where(r => r.CheckInAtUtc.HasValue && r.CheckOutAtUtc.HasValue).Sum(r => (r.CheckOutAtUtc!.Value - r.CheckInAtUtc!.Value).TotalHours);
        return new { present = rows.Count(r => r.Status == "Present"), late = rows.Count(r => r.Status == "Late"), halfDay = rows.Count(r => r.Status == "Half day"), absent = rows.Count(r => r.Status == "Absent"), leave = rows.Count(r => r.Status == "Leave"), marked = rows.Count, percentage = rows.Count == 0 ? (double?)null : Math.Round(100d * attended / rows.Count, 1), hoursWorked = Math.Round(hours, 1) };
    }

    public async Task<ServiceResult> Register(DateOnly? date, CancellationToken ct)
    {
        var day = date ?? CentreClock.Today;
        var teachers = await users.Query.AsNoTracking().Where(u => u.Role == "Teacher" && u.IsActive).OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.EmployeeNumber }).ToListAsync(ct);
        var ids = teachers.Select(t => t.Id).ToList();
        var marks = await records.Query.AsNoTracking().Where(r => r.Date == day && ids.Contains(r.TeacherUserId)).ToDictionaryAsync(r => r.TeacherUserId, ct);
        var items = teachers.Select(t => new { t.Id, t.FirstName, t.LastName, t.EmployeeNumber, attendance = marks.TryGetValue(t.Id, out var r) ? View(r) : null }).ToList();
        return ApiReply.Create(200, "Teacher register loaded", new
        {
            date = day, items, statuses = Statuses, lateAfter = CentreClock.TeacherLateAfter.ToString("HH:mm"),
            counts = new { total = items.Count, marked = marks.Count, present = marks.Values.Count(r => Counts(r.Status)), absent = marks.Values.Count(r => r.Status == "Absent"), leave = marks.Values.Count(r => r.Status == "Leave") }
        });
    }

    public async Task<ServiceResult> Mark(int adminId, TeacherAttendanceMarkRequest request, CancellationToken ct)
    {
        if (!Statuses.Contains(request.Status)) return ApiReply.Create(400, "Use Present, Late, Half day, Absent or Leave", success: false);
        if (request.Date > CentreClock.Today && request.Status != "Leave") return ApiReply.Create(400, "Only leave can be recorded for a future date", success: false);
        if (request.Date > CentreClock.Today.AddDays(90)) return ApiReply.Create(400, "Leave can be recorded up to 90 days ahead", success: false);
        if ((request.Remarks?.Length ?? 0) > 300) return ApiReply.Create(400, "Keep remarks under 300 characters", success: false);
        if (!await IsActiveTeacher(request.TeacherUserId, ct)) return ApiReply.Create(404, "Active teacher not found", success: false);
        var record = await records.Query.SingleOrDefaultAsync(r => r.TeacherUserId == request.TeacherUserId && r.Date == request.Date, ct);
        if (record is null) { record = new TeacherAttendance { TeacherUserId = request.TeacherUserId, Date = request.Date }; records.Add(record); }
        record.Status = request.Status; record.Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        record.MarkedByUserId = adminId; record.UpdatedAtUtc = DateTime.UtcNow;
        await records.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Teacher attendance saved", View(record));
    }

    public async Task<ServiceResult> MonthlySummary(string? month, CancellationToken ct)
    {
        if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Create(400, "Use a month in the form yyyy-MM", success: false);
        var last = first.AddMonths(1).AddDays(-1);
        var teachers = await users.Query.AsNoTracking().Where(u => u.Role == "Teacher" && u.IsActive).OrderBy(u => u.FirstName).ThenBy(u => u.LastName).Select(u => new { u.Id, name = u.FirstName + " " + u.LastName, u.EmployeeNumber }).ToListAsync(ct);
        var rows = (await records.Query.AsNoTracking().Where(r => r.Date >= first && r.Date <= last).ToListAsync(ct)).ToLookup(r => r.TeacherUserId);
        return ApiReply.Create(200, "Teacher monthly attendance loaded", new { month = first.ToString("yyyy-MM"), items = teachers.Select(t => new { t.Id, t.name, t.EmployeeNumber, summary = Summarise(rows[t.Id].ToList()) }) });
    }
}
