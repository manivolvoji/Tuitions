using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for teacher attendance: teachers check in and out themselves; admins see the register,
/// monthly summaries, and can set any day's status (including future leave).
/// A check-in after <see cref="CentreClock.TeacherLateAfter"/> (centre time) is Late.
/// </summary>
public sealed class TeacherAttendanceBAL(TeacherAttendanceDAL teacherAttendanceDal, TeacherDAL teacherDal)
{
    /// <summary>The statuses a teacher's day can have.</summary>
    public static readonly string[] Statuses = ["Present", "Late", "Half day", "Absent", "Leave"];

    private static bool Attended(string status) => status is "Present" or "Late" or "Half day";

    /// <summary>
    /// Today's record for the check-in card, and whether the teacher can check in or out now.
    /// DAL: TeacherAttendanceDAL.GetTeacherAttendance (USP_Tuition_ListTeacherAttendance).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Today(int teacherId, CancellationToken ct)
    {
        var today = CentreClock.Today;
        var record = await teacherAttendanceDal.GetTeacherAttendance(teacherId, today, ct);
        var blocked = record is not null && record.CheckInAtUtc is null && record.Status is "Leave" or "Absent";
        return ApiReply.Create(200, "Today's attendance loaded", new
        {
            date = today,
            record = record is null ? null : View(record),
            lateAfter = CentreClock.TeacherLateAfter.ToString("HH:mm"),
            timeZone = CentreClock.Zone.Id,
            canCheckIn = record?.CheckInAtUtc is null && !blocked,
            canCheckOut = record?.CheckInAtUtc is not null && record.CheckOutAtUtc is null,
            blockedReason = blocked ? $"You are marked {record!.Status.ToLowerInvariant()} today. Ask an admin if this is wrong." : null
        });
    }

    /// <summary>
    /// Checks the teacher in for today; Present, or Late after the cut-off time.
    /// Validations: the teacher must be active (403); not already checked in today (409); not marked Leave or
    /// Absent today. A second check-in at the same moment is rejected by the unique (teacher, date) index (409).
    /// DAL: TeacherDAL.TeacherExists, TeacherAttendanceDAL.GetTeacherAttendance,
    /// TeacherAttendanceDAL.InsertTeacherAttendance / UpdateTeacherAttendance.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> CheckIn(int teacherId, CancellationToken ct)
    {
        if (!await teacherDal.TeacherExists(teacherId, activeOnly: true, ct))
            return ApiReply.Fail(403, "Only active teachers can check in");
        var now = CentreClock.Now;
        var today = DateOnly.FromDateTime(now);
        var record = await teacherAttendanceDal.GetTeacherAttendance(teacherId, today, ct);
        if (record?.CheckInAtUtc is not null) return ApiReply.Fail(409, "You have already checked in today");
        if (record is not null && record.Status is "Leave" or "Absent")
            return ApiReply.Fail(400, $"You are marked {record.Status.ToLowerInvariant()} today. Ask an admin if this is wrong.");

        var isNew = record is null;
        record ??= new TeacherAttendance { TeacherUserId = teacherId, Date = today };
        record.CheckInAtUtc = DateTime.UtcNow;
        record.Status = TimeOnly.FromDateTime(now) > CentreClock.TeacherLateAfter ? "Late" : "Present";
        record.MarkedByUserId = teacherId;
        record.UpdatedAtUtc = DateTime.UtcNow;
        if (isNew)
        {
            // A double click can send two check-ins; the unique (teacher, date) index rejects the second.
            if (!await teacherAttendanceDal.InsertTeacherAttendance(record, ct))
                return ApiReply.Fail(409, "You have already checked in today");
        }
        else await teacherAttendanceDal.UpdateTeacherAttendance(record, ct);

        return ApiReply.Create(200, record.Status == "Late"
            ? $"Checked in late at {now:h:mm tt}"
            : $"Checked in at {now:h:mm tt}", View(record));
    }

    /// <summary>
    /// Checks the teacher out for today.
    /// Validations: must have checked in today (400); not already checked out (409).
    /// DAL: TeacherAttendanceDAL.GetTeacherAttendance, TeacherAttendanceDAL.UpdateTeacherAttendance (USP_Tuition_UpdateTeacherAttendance).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> CheckOut(int teacherId, CancellationToken ct)
    {
        var record = await teacherAttendanceDal.GetTeacherAttendance(teacherId, CentreClock.Today, ct);
        if (record?.CheckInAtUtc is null) return ApiReply.Fail(400, "Check in before checking out");
        if (record.CheckOutAtUtc is not null) return ApiReply.Fail(409, "You have already checked out today");
        record.CheckOutAtUtc = DateTime.UtcNow;
        record.UpdatedAtUtc = DateTime.UtcNow;
        await teacherAttendanceDal.UpdateTeacherAttendance(record, ct);
        return ApiReply.Create(200, $"Checked out at {CentreClock.Now:h:mm tt}", View(record));
    }

    /// <summary>
    /// The teacher's own records for a month (default: this month) with a summary.
    /// Validation: month in yyyy-MM form.
    /// DAL: TeacherAttendanceDAL.ListTeacherAttendance (USP_Tuition_ListTeacherAttendance).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="month">A month as yyyy-MM (optional; defaults to the current month).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Mine(int teacherId, string? month, CancellationToken ct)
    {
        if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Fail(400, "Use a month in the form yyyy-MM");
        var rows = await teacherAttendanceDal.ListTeacherAttendance(teacherId, first, first.AddMonths(1).AddDays(-1), ct);
        return ApiReply.Create(200, "Attendance loaded", new
        {
            month = first.ToString("yyyy-MM"),
            records = rows.Select(View),
            summary = Summarise(rows),
        });
    }

    /// <summary>
    /// Admin register: every active teacher and their record for the day (default today).
    /// DAL: TeacherDAL.ListActiveTeacherNames, TeacherAttendanceDAL.ListTeacherAttendanceForDay.
    /// </summary>
    /// <param name="date">The day.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Register(DateOnly? date, CancellationToken ct)
    {
        var day = date ?? CentreClock.Today;
        var teachers = await teacherDal.ListActiveTeacherNames(ct);
        var marks = await teacherAttendanceDal.ListTeacherAttendanceForDay(day, teachers.Select(t => t.Id).ToList(), ct);
        var items = teachers.Select(t => new
        {
            t.Id,
            t.FirstName,
            t.LastName,
            t.EmployeeNumber,
            attendance = marks.TryGetValue(t.Id, out var r) ? View(r) : null,
        }).ToList();
        return ApiReply.Create(200, "Teacher register loaded", new
        {
            date = day,
            items,
            statuses = Statuses,
            lateAfter = CentreClock.TeacherLateAfter.ToString("HH:mm"),
            counts = new
            {
                total = items.Count,
                marked = marks.Count,
                present = marks.Values.Count(r => Attended(r.Status)),
                absent = marks.Values.Count(r => r.Status == "Absent"),
                leave = marks.Values.Count(r => r.Status == "Leave")
            }
        });
    }

    /// <summary>
    /// Admin sets a teacher's status for a day (insert or update).
    /// Validations: status valid; only Leave for a future date, and at most 90 days ahead; remarks up to 300
    /// characters; the teacher must be active (404).
    /// DAL: TeacherDAL.TeacherExists, TeacherAttendanceDAL.GetTeacherAttendance,
    /// TeacherAttendanceDAL.InsertTeacherAttendance / UpdateTeacherAttendance.
    /// </summary>
    /// <param name="adminId">The signed-in admin's user id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Mark(int adminId, TeacherAttendanceMarkRequest request, CancellationToken ct)
    {
        if (!Statuses.Contains(request.Status)) return ApiReply.Fail(400, "Use Present, Late, Half day, Absent or Leave");
        if (request.Date > CentreClock.Today && request.Status != "Leave")
            return ApiReply.Fail(400, "Only leave can be recorded for a future date");
        if (request.Date > CentreClock.Today.AddDays(90)) return ApiReply.Fail(400, "Leave can be recorded up to 90 days ahead");
        if ((request.Remarks?.Length ?? 0) > 300) return ApiReply.Fail(400, "Keep remarks under 300 characters");
        if (!await teacherDal.TeacherExists(request.TeacherUserId, activeOnly: true, ct))
            return ApiReply.Fail(404, "Active teacher not found");

        var record = await teacherAttendanceDal.GetTeacherAttendance(request.TeacherUserId, request.Date, ct);
        var isNew = record is null;
        record ??= new TeacherAttendance { TeacherUserId = request.TeacherUserId, Date = request.Date };
        record.Status = request.Status;
        record.Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        record.MarkedByUserId = adminId;
        record.UpdatedAtUtc = DateTime.UtcNow;
        if (isNew)
        {
            // Two admins saving the same new day at once: the old code failed with a 500 here; this reports a 409.
            if (!await teacherAttendanceDal.InsertTeacherAttendance(record, ct))
                return ApiReply.Fail(409, "This day was just recorded by someone else. Reload and try again.");
        }
        else await teacherAttendanceDal.UpdateTeacherAttendance(record, ct);
        return ApiReply.Create(200, "Teacher attendance saved", View(record));
    }

    /// <summary>
    /// Admin monthly summary for every active teacher.
    /// Validation: month in yyyy-MM form.
    /// DAL: TeacherDAL.ListActiveTeacherNames, TeacherAttendanceDAL.ListTeacherAttendanceBetween.
    /// </summary>
    /// <param name="month">A month as yyyy-MM (optional; defaults to the current month).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> MonthlySummary(string? month, CancellationToken ct)
    {
        if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Fail(400, "Use a month in the form yyyy-MM");
        var teachers = await teacherDal.ListActiveTeacherNames(ct);
        var rows = (await teacherAttendanceDal.ListTeacherAttendanceBetween(
            first,
            first.AddMonths(1).AddDays(-1),
            ct)).ToLookup(r => r.TeacherUserId);
        return ApiReply.Create(200, "Teacher monthly attendance loaded", new
        {
            month = first.ToString("yyyy-MM"),
            items = teachers.Select(t => new
            {
                t.Id,
                name = t.FirstName + " " + t.LastName,
                t.EmployeeNumber,
                summary = Summarise(rows[t.Id].ToList()),
            }),
        });
    }

    // ---- shaping ----

    /// <summary>How one day's record is returned to the client. Times are sent as UTC.</summary>
    private static object View(TeacherAttendance r) => new
    {
        r.Id,
        r.Date,
        r.Status,
        r.Remarks,
        checkInAtUtc = r.CheckInAtUtc is { } i ? CentreClock.AsUtc(i) : (DateTime?)null,
        checkOutAtUtc = r.CheckOutAtUtc is { } o ? CentreClock.AsUtc(o) : (DateTime?)null,
        hoursWorked = r.CheckInAtUtc is { } a && r.CheckOutAtUtc is { } b ? Math.Round((b - a).TotalHours, 1) : (double?)null
    };

    /// <summary>Counts per status, attendance percentage (Present, Late and Half day count) and hours worked.</summary>
    private static object Summarise(IReadOnlyCollection<TeacherAttendance> rows)
    {
        var hours = rows.Where(r => r.CheckInAtUtc.HasValue
            && r.CheckOutAtUtc.HasValue).Sum(r => (r.CheckOutAtUtc!.Value - r.CheckInAtUtc!.Value).TotalHours);
        return new
        {
            present = rows.Count(r => r.Status == "Present"),
            late = rows.Count(r => r.Status == "Late"),
            halfDay = rows.Count(r => r.Status == "Half day"),
            absent = rows.Count(r => r.Status == "Absent"),
            leave = rows.Count(r => r.Status == "Leave"),
            marked = rows.Count,
            percentage = rows.Count == 0 ? (double?)null : Math.Round(100d * rows.Count(r => Attended(r.Status)) / rows.Count, 1),
            hoursWorked = Math.Round(hours, 1),
        };
    }
}
