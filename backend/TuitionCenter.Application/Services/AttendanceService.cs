using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

/// <summary>Student attendance: class registers, bulk marking, monthly summaries and the shared date rules.</summary>
public sealed class AttendanceService(
    IRepository<AttendanceRecord> attendance,
    IRepository<Student> students,
    IRepository<ClassRoom> classes,
    IRepository<AppUser> users,
    IRepository<TeacherAssignment> assignments,
    IRepository<Notification> notifications)
{
    public static readonly string[] Statuses = ["Present", "Late", "Absent", "Leave"];

    /// <summary>Returns an error message if this role may not record attendance for the date, otherwise null.</summary>
    public static string? DateRule(string role, DateOnly date)
    {
        var today = CentreClock.Today;
        if (date > today) return "Attendance cannot be recorded for a future date";
        if (role == "Teacher" && date < today.AddDays(-CentreClock.TeacherEditWindowDays))
            return $"Teachers can record or change attendance for the last {CentreClock.TeacherEditWindowDays} days only. Ask an admin to change older records.";
        return null;
    }

    private async Task<ServiceResult?> CheckClassAccess(int userId, string role, int classId, CancellationToken ct)
    {
        if (!await classes.Query.AnyAsync(c => c.Id == classId && c.IsActive, ct)) return ApiReply.Create(404, "Class not found", success: false);
        if (role == "Teacher" && !await assignments.Query.AnyAsync(a => a.TeacherUserId == userId && a.ClassRoomId == classId, ct)) return ApiReply.Create(403, "You are not assigned to this class", success: false);
        return null;
    }

    /// <summary>Classes this user can take attendance for: all active classes for admins, any assigned class (with or without a subject) for teachers.</summary>
    public async Task<ServiceResult> Classes(int userId, string role, CancellationToken ct)
    {
        var query = classes.Query.AsNoTracking().Where(c => c.IsActive);
        if (role == "Teacher") query = query.Where(c => assignments.Query.Any(a => a.TeacherUserId == userId && a.ClassRoomId == c.Id));
        var rows = await query.OrderBy(c => c.Id).Select(c => new { c.Id, c.Name, c.Section, c.AcademicYear }).ToListAsync(ct);
        return ApiReply.Create(200, "Attendance classes loaded", rows);
    }

    public async Task<ServiceResult> Register(int userId, string role, int classId, DateOnly? date, CancellationToken ct)
    {
        var denied = await CheckClassAccess(userId, role, classId, ct);
        if (denied is not null) return denied;
        var day = date ?? CentreClock.Today;
        var roster = await students.Query.AsNoTracking().Where(s => s.ClassRoomId == classId && s.Status == "Active" && s.AdmissionDate <= day)
            .OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName)
            .Select(s => new { s.Id, s.AdmissionNumber, s.User.FirstName, s.User.LastName }).ToListAsync(ct);
        var ids = roster.Select(s => s.Id).ToList();
        var marks = await attendance.Query.AsNoTracking().Where(a => a.Date == day && ids.Contains(a.StudentId))
            .GroupJoin(users.Query, a => a.MarkedByUserId, u => (int?)u.Id, (a, u) => new { a, u })
            .SelectMany(x => x.u.DefaultIfEmpty(), (x, u) => new { x.a.StudentId, x.a.Status, MarkedBy = u == null ? null : u.FirstName + " " + u.LastName })
            .ToDictionaryAsync(x => x.StudentId, ct);
        var items = roster.Select(s => new { s.Id, s.AdmissionNumber, s.FirstName, s.LastName, status = marks.TryGetValue(s.Id, out var m) ? m.Status : null, markedBy = marks.TryGetValue(s.Id, out var mb) ? mb.MarkedBy : null }).ToList();
        var rule = DateRule(role, day);
        return ApiReply.Create(200, "Attendance register loaded", new
        {
            date = day, classRoomId = classId, items, editable = rule is null, lockedReason = rule,
            counts = new { total = items.Count, marked = items.Count(i => i.status != null), present = items.Count(i => i.status == "Present"), late = items.Count(i => i.status == "Late"), absent = items.Count(i => i.status == "Absent"), leave = items.Count(i => i.status == "Leave") },
            statuses = Statuses
        });
    }

    public async Task<ServiceResult> SaveRegister(int userId, string role, AttendanceRegisterRequest request, CancellationToken ct)
    {
        var denied = await CheckClassAccess(userId, role, request.ClassRoomId, ct);
        if (denied is not null) return denied;
        var rule = DateRule(role, request.Date);
        if (rule is not null) return ApiReply.Create(400, rule, success: false);
        if (request.Entries is null || request.Entries.Count == 0) return ApiReply.Create(400, "Mark at least one student", success: false);
        if (request.Entries.Count > 500 || request.Entries.Any(e => !Statuses.Contains(e.Status))) return ApiReply.Create(400, "Use Present, Late, Absent or Leave for every student", success: false);
        if (request.Entries.Select(e => e.StudentId).Distinct().Count() != request.Entries.Count) return ApiReply.Create(400, "Each student can be marked only once per day", success: false);

        var ids = request.Entries.Select(e => e.StudentId).ToList();
        var roster = await students.Query.Where(s => ids.Contains(s.Id) && s.ClassRoomId == request.ClassRoomId && s.Status == "Active").Select(s => new { s.Id, s.UserId, s.AdmissionDate }).ToDictionaryAsync(s => s.Id, ct);
        if (roster.Count != ids.Count) return ApiReply.Create(400, "Some students are not active in this class", success: false);
        if (roster.Values.Any(s => s.AdmissionDate > request.Date)) return ApiReply.Create(400, "Attendance cannot be recorded before a student's admission date", success: false);

        var existing = await attendance.Query.Where(a => a.Date == request.Date && ids.Contains(a.StudentId)).ToDictionaryAsync(a => a.StudentId, ct);
        int created = 0, changed = 0;
        foreach (var entry in request.Entries)
        {
            if (!existing.TryGetValue(entry.StudentId, out var record)) { record = new AttendanceRecord { StudentId = entry.StudentId, Date = request.Date }; attendance.Add(record); created++; }
            else if (record.Status == entry.Status) continue;
            else changed++;
            var prior = existing.ContainsKey(entry.StudentId) ? existing[entry.StudentId].Status : null;
            record.Status = entry.Status; record.MarkedByUserId = userId;
            if (entry.Status is "Absent" or "Leave" && prior != entry.Status)
                notifications.Add(new Notification { RecipientUserId = roster[entry.StudentId].UserId, Type = "AttendanceAlert", Title = $"Attendance marked {entry.Status.ToLowerInvariant()}", Message = $"Your attendance for {request.Date:dd MMM yyyy} was marked {entry.Status.ToLowerInvariant()}.", Link = "/student/attendance" });
        }
        await attendance.SaveChangesAsync(ct);
        return ApiReply.Create(200, created + changed == 0 ? "No changes to save" : $"Attendance saved for {created + changed} student{(created + changed == 1 ? "" : "s")}", new { created, changed, unchanged = request.Entries.Count - created - changed });
    }

    public async Task<ServiceResult> MonthlySummary(int userId, string role, int classId, string? month, CancellationToken ct)
    {
        var denied = await CheckClassAccess(userId, role, classId, ct);
        if (denied is not null) return denied;
        if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Create(400, "Use a month in the form yyyy-MM", success: false);
        var last = first.AddMonths(1).AddDays(-1);
        var roster = await students.Query.AsNoTracking().Where(s => s.ClassRoomId == classId && s.Status == "Active")
            .OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName)
            .Select(s => new { s.Id, s.AdmissionNumber, name = s.User.FirstName + " " + s.User.LastName }).ToListAsync(ct);
        var ids = roster.Select(s => s.Id).ToList();
        var rows = await attendance.Query.AsNoTracking().Where(a => ids.Contains(a.StudentId) && a.Date >= first && a.Date <= last).Select(a => new { a.StudentId, a.Date, a.Status }).ToListAsync(ct);
        var byStudent = rows.ToLookup(r => r.StudentId);
        var items = roster.Select(s =>
        {
            var r = byStudent[s.Id].ToList(); var attended = r.Count(x => x.Status is "Present" or "Late");
            var pct = r.Count == 0 ? (double?)null : Math.Round(100d * attended / r.Count, 1);
            return new { s.Id, s.AdmissionNumber, s.name, present = r.Count(x => x.Status == "Present"), late = r.Count(x => x.Status == "Late"), absent = r.Count(x => x.Status == "Absent"), leave = r.Count(x => x.Status == "Leave"), marked = r.Count, percentage = pct, low = pct < CentreClock.LowAttendancePercent };
        }).ToList();
        var markedDays = rows.Select(r => r.Date).Distinct().Count();
        var classPct = rows.Count == 0 ? (double?)null : Math.Round(100d * rows.Count(r => r.Status is "Present" or "Late") / rows.Count, 1);
        return ApiReply.Create(200, "Monthly attendance loaded", new { month = first.ToString("yyyy-MM"), classRoomId = classId, workingDays = markedDays, classPercentage = classPct, lowThreshold = CentreClock.LowAttendancePercent, lowCount = items.Count(i => i.low), items });
    }
}
