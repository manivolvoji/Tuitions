using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for student daily attendance: the class register, single marks, monthly summaries and
/// the student's own view. Dates use the centre's time zone (<see cref="CentreClock"/>).
/// </summary>
public sealed class AttendanceBAL(AttendanceDAL attendanceDal, StudentDAL studentDal, ClassDAL classDal, TeacherDAL teacherDal)
{
    /// <summary>The statuses a student can be marked with.</summary>
    public static readonly string[] Statuses = ["Present", "Late", "Absent", "Leave"];

    private static bool Attended(string status) => status is "Present" or "Late";

    /// <summary>
    /// Returns why this role may not record attendance for the date, or null if it may.
    /// Rules: no future dates; teachers only within the last <see cref="CentreClock.TeacherEditWindowDays"/> days.
    /// </summary>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="date">The day.</param>
    /// <returns>Why recording is not allowed, or null when it is allowed.</returns>
    public static string? DateRule(string role, DateOnly date)
    {
        var today = CentreClock.Today;
        if (date > today) return "Attendance cannot be recorded for a future date";
        if (role == "Teacher" && date < today.AddDays(-CentreClock.TeacherEditWindowDays))
            return $"Teachers can record or change attendance for the last {CentreClock.TeacherEditWindowDays} days only. Ask an admin to change older records.";
        return null;
    }

    /// <summary>
    /// Classes this user can take attendance for: all active classes for admins, assigned classes for teachers.
    /// DAL: ClassDAL.ListActiveClassSummaries (USP_Tuition_ListActiveClassSummaries).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Classes(int userId, string role, CancellationToken ct) =>
        ApiReply.Create(200, "Attendance classes loaded", await classDal.ListActiveClassSummaries(role == "Teacher" ? userId : null, ct));

    /// <summary>
    /// The register for one class and day: every active student admitted by that day and their saved status.
    /// Validations: the class must be active (404); a teacher must be assigned to it (403).
    /// DAL: StudentDAL.ListActiveStudentsInClass, AttendanceDAL.ListAttendanceForDay (USP_Tuition_ListAttendanceForDay).
    /// </summary>
    /// <param name="date">The day; defaults to today.</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Register(int userId, string role, int classId, DateOnly? date, CancellationToken ct)
    {
        var denied = await CheckClassAccess(userId, role, classId, ct);
        if (denied is not null) return denied;

        var day = date ?? CentreClock.Today;
        var roster = (await studentDal.ListActiveStudentsInClass(
            classId,
            orderByLastName: false,
            ct)).Where(s => s.AdmissionDate <= day).ToList();
        var marks = await attendanceDal.ListAttendanceForDay(day, roster.Select(s => s.Id).ToList(), ct);
        var items = roster.Select(s => new
        {
            s.Id,
            s.AdmissionNumber,
            s.FirstName,
            s.LastName,
            status = marks.TryGetValue(s.Id, out var m) ? m.Status : null,
            markedBy = marks.TryGetValue(s.Id, out var mb) ? mb.MarkedBy : null
        }).ToList();

        var rule = DateRule(role, day);
        return ApiReply.Create(200, "Attendance register loaded", new
        {
            date = day,
            classRoomId = classId,
            items,
            editable = rule is null,
            lockedReason = rule,
            counts = new
            {
                total = items.Count,
                marked = items.Count(i => i.status != null),
                present = items.Count(i => i.status == "Present"),
                late = items.Count(i => i.status == "Late"),
                absent = items.Count(i => i.status == "Absent"),
                leave = items.Count(i => i.status == "Leave")
            },
            statuses = Statuses
        });
    }

    /// <summary>
    /// Saves a whole register in one transaction. Unchanged rows are skipped. A student newly marked Absent or
    /// Leave gets a notification.
    /// Validations: class access (404 / 403); the date rule; 1-500 entries; each status valid; each student once;
    /// every student active in the class; no date before a student's admission date.
    /// DAL: StudentDAL.ListActiveStudentsInClass, AttendanceDAL.ListAttendanceForDay,
    /// AttendanceDAL.SaveAttendanceRegister (USP_Tuition_SaveAttendance + USP_Tuition_InsertNotifications).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the number of records created, changed and left unchanged.</returns>
    public async Task<ServiceResult> SaveRegister(int userId, string role, AttendanceRegisterRequest request, CancellationToken ct)
    {
        var denied = await CheckClassAccess(userId, role, request.ClassRoomId, ct);
        if (denied is not null) return denied;
        var rule = DateRule(role, request.Date);
        if (rule is not null) return ApiReply.Fail(400, rule);
        if (request.Entries is null || request.Entries.Count == 0) return ApiReply.Fail(400, "Mark at least one student");
        if (request.Entries.Count > 500 || request.Entries.Any(e => !Statuses.Contains(e.Status)))
            return ApiReply.Fail(400, "Use Present, Late, Absent or Leave for every student");
        if (request.Entries.Select(e => e.StudentId).Distinct().Count() != request.Entries.Count)
            return ApiReply.Fail(400, "Each student can be marked only once per day");

        var ids = request.Entries.Select(e => e.StudentId).ToList();
        var roster = (await studentDal.ListActiveStudentsInClass(request.ClassRoomId, orderByLastName: false, ct))
            .Where(s => ids.Contains(s.Id)).ToDictionary(s => s.Id);
        if (roster.Count != ids.Count) return ApiReply.Fail(400, "Some students are not active in this class");
        if (roster.Values.Any(s => s.AdmissionDate > request.Date))
            return ApiReply.Fail(400, "Attendance cannot be recorded before a student's admission date");

        var existing = await attendanceDal.ListAttendanceForDay(request.Date, ids, ct);
        int created = 0, changed = 0;
        var toSave = new List<AttendanceToSave>();
        foreach (var entry in request.Entries)
        {
            string? priorStatus = null;
            if (existing.TryGetValue(entry.StudentId, out var record))
            {
                if (record.Status == entry.Status) continue; // nothing to change
                priorStatus = record.Status;
                changed++;
            }
            else created++;
            toSave.Add(new AttendanceToSave(entry.StudentId, roster[entry.StudentId].UserId, entry.Status,
                NotifyAbsence: entry.Status is "Absent" or "Leave" && priorStatus != entry.Status));
        }
        if (toSave.Count > 0) await attendanceDal.SaveAttendanceRegister(request.Date, userId, toSave, ct);

        var saved = created + changed;
        var message = saved == 0 ? "No changes to save" : $"Attendance saved for {saved} student{(saved == 1 ? "" : "s")}";
        return ApiReply.Create(200, message, new { created, changed, unchanged = request.Entries.Count - saved });
    }

    /// <summary>
    /// Marks one student for one day (older single-row endpoint, same rules as the register).
    /// Validations: status valid; the date rule; the student must be active (404) and admitted by that date;
    /// a teacher must be assigned to the student's class (403).
    /// DAL: StudentDAL.GetActiveStudentById, TeacherDAL.IsAssignedToClass,
    /// AttendanceDAL.SaveAttendance (USP_Tuition_SaveAttendance + USP_Tuition_InsertNotifications).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the record's id, student, date and status.</returns>
    public async Task<ServiceResult> Mark(int userId, string role, AttendanceRequest request, CancellationToken ct)
    {
        if (!Statuses.Contains(request.Status)) return ApiReply.Fail(400, "Use Present, Late, Absent or Leave");
        var dateRule = DateRule(role, request.Date);
        if (dateRule is not null) return ApiReply.Fail(400, dateRule);
        var student = await studentDal.GetActiveStudentById(request.StudentId, ct);
        if (student is null) return ApiReply.Fail(404, "Active student not found");
        if (request.Date < student.AdmissionDate)
            return ApiReply.Fail(400, "Attendance cannot be recorded before the student's admission date");
        if (role == "Teacher" && !await teacherDal.IsAssignedToClass(userId, student.ClassRoomId, ct))
            return ApiReply.Fail(403, "You are not assigned to this student's class");

        var id = await attendanceDal.SaveAttendance(request.StudentId, student.UserId, request.Date, request.Status, userId, ct);
        return ApiReply.Create(200, "Attendance saved", new { Id = id, request.StudentId, request.Date, request.Status });
    }

    /// <summary>
    /// Per-student totals and percentage for one month; students below the low-attendance threshold are flagged.
    /// Validations: class access (404 / 403); month in yyyy-MM form (default this month).
    /// DAL: StudentDAL.ListActiveStudentsInClass, AttendanceDAL.ListAttendanceForStudents (USP_Tuition_ListAttendanceForStudents).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="month">A month as yyyy-MM (optional; defaults to the current month).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> MonthlySummary(int userId, string role, int classId, string? month, CancellationToken ct)
    {
        var denied = await CheckClassAccess(userId, role, classId, ct);
        if (denied is not null) return denied;
        if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Fail(400, "Use a month in the form yyyy-MM");
        var last = first.AddMonths(1).AddDays(-1);

        var roster = await studentDal.ListActiveStudentsInClass(classId, orderByLastName: false, ct);
        var rows = await attendanceDal.ListAttendanceForStudents(roster.Select(s => s.Id).ToList(), first, last, ct);
        var byStudent = rows.ToLookup(r => r.StudentId);
        var items = roster.Select(s =>
        {
            var days = byStudent[s.Id].ToList();
            var pct = days.Count == 0 ? (double?)null : Math.Round(100d * days.Count(d => Attended(d.Status)) / days.Count, 1);
            return new
            {
                s.Id,
                s.AdmissionNumber,
                name = s.FirstName + " " + s.LastName,
                present = days.Count(d => d.Status == "Present"),
                late = days.Count(d => d.Status == "Late"),
                absent = days.Count(d => d.Status == "Absent"),
                leave = days.Count(d => d.Status == "Leave"),
                marked = days.Count,
                percentage = pct,
                low = pct < CentreClock.LowAttendancePercent
            };
        }).ToList();

        var classPct = rows.Count == 0 ? (double?)null : Math.Round(100d * rows.Count(r => Attended(r.Status)) / rows.Count, 1);
        return ApiReply.Create(200, "Monthly attendance loaded", new
        {
            month = first.ToString("yyyy-MM"),
            classRoomId = classId,
            workingDays = rows.Select(r => r.Date).Distinct().Count(),
            classPercentage = classPct,
            lowThreshold = CentreClock.LowAttendancePercent,
            lowCount = items.Count(i => i.low),
            items
        });
    }

    /// <summary>
    /// The signed-in student's own attendance (last 120 days, or one month) with totals.
    /// Validations: the account must have a student record (404); an optional month in yyyy-MM form.
    /// DAL: StudentDAL.GetStudentByUserId, AttendanceDAL.ListStudentAttendance (USP_Tuition_ListStudentAttendance).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="month">A month as yyyy-MM (optional; defaults to the current month).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> ForStudent(int userId, string? month, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        if (student is null) return ApiReply.Fail(404, "Student record not found");

        DateOnly? from = null, to = null;
        if (!string.IsNullOrWhiteSpace(month))
        {
            if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Fail(400, "Use a month in the form yyyy-MM");
            from = first;
            to = first.AddMonths(1).AddDays(-1);
        }
        var rows = await attendanceDal.ListStudentAttendance(student.Id, from, to, take: 120, ct);
        var present = rows.Count(a => Attended(a.Status));
        var percentage = rows.Count == 0 ? 0 : Math.Round(100d * present / rows.Count, 1);
        return ApiReply.Create(200, "Attendance loaded", new
        {
            records = rows,
            total = rows.Count,
            present,
            late = rows.Count(a => a.Status == "Late"),
            absent = rows.Count(a => a.Status == "Absent"),
            leave = rows.Count(a => a.Status == "Leave"),
            percentage,
            low = rows.Count > 0 && percentage < CentreClock.LowAttendancePercent,
            lowThreshold = CentreClock.LowAttendancePercent,
            month,
        });
    }

    /// <summary>The class must be active (404); a teacher must be assigned to it (403).</summary>
    private async Task<ServiceResult?> CheckClassAccess(int userId, string role, int classId, CancellationToken ct)
    {
        if (!await classDal.IsClassActive(classId, ct)) return ApiReply.Fail(404, "Class not found");
        if (role == "Teacher" && !await teacherDal.IsAssignedToClass(userId, classId, ct))
            return ApiReply.Fail(403, "You are not assigned to this class");
        return null;
    }
}
