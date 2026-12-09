using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class OnlineClassService(
    IRepository<OnlineClass> onlineClasses,
    IRepository<OnlineClassAttendance> attendance,
    IRepository<Student> students,
    IRepository<AppUser> users,
    IRepository<ClassRoom> classes,
    IRepository<Subject> subjects,
    IRepository<ClassSubject> classSubjects,
    IRepository<TeacherAssignment> assignments,
    IRepository<Notification> notifications)
{
    public static readonly string[] Platforms = ["Google Meet", "Zoom", "Microsoft Teams", "Jitsi Meet", "Other"];
    private const int JoinEarlyMinutes = 15;
    private const int MaxDurationMinutes = 240;

    private sealed record Row(long Id, int ClassRoomId, string ClassName, string Section, int SubjectId, string Subject, int TeacherUserId, string TeacherName, string Title, string? Description, string Platform, string MeetingUrl, string? MeetingId, string? Passcode, DateTime StartsAtUtc, int DurationMinutes, string Status, string? RecordingUrl);

    private static DateTime AsUtc(DateTime value) => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string Phase(string status, DateTime startsAtUtc, int durationMinutes, DateTime now)
    {
        if (status == "Cancelled") return "Cancelled";
        if (now < startsAtUtc.AddMinutes(-JoinEarlyMinutes)) return "Upcoming";
        return now <= startsAtUtc.AddMinutes(durationMinutes) ? "Live" : "Completed";
    }

    private IQueryable<OnlineClass> Visible(int userId, string role, int? studentClassId)
    {
        var query = onlineClasses.Query.AsNoTracking();
        if (role == "Student") return query.Where(o => o.ClassRoomId == studentClassId);
        if (role == "Teacher")
        {
            var assigned = assignments.Query.Where(a => a.TeacherUserId == userId).Select(a => new { a.ClassRoomId, a.SubjectId });
            return query.Where(o => o.TeacherUserId == userId || assigned.Any(a => a.ClassRoomId == o.ClassRoomId && a.SubjectId == o.SubjectId));
        }
        return query;
    }

    private Task<int?> StudentClassId(int userId, CancellationToken ct) =>
        students.Query.Where(s => s.UserId == userId && s.Status == "Active").Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);

    public async Task<ServiceResult> List(int userId, string role, string? scope, int? classId, int? page, int? pageSize, CancellationToken ct)
    {
        int? studentClass = null;
        if (role == "Student")
        {
            studentClass = await StudentClassId(userId, ct);
            if (studentClass is null) return ApiReply.Create(404, "Student record not found", success: false);
        }
        var now = DateTime.UtcNow;
        var query = Visible(userId, role, studentClass);
        if (classId.HasValue) query = query.Where(o => o.ClassRoomId == classId.Value);
        var upcoming = !string.Equals(scope, "past", StringComparison.OrdinalIgnoreCase);
        query = upcoming
            ? query.Where(o => o.StartsAtUtc.AddMinutes(o.DurationMinutes) >= now)
            : query.Where(o => o.StartsAtUtc.AddMinutes(o.DurationMinutes) < now);
        var total = await query.CountAsync(ct); var currentPage = Math.Max(page ?? 1, 1); var size = Math.Clamp(pageSize ?? 20, 1, 100);
        var ordered = upcoming ? query.OrderBy(o => o.StartsAtUtc) : query.OrderByDescending(o => o.StartsAtUtc);
        var rows = await ordered.Skip((currentPage - 1) * size).Take(size)
            .Join(classes.Query, o => o.ClassRoomId, c => c.Id, (o, c) => new { o, c })
            .Join(subjects.Query, x => x.o.SubjectId, s => s.Id, (x, s) => new { x.o, x.c, s })
            .Join(users.Query, x => x.o.TeacherUserId, u => u.Id, (x, u) => new Row(x.o.Id, x.o.ClassRoomId, x.c.Name, x.c.Section, x.o.SubjectId, x.s.Name, x.o.TeacherUserId, u.FirstName + " " + u.LastName, x.o.Title, x.o.Description, x.o.Platform, x.o.MeetingUrl, x.o.MeetingId, x.o.Passcode, x.o.StartsAtUtc, x.o.DurationMinutes, x.o.Status, x.o.RecordingUrl))
            .ToListAsync(ct);
        rows = upcoming ? rows.OrderBy(r => r.StartsAtUtc).ToList() : rows.OrderByDescending(r => r.StartsAtUtc).ToList();

        var ids = rows.Select(r => r.Id).ToList();
        var joinCounts = role == "Student" ? new Dictionary<long, int>() : await attendance.Query.Where(a => ids.Contains(a.OnlineClassId)).GroupBy(a => a.OnlineClassId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var joinedByMe = new HashSet<long>();
        if (role == "Student")
        {
            var studentId = await students.Query.Where(s => s.UserId == userId).Select(s => s.Id).SingleAsync(ct);
            joinedByMe = (await attendance.Query.Where(a => a.StudentId == studentId && ids.Contains(a.OnlineClassId)).Select(a => a.OnlineClassId).ToListAsync(ct)).ToHashSet();
        }
        var staff = role != "Student";
        var items = rows.Select(r =>
        {
            var starts = AsUtc(r.StartsAtUtc); var phase = Phase(r.Status, starts, r.DurationMinutes, now);
            return new
            {
                r.Id, r.ClassRoomId, className = r.ClassName, r.Section, r.SubjectId, subject = r.Subject, r.TeacherUserId, teacherName = r.TeacherName,
                r.Title, r.Description, r.Platform, startsAtUtc = starts, endsAtUtc = starts.AddMinutes(r.DurationMinutes), r.DurationMinutes, r.Status, phase,
                canJoin = phase == "Live", recordingUrl = phase == "Completed" || staff ? r.RecordingUrl : null,
                meetingUrl = staff ? r.MeetingUrl : null, meetingId = staff ? r.MeetingId : null, passcode = staff ? r.Passcode : null,
                hasPasscode = !string.IsNullOrEmpty(r.Passcode), joined = joinedByMe.Contains(r.Id), joinCount = joinCounts.GetValueOrDefault(r.Id)
            };
        }).ToList();
        return ApiReply.Create(200, "Online classes loaded", new { items, total, page = currentPage, pageSize = size, platforms = Platforms });
    }

    private async Task<(ServiceResult? Error, int TeacherId, DateTime StartsAtUtc, string Title, string MeetingUrl)> Validate(int userId, string role, OnlineClassRequest request, OnlineClass? existing, CancellationToken ct)
    {
        static ServiceResult Bad(string message, int status = 400) => ApiReply.Create(status, message, success: false);
        var title = request.Title?.Trim() ?? ""; var url = request.MeetingUrl?.Trim() ?? "";
        if (title.Length is < 3 or > 160) return (Bad("Enter a title between 3 and 160 characters"), 0, default, "", "");
        if (!Platforms.Contains(request.Platform)) return (Bad("Select a supported meeting platform"), 0, default, "", "");
        if (url.Length > 1000 || !Uri.TryCreate(url, UriKind.Absolute, out var meetingUri) || meetingUri.Scheme != "https") return (Bad("Enter a valid https:// meeting link"), 0, default, "", "");
        if (!string.IsNullOrWhiteSpace(request.RecordingUrl) && (request.RecordingUrl.Length > 1000 || !Uri.TryCreate(request.RecordingUrl.Trim(), UriKind.Absolute, out var recUri) || recUri.Scheme is not ("https" or "http"))) return (Bad("Enter a valid recording link or leave it blank"), 0, default, "", "");
        if ((request.Description?.Length ?? 0) > 2000 || (request.MeetingId?.Length ?? 0) > 100 || (request.Passcode?.Length ?? 0) > 100) return (Bad("Description, meeting ID or passcode is too long"), 0, default, "", "");
        if (request.DurationMinutes is < 15 or > MaxDurationMinutes) return (Bad($"Duration must be between 15 and {MaxDurationMinutes} minutes"), 0, default, "", "");
        var starts = AsUtc(request.StartsAtUtc);
        var startChanged = existing is null || AsUtc(existing.StartsAtUtc) != starts;
        if (startChanged && starts < DateTime.UtcNow.AddMinutes(-5)) return (Bad("Choose a start time in the future"), 0, default, "", "");
        if (starts > DateTime.UtcNow.AddYears(1)) return (Bad("Online classes can be scheduled up to one year ahead"), 0, default, "", "");
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct) || !await subjects.Query.AnyAsync(s => s.Id == request.SubjectId && s.IsActive, ct)) return (Bad("Select an active class and subject"), 0, default, "", "");
        if (!await classSubjects.Query.AnyAsync(x => x.ClassRoomId == request.ClassRoomId && x.SubjectId == request.SubjectId, ct)) return (Bad("This subject is not assigned to the selected class"), 0, default, "", "");

        var teacherId = role == "Teacher" ? userId : request.TeacherUserId ?? 0;
        if (role != "Teacher" && !await users.Query.AnyAsync(u => u.Id == teacherId && u.Role == "Teacher" && u.IsActive, ct)) return (Bad("Select an active teacher to host the class"), 0, default, "", "");
        if (!await assignments.Query.AnyAsync(a => a.TeacherUserId == teacherId && a.ClassRoomId == request.ClassRoomId && a.SubjectId == request.SubjectId, ct))
            return (Bad(role == "Teacher" ? "You are not assigned to this class and subject" : "That teacher is not assigned to this class and subject", role == "Teacher" ? 403 : 400), 0, default, "", "");

        var ends = starts.AddMinutes(request.DurationMinutes); var windowStart = starts.AddMinutes(-MaxDurationMinutes); var existingId = existing?.Id ?? 0;
        var nearby = await onlineClasses.Query.AsNoTracking()
            .Where(o => o.Id != existingId && o.Status != "Cancelled" && (o.TeacherUserId == teacherId || o.ClassRoomId == request.ClassRoomId) && o.StartsAtUtc < ends && o.StartsAtUtc > windowStart)
            .Select(o => new { o.TeacherUserId, o.StartsAtUtc, o.DurationMinutes, o.Title }).ToListAsync(ct);
        var clash = nearby.FirstOrDefault(o => AsUtc(o.StartsAtUtc).AddMinutes(o.DurationMinutes) > starts);
        if (clash is not null) return (Bad(clash.TeacherUserId == teacherId ? $"The teacher already has \"{clash.Title}\" at that time" : $"This class already has \"{clash.Title}\" at that time", 409), 0, default, "", "");
        return (null, teacherId, starts, title, url);
    }

    private async Task Notify(int classRoomId, string title, string message, CancellationToken ct)
    {
        var recipients = await students.Query.Where(s => s.ClassRoomId == classRoomId && s.Status == "Active").Select(s => s.UserId).ToListAsync(ct);
        foreach (var recipient in recipients) notifications.Add(new Notification { RecipientUserId = recipient, Type = "OnlineClass", Title = title, Message = message, Link = "/student/online-classes" });
    }

    private static string Clean(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
    private static string? CleanOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public async Task<ServiceResult> Create(int userId, string role, OnlineClassRequest request, CancellationToken ct)
    {
        var (error, teacherId, starts, title, url) = await Validate(userId, role, request, null, ct);
        if (error is not null) return error;
        var item = new OnlineClass
        {
            ClassRoomId = request.ClassRoomId, SubjectId = request.SubjectId, TeacherUserId = teacherId, CreatedByUserId = userId, Title = title,
            Description = CleanOrNull(request.Description), Platform = request.Platform, MeetingUrl = url, MeetingId = CleanOrNull(request.MeetingId),
            Passcode = CleanOrNull(request.Passcode), StartsAtUtc = starts, DurationMinutes = request.DurationMinutes, RecordingUrl = CleanOrNull(request.RecordingUrl)
        };
        onlineClasses.Add(item);
        await Notify(item.ClassRoomId, "New online class scheduled", $"{item.Title} on {item.Platform} starts {starts:dd MMM yyyy, HH:mm} UTC.", ct);
        await onlineClasses.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Online class scheduled", new { item.Id, item.Title, startsAtUtc = starts });
    }

    private async Task<(ServiceResult? Error, OnlineClass? Item)> FindEditable(int userId, string role, long id, CancellationToken ct)
    {
        var item = await onlineClasses.Query.SingleOrDefaultAsync(o => o.Id == id, ct);
        if (item is null) return (ApiReply.Create(404, "Online class not found", success: false), null);
        if (role == "Teacher" && item.TeacherUserId != userId) return (ApiReply.Create(403, "Only the hosting teacher or an admin can change this class", success: false), null);
        return (null, item);
    }

    public async Task<ServiceResult> Update(int userId, string role, long id, OnlineClassRequest request, CancellationToken ct)
    {
        var (notFound, item) = await FindEditable(userId, role, id, ct);
        if (notFound is not null) return notFound;
        if (item!.Status == "Cancelled") return ApiReply.Create(400, "A cancelled class cannot be edited", success: false);
        var (error, teacherId, starts, title, url) = await Validate(userId, role, request, item, ct);
        if (error is not null) return error;
        var moved = AsUtc(item.StartsAtUtc) != starts || item.ClassRoomId != request.ClassRoomId;
        item.ClassRoomId = request.ClassRoomId; item.SubjectId = request.SubjectId; item.TeacherUserId = teacherId; item.Title = title;
        item.Description = CleanOrNull(request.Description); item.Platform = request.Platform; item.MeetingUrl = url; item.MeetingId = CleanOrNull(request.MeetingId);
        item.Passcode = CleanOrNull(request.Passcode); item.StartsAtUtc = starts; item.DurationMinutes = request.DurationMinutes; item.RecordingUrl = CleanOrNull(request.RecordingUrl); item.UpdatedAtUtc = DateTime.UtcNow;
        if (moved) await Notify(item.ClassRoomId, "Online class rescheduled", $"{item.Title} now starts {starts:dd MMM yyyy, HH:mm} UTC.", ct);
        await onlineClasses.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Online class updated", new { item.Id });
    }

    public async Task<ServiceResult> Cancel(int userId, string role, long id, CancellationToken ct)
    {
        var (notFound, item) = await FindEditable(userId, role, id, ct);
        if (notFound is not null) return notFound;
        if (item!.Status == "Cancelled") return ApiReply.Create(200, "Online class is already cancelled");
        if (AsUtc(item.StartsAtUtc).AddMinutes(item.DurationMinutes) < DateTime.UtcNow) return ApiReply.Create(400, "A class that has already finished cannot be cancelled", success: false);
        item.Status = "Cancelled"; item.UpdatedAtUtc = DateTime.UtcNow;
        await Notify(item.ClassRoomId, "Online class cancelled", $"{item.Title} scheduled for {AsUtc(item.StartsAtUtc):dd MMM yyyy, HH:mm} UTC has been cancelled.", ct);
        await onlineClasses.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Online class cancelled");
    }

    public async Task<ServiceResult> Join(int userId, long id, CancellationToken ct)
    {
        var student = await students.Query.Where(s => s.UserId == userId && s.Status == "Active").Select(s => new { s.Id, s.ClassRoomId }).SingleOrDefaultAsync(ct);
        if (student is null) return ApiReply.Create(404, "Student record not found", success: false);
        var item = await onlineClasses.Query.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.ClassRoomId == student.ClassRoomId, ct);
        if (item is null) return ApiReply.Create(404, "Online class not found", success: false);
        var starts = AsUtc(item.StartsAtUtc);
        switch (Phase(item.Status, starts, item.DurationMinutes, DateTime.UtcNow))
        {
            case "Cancelled": return ApiReply.Create(400, "This class has been cancelled", success: false);
            case "Upcoming": return ApiReply.Create(400, $"You can join from {JoinEarlyMinutes} minutes before the start time", success: false);
            case "Completed": return ApiReply.Create(400, "This class has ended", success: false);
        }
        if (!await attendance.Query.AnyAsync(a => a.OnlineClassId == id && a.StudentId == student.Id, ct))
        {
            attendance.Add(new OnlineClassAttendance { OnlineClassId = id, StudentId = student.Id });
            try { await attendance.SaveChangesAsync(ct); } catch (DbUpdateException) { /* a parallel join already recorded it */ }
        }
        return ApiReply.Create(200, "Joining online class", new { item.MeetingUrl, item.MeetingId, item.Passcode, item.Platform });
    }

    public async Task<ServiceResult> Attendees(int userId, string role, long id, CancellationToken ct)
    {
        var (notFound, item) = await FindEditable(userId, role, id, ct);
        if (notFound is not null) return notFound;
        var joined = await attendance.Query.AsNoTracking().Where(a => a.OnlineClassId == id).ToDictionaryAsync(a => a.StudentId, a => a.JoinedAtUtc, ct);
        var roster = await students.Query.AsNoTracking().Where(s => s.ClassRoomId == item!.ClassRoomId && s.Status == "Active")
            .OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName)
            .Select(s => new { s.Id, s.AdmissionNumber, name = s.User.FirstName + " " + s.User.LastName }).ToListAsync(ct);
        var items = roster.Select(s => new { s.Id, s.AdmissionNumber, s.name, joined = joined.ContainsKey(s.Id), joinedAtUtc = joined.TryGetValue(s.Id, out var at) ? AsUtc(at) : (DateTime?)null }).ToList();
        return ApiReply.Create(200, "Attendees loaded", new { items, joinedCount = items.Count(i => i.joined), total = items.Count });
    }
}
