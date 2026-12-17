using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>One student's mark to save, and the absence notice to send with it (if any).</summary>
/// <param name="StudentUserId">The student's login account, used for the notice.</param>
/// <param name="NotifyAbsence">True to send the student an "Absent" / "Leave" notice.</param>
public sealed record AttendanceToSave(int StudentId, int StudentUserId, string Status, bool NotifyAbsence);

/// <summary>
/// Data access for student daily attendance.
/// Procedures: StoredProcedures/07_Attendance.sql.
/// </summary>
public sealed class AttendanceDAL(DbHelper db)
{
    /// <summary>
    /// Saved attendance for some students on one day, keyed by student id, with the marker's name.
    /// Procedure: USP_Tuition_ListAttendanceForDay.
    /// </summary>
    /// <param name="date">The day.</param>
    /// <param name="studentIds">The students to include.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The rows found, keyed by id.</returns>
    public async Task<Dictionary<int, AttendanceMarkResponse>> ListAttendanceForDay(
        DateOnly date,
        IReadOnlyCollection<int> studentIds,
        CancellationToken ct)
        =>
            (await db.QueryAsync(
                "USP_Tuition_ListAttendanceForDay",
                r => new AttendanceMarkResponse(r.Int("Id"), r.Int("StudentId"), r.Str("Status"), r.NullableStr("MarkedBy")),
                ct,
                Db.In("p_Date", date),
                Db.In("p_StudentIds", Db.IdList(studentIds)))).ToDictionary(m => m.StudentId);

    /// <summary>
    /// Saves a register in one transaction: each mark is inserted or updated, and an absence notice is added
    /// for each entry that asks for one.
    /// Procedures: USP_Tuition_SaveAttendance, USP_Tuition_InsertNotifications.
    /// </summary>
    /// <param name="date">The day being marked.</param>
    /// <param name="markedByUserId">The admin or teacher saving the register.</param>
    /// <param name="entries">The students whose status changes.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task SaveAttendanceRegister(
        DateOnly date,
        int markedByUserId,
        IReadOnlyCollection<AttendanceToSave> entries,
        CancellationToken ct)
        =>
            db.InTransactionAsync(async tx =>
            {
                foreach (var e in entries)
                {
                    await SaveAttendance(tx, e.StudentId, date, e.Status, markedByUserId, ct);
                    if (e.NotifyAbsence) await NotifyAbsence(tx, e.StudentUserId, e.Status, date, ct);
                }
                return true;
            }, ct);

    /// <summary>
    /// Marks one student for one day (insert or update), in one transaction with the absence notice if
    /// the status became Absent or Leave.
    /// Procedures: USP_Tuition_SaveAttendance, USP_Tuition_InsertNotifications.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="studentUserId">The student's user id.</param>
    /// <param name="date">The day.</param>
    /// <param name="status">The status to set.</param>
    /// <param name="markedByUserId">The user recording the attendance.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The record's id.</returns>
    public async Task<int> SaveAttendance(
        int studentId,
        int studentUserId,
        DateOnly date,
        string status,
        int markedByUserId,
        CancellationToken ct)
    {
        var id = 0;
        await db.InTransactionAsync(async tx =>
        {
            string? prior;
            (id, prior) = await SaveAttendance(tx, studentId, date, status, markedByUserId, ct);
            if (status is "Absent" or "Leave" && prior != status) await NotifyAbsence(tx, studentUserId, status, date, ct);
            return true;
        }, ct);
        return id;
    }

    private static async Task<(int Id, string? PriorStatus)> SaveAttendance(
        DbTransactionContext tx,
        int studentId,
        DateOnly date,
        string status,
        int markedByUserId,
        CancellationToken ct)
    {
        var id = Db.Out("p_Id", MySqlDbType.Int32);
        var prior = Db.Out("p_PriorStatus", MySqlDbType.VarChar);
        await tx.ExecuteAsync(
            "USP_Tuition_SaveAttendance",
            ct,
            Db.In("p_StudentId", studentId),
            Db.In("p_Date", date),
            Db.In("p_Status", status),
            Db.In("p_MarkedByUserId", markedByUserId),
            id,
            prior);
        return (Convert.ToInt32(id.Value), prior.Value as string);
    }

    private static Task NotifyAbsence(DbTransactionContext tx, int studentUserId, string status, DateOnly date, CancellationToken ct) =>
        NotificationDAL.InsertNotifications(tx, [studentUserId], "AttendanceAlert",
            $"Attendance marked {status.ToLowerInvariant()}",
            $"Your attendance for {date:dd MMM yyyy} was marked {status.ToLowerInvariant()}.",
            "/student/attendance", ct);

    /// <summary>
    /// One student's days, newest first, optionally between two dates, at most <paramref name="take"/> rows.
    /// Procedure: USP_Tuition_ListStudentAttendance.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="from">The first day (inclusive).</param>
    /// <param name="to">The last day (inclusive).</param>
    /// <param name="take">Rows to return at most.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<AttendanceDayResponse>> ListStudentAttendance(
        int studentId,
        DateOnly? from,
        DateOnly? to,
        int take,
        CancellationToken ct)
        =>
            db.QueryAsync("USP_Tuition_ListStudentAttendance", r => new AttendanceDayResponse(r.Date("Date"), r.Str("Status")),
                ct, Db.In("p_StudentId", studentId), Db.In("p_FromDate", from), Db.In("p_ToDate", to), Db.In("p_Take", take));

    /// <summary>Every status a student has been marked with. Procedure: USP_Tuition_ListStudentAttendanceStatuses.</summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<string>> ListStudentAttendanceStatuses(int studentId, CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListStudentAttendanceStatuses", r => r.Str("Status"), ct, Db.In("p_StudentId", studentId));

    /// <summary>
    /// Attendance of some students between two dates.
    /// Procedure: USP_Tuition_ListAttendanceForStudents.
    /// </summary>
    /// <param name="studentIds">The students to include.</param>
    /// <param name="from">The first day (inclusive).</param>
    /// <param name="to">The last day (inclusive).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentAttendanceDayResponse>> ListAttendanceForStudents(
        IReadOnlyCollection<int> studentIds,
        DateOnly from,
        DateOnly to,
        CancellationToken ct)
        =>
            db.QueryAsync(
                "USP_Tuition_ListAttendanceForStudents",
                r => new StudentAttendanceDayResponse(r.Int("StudentId"), r.Date("Date"), r.Str("Status")),
                ct,
                Db.In("p_StudentIds", Db.IdList(studentIds)),
                Db.In("p_FromDate", from),
                Db.In("p_ToDate", to));
}
