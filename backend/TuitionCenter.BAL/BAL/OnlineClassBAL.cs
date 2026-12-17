using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for online classes: scheduling (admins and assigned teachers), listing, cancelling,
/// students joining (which records attendance), and the attendee list.
/// A class is Upcoming until 15 minutes before it starts, Live until it ends, then Completed.
/// </summary>
public sealed class OnlineClassBAL(
    OnlineClassDAL onlineClassDal, StudentDAL studentDal, ClassDAL classDal, SubjectDAL subjectDal, TeacherDAL teacherDal)
{
    /// <summary>The meeting platforms a class can use.</summary>
    public static readonly string[] Platforms = ["Google Meet", "Zoom", "Microsoft Teams", "Jitsi Meet", "Other"];
    private const int JoinEarlyMinutes = 15;
    private const int MaxDurationMinutes = 240;

    /// <summary>
    /// One page of upcoming (default) or past classes for the signed-in user. Students see their class's
    /// classes without meeting links (they get those through Join); teachers see classes they host or teach.
    /// Validation: a student must have an active student record (404).
    /// DAL: StudentDAL.GetStudentByUserId, OnlineClassDAL.ListOnlineClasses (USP_Tuition_ListOnlineClasses),
    /// OnlineClassDAL.CountOnlineClassJoins / ListOnlineClassesJoinedByStudent (USP_Tuition_ListOnlineClassJoins).
    /// </summary>
    /// <param name="scope">"past" for finished classes; anything else for upcoming.</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(
        int userId,
        string role,
        string? scope,
        int? classId,
        int? page,
        int? pageSize,
        CancellationToken ct)
    {
        Student? student = null;
        if (role == "Student")
        {
            student = await studentDal.GetStudentByUserId(userId, activeOnly: true, ct);
            if (student is null) return ApiReply.Fail(404, "Student record not found");
        }

        var now = DateTime.UtcNow;
        var upcoming = !string.Equals(scope, "past", StringComparison.OrdinalIgnoreCase);
        var paging = Paging.From(page, pageSize);
        var filter = new OnlineClassFilter(student?.ClassRoomId, role == "Teacher" ? userId : null, classId, upcoming, now);
        var result = await onlineClassDal.ListOnlineClasses(filter, paging.Skip, paging.PageSize, ct);

        var ids = result.Items.Select(r => r.Id).ToList();
        var isStaff = role != "Student";
        var joinCounts = isStaff ? await onlineClassDal.CountOnlineClassJoins(ids, ct) : new Dictionary<long, int>();
        var joinedByMe = isStaff ? new HashSet<long>() : await onlineClassDal.ListOnlineClassesJoinedByStudent(student!.Id, ids, ct);

        var items = result.Items.Select(r =>
        {
            var starts = AsUtc(r.StartsAtUtc);
            var phase = Phase(r.Status, starts, r.DurationMinutes, now);
            return new
            {
                r.Id,
                r.ClassRoomId,
                className = r.ClassName,
                r.Section,
                r.SubjectId,
                subject = r.Subject,
                r.TeacherUserId,
                teacherName = r.TeacherName,
                r.Title,
                r.Description,
                r.Platform,
                startsAtUtc = starts,
                endsAtUtc = starts.AddMinutes(r.DurationMinutes),
                r.DurationMinutes,
                r.Status,
                phase,
                canJoin = phase == "Live",
                recordingUrl = phase == "Completed" || isStaff ? r.RecordingUrl : null,
                // Students get the link only through Join, so their attendance is recorded.
                meetingUrl = isStaff ? r.MeetingUrl : null,
                meetingId = isStaff ? r.MeetingId : null,
                passcode = isStaff ? r.Passcode : null,
                hasPasscode = !string.IsNullOrEmpty(r.Passcode),
                joined = joinedByMe.Contains(r.Id),
                joinCount = joinCounts.GetValueOrDefault(r.Id),
            };
        }).ToList();
        return ApiReply.Create(200, "Online classes loaded", new
        {
            items,
            total = result.Total,
            page = paging.Page,
            pageSize = paging.PageSize,
            platforms = Platforms,
        });
    }

    /// <summary>
    /// Schedules a class and notifies the class's students.
    /// Validations: see <see cref="Validate"/>.
    /// DAL: OnlineClassDAL.InsertOnlineClass (USP_Tuition_InsertOnlineClass + USP_Tuition_InsertNotifications).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, title and start time.</returns>
    public async Task<ServiceResult> Create(int userId, string role, OnlineClassRequest request, CancellationToken ct)
    {
        var (error, teacherId, starts, title, url) = await Validate(userId, role, request, existing: null, ct);
        if (error is not null) return error;

        var item = new OnlineClass
        {
            ClassRoomId = request.ClassRoomId,
            SubjectId = request.SubjectId,
            TeacherUserId = teacherId,
            CreatedByUserId = userId,
            Title = title,
            Description = CleanOrNull(request.Description),
            Platform = request.Platform,
            MeetingUrl = url,
            MeetingId = CleanOrNull(request.MeetingId),
            Passcode = CleanOrNull(request.Passcode),
            StartsAtUtc = starts,
            DurationMinutes = request.DurationMinutes,
            RecordingUrl = CleanOrNull(request.RecordingUrl),
        };
        var notice = await ClassNotice(
            item.ClassRoomId,
            "New online class scheduled",
            $"{item.Title} on {item.Platform} starts {starts:dd MMM yyyy, HH:mm} UTC.",
            ct);
        await onlineClassDal.InsertOnlineClass(item, notice, ct);
        return ApiReply.Create(201, "Online class scheduled", new { item.Id, item.Title, startsAtUtc = starts });
    }

    /// <summary>
    /// Edits a class. When the start time or class changes, the class's students are told.
    /// Validations: the class must exist (404) and the caller must be its host or an admin (403); it must not be
    /// cancelled; then <see cref="Validate"/>.
    /// DAL: OnlineClassDAL.GetOnlineClassById, OnlineClassDAL.UpdateOnlineClass (USP_Tuition_UpdateOnlineClass + notifications).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="id">The record id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Update(int userId, string role, long id, OnlineClassRequest request, CancellationToken ct)
    {
        var (notFound, item) = await FindEditable(userId, role, id, ct);
        if (notFound is not null) return notFound;
        if (item!.Status == "Cancelled") return ApiReply.Fail(400, "A cancelled class cannot be edited");
        var (error, teacherId, starts, title, url) = await Validate(userId, role, request, item, ct);
        if (error is not null) return error;

        var moved = AsUtc(item.StartsAtUtc) != starts || item.ClassRoomId != request.ClassRoomId;
        item.ClassRoomId = request.ClassRoomId;
        item.SubjectId = request.SubjectId;
        item.TeacherUserId = teacherId;
        item.Title = title;
        item.Description = CleanOrNull(request.Description);
        item.Platform = request.Platform;
        item.MeetingUrl = url;
        item.MeetingId = CleanOrNull(request.MeetingId);
        item.Passcode = CleanOrNull(request.Passcode);
        item.StartsAtUtc = starts;
        item.DurationMinutes = request.DurationMinutes;
        item.RecordingUrl = CleanOrNull(request.RecordingUrl);
        item.UpdatedAtUtc = DateTime.UtcNow;
        var notice = moved
            ? await ClassNotice(
                item.ClassRoomId,
                "Online class rescheduled",
                $"{item.Title} now starts {starts:dd MMM yyyy, HH:mm} UTC.",
                ct)
            : null;
        await onlineClassDal.UpdateOnlineClass(item, notice, ct);
        return ApiReply.Create(200, "Online class updated", new { item.Id });
    }

    /// <summary>
    /// Cancels a class and tells the class's students. Cancelling twice is harmless.
    /// Validations: the class must exist (404), the caller must be its host or an admin (403), and it must not have finished.
    /// DAL: OnlineClassDAL.GetOnlineClassById, OnlineClassDAL.UpdateOnlineClass (USP_Tuition_UpdateOnlineClass + notifications).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Cancel(int userId, string role, long id, CancellationToken ct)
    {
        var (notFound, item) = await FindEditable(userId, role, id, ct);
        if (notFound is not null) return notFound;
        if (item!.Status == "Cancelled") return ApiReply.Create(200, "Online class is already cancelled");
        if (AsUtc(item.StartsAtUtc).AddMinutes(item.DurationMinutes) < DateTime.UtcNow)
            return ApiReply.Fail(400, "A class that has already finished cannot be cancelled");

        item.Status = "Cancelled";
        item.UpdatedAtUtc = DateTime.UtcNow;
        var notice = await ClassNotice(
            item.ClassRoomId,
            "Online class cancelled",
            $"{item.Title} scheduled for {AsUtc(item.StartsAtUtc):dd MMM yyyy, HH:mm} UTC has been cancelled.",
            ct);
        await onlineClassDal.UpdateOnlineClass(item, notice, ct);
        return ApiReply.Create(200, "Online class cancelled");
    }

    /// <summary>
    /// A student joins a live class: attendance is recorded once and the meeting details are returned.
    /// Validations: active student record (404); the class must belong to the student's class (404); it must be
    /// Live (not cancelled, not more than 15 minutes early, not ended). A repeated join is ignored.
    /// DAL: StudentDAL.GetStudentByUserId, OnlineClassDAL.GetOnlineClassById, OnlineClassDAL.InsertOnlineClassJoin
    /// (USP_Tuition_InsertOnlineClassJoin).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Join(int userId, long id, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: true, ct);
        if (student is null) return ApiReply.Fail(404, "Student record not found");
        var item = await onlineClassDal.GetOnlineClassById(id, student.ClassRoomId, ct);
        if (item is null) return ApiReply.Fail(404, "Online class not found");

        switch (Phase(item.Status, AsUtc(item.StartsAtUtc), item.DurationMinutes, DateTime.UtcNow))
        {
            case "Cancelled": return ApiReply.Fail(400, "This class has been cancelled");
            case "Upcoming": return ApiReply.Fail(400, $"You can join from {JoinEarlyMinutes} minutes before the start time");
            case "Completed": return ApiReply.Fail(400, "This class has ended");
        }

        // False when the student had already joined (unique index); joining again is fine.
        await onlineClassDal.InsertOnlineClassJoin(id, student.Id, ct);
        return ApiReply.Create(200, "Joining online class", new { item.MeetingUrl, item.MeetingId, item.Passcode, item.Platform });
    }

    /// <summary>
    /// The class roster with who joined and when.
    /// Validations: the class must exist (404) and the caller must be its host or an admin (403).
    /// DAL: OnlineClassDAL.GetOnlineClassById, OnlineClassDAL.GetOnlineClassJoinTimes, StudentDAL.ListActiveStudentsInClass.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Attendees(int userId, string role, long id, CancellationToken ct)
    {
        var (notFound, item) = await FindEditable(userId, role, id, ct);
        if (notFound is not null) return notFound;
        var joined = await onlineClassDal.GetOnlineClassJoinTimes(id, ct);
        var roster = await studentDal.ListActiveStudentsInClass(item!.ClassRoomId, orderByLastName: false, ct);
        var items = roster.Select(s => new
        {
            s.Id,
            s.AdmissionNumber,
            name = s.FirstName + " " + s.LastName,
            joined = joined.ContainsKey(s.Id),
            joinedAtUtc = joined.TryGetValue(s.Id, out var at) ? AsUtc(at) : (DateTime?)null
        }).ToList();
        return ApiReply.Create(200, "Attendees loaded", new { items, joinedCount = items.Count(i => i.joined), total = items.Count });
    }

    // ---- rules ----

    /// <summary>Upcoming until 15 minutes before the start, Live until the end, then Completed.</summary>
    private static string Phase(string status, DateTime startsAtUtc, int durationMinutes, DateTime now)
    {
        if (status == "Cancelled") return "Cancelled";
        if (now < startsAtUtc.AddMinutes(-JoinEarlyMinutes)) return "Upcoming";
        return now <= startsAtUtc.AddMinutes(durationMinutes) ? "Live" : "Completed";
    }

    /// <summary>Only the hosting teacher or an admin may change a class.</summary>
    private async Task<(ServiceResult? Error, OnlineClass? Item)> FindEditable(int userId, string role, long id, CancellationToken ct)
    {
        var item = await onlineClassDal.GetOnlineClassById(id, null, ct);
        if (item is null) return (ApiReply.Fail(404, "Online class not found"), null);
        if (role == "Teacher" && item.TeacherUserId != userId)
            return (ApiReply.Fail(403, "Only the hosting teacher or an admin can change this class"), null);
        return (null, item);
    }

    /// <summary>
    /// Checks every field, the teacher's assignment and time clashes, and returns the cleaned values.
    /// Rules: title 3-160 characters; supported platform; https meeting link up to 1000 characters; optional
    /// http(s) recording link; description up to 2000, meeting id and passcode up to 100 characters; duration
    /// 15-240 minutes; a new start time must not be in the past (5 minutes' grace) nor over a year ahead; class
    /// and subject active and the subject taught in the class; an admin must pick an active teacher; the teacher
    /// must be assigned to the class + subject (403 when a teacher schedules for themselves); no overlap with
    /// another class of the same teacher or class (409).
    /// </summary>
    private async Task<(ServiceResult? Error, int TeacherId, DateTime StartsAtUtc, string Title, string MeetingUrl)> Validate(
        int userId,
        string role,
        OnlineClassRequest request,
        OnlineClass? existing,
        CancellationToken ct)
    {
        static (ServiceResult?, int, DateTime, string, string) Bad(string message, int status = 400)
            => (ApiReply.Fail(status, message), 0, default, "", "");

        var title = request.Title?.Trim() ?? "";
        var url = request.MeetingUrl?.Trim() ?? "";
        if (title.Length is < 3 or > 160) return Bad("Enter a title between 3 and 160 characters");
        if (!Platforms.Contains(request.Platform)) return Bad("Select a supported meeting platform");
        if (url.Length > 1000 || !Uri.TryCreate(url, UriKind.Absolute, out var meetingUri) || meetingUri.Scheme != "https")
            return Bad("Enter a valid https:// meeting link");
        if (!string.IsNullOrWhiteSpace(request.RecordingUrl)
            && (request.RecordingUrl.Length > 1000
                || !Uri.TryCreate(request.RecordingUrl.Trim(), UriKind.Absolute, out var recUri)
                || recUri.Scheme is not ("https" or "http")))
            return Bad("Enter a valid recording link or leave it blank");
        if ((request.Description?.Length ?? 0) > 2000 || (request.MeetingId?.Length ?? 0) > 100 || (request.Passcode?.Length ?? 0) > 100)
            return Bad("Description, meeting ID or passcode is too long");
        if (request.DurationMinutes is < 15 or > MaxDurationMinutes)
            return Bad($"Duration must be between 15 and {MaxDurationMinutes} minutes");

        var starts = AsUtc(request.StartsAtUtc);
        var startChanged = existing is null || AsUtc(existing.StartsAtUtc) != starts;
        if (startChanged && starts < DateTime.UtcNow.AddMinutes(-5)) return Bad("Choose a start time in the future");
        if (starts > DateTime.UtcNow.AddYears(1)) return Bad("Online classes can be scheduled up to one year ahead");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct) || !await subjectDal.IsSubjectActive(request.SubjectId, ct))
            return Bad("Select an active class and subject");
        if (!await classDal.ClassHasSubject(request.ClassRoomId, request.SubjectId, ct))
            return Bad("This subject is not assigned to the selected class");

        var teacherId = role == "Teacher" ? userId : request.TeacherUserId ?? 0;
        if (role != "Teacher" && !await teacherDal.TeacherExists(teacherId, activeOnly: true, ct))
            return Bad("Select an active teacher to host the class");
        if (!await teacherDal.IsAssignedToSubject(teacherId, request.ClassRoomId, request.SubjectId, ct))
            return role == "Teacher"
                ? Bad("You are not assigned to this class and subject", 403)
                : Bad("That teacher is not assigned to this class and subject");

        // Clash check: a class that started up to the maximum duration earlier could still be running.
        var ends = starts.AddMinutes(request.DurationMinutes);
        var nearby = await onlineClassDal.ListNearbyOnlineClasses(
            existing?.Id ?? 0,
            teacherId,
            request.ClassRoomId,
            starts.AddMinutes(-MaxDurationMinutes),
            ends,
            ct);
        var clash = nearby.FirstOrDefault(o => AsUtc(o.StartsAtUtc).AddMinutes(o.DurationMinutes) > starts);
        if (clash is not null)
            return Bad(clash.TeacherUserId == teacherId
                ? $"The teacher already has \"{clash.Title}\" at that time"
                : $"This class already has \"{clash.Title}\" at that time", 409);
        return (null, teacherId, starts, title, url);
    }

    /// <summary>A notice to the class's active students. DAL: StudentDAL.ListActiveStudentUserIdsInClass.</summary>
    private async Task<ClassNotice> ClassNotice(int classRoomId, string title, string message, CancellationToken ct) =>
        new(await studentDal.ListActiveStudentUserIdsInClass(classRoomId, ct), title, message);

    /// <summary>MySQL returns DateTime with Kind=Unspecified; the stored values are UTC.</summary>
    private static DateTime AsUtc(DateTime value)
        => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string? CleanOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
