using System.Data.Common;
using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for teacher check-in / check-out and admin-marked teacher attendance.
/// Procedures: StoredProcedures/07_Attendance.sql.
/// </summary>
public sealed class TeacherAttendanceDAL(DbHelper db)
{
    /// <summary>
    /// A teacher's record for one day.
    /// Procedure: USP_Tuition_ListTeacherAttendance.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="date">The day.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The record, or null when the teacher has none that day.</returns>
    public async Task<TeacherAttendance?> GetTeacherAttendance(int teacherId, DateOnly date, CancellationToken ct) =>
        (await List(teacherId, null, date, date, ct)).SingleOrDefault();

    /// <summary>A teacher's records between two dates, newest first. Procedure: USP_Tuition_ListTeacherAttendance.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="from">The first day (inclusive).</param>
    /// <param name="to">The last day (inclusive).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherAttendance>> ListTeacherAttendance(int teacherId, DateOnly from, DateOnly to, CancellationToken ct)
        => List(teacherId, null, from, to, ct);

    /// <summary>Some teachers' records for one day, keyed by teacher id. Procedure: USP_Tuition_ListTeacherAttendance.</summary>
    /// <param name="date">The day.</param>
    /// <param name="teacherIds">The teachers to include.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The rows found, keyed by id.</returns>
    public async Task<Dictionary<int, TeacherAttendance>> ListTeacherAttendanceForDay(
        DateOnly date,
        IReadOnlyCollection<int> teacherIds,
        CancellationToken ct)
        =>
            (await List(null, Db.IdList(teacherIds), date, date, ct)).ToDictionary(r => r.TeacherUserId);

    /// <summary>Every teacher record between two dates. Procedure: USP_Tuition_ListTeacherAttendance.</summary>
    /// <param name="from">The first day (inclusive).</param>
    /// <param name="to">The last day (inclusive).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherAttendance>> ListTeacherAttendanceBetween(DateOnly from, DateOnly to, CancellationToken ct)
        => List(null, null, from, to, ct);

    private Task<List<TeacherAttendance>> List(int? teacherId, string? teacherIds, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListTeacherAttendance", Map, ct,
            Db.In("p_TeacherUserId", teacherId), Db.In("p_TeacherUserIds", teacherIds), Db.In("p_FromDate", from), Db.In("p_ToDate", to));

    /// <summary>
    /// Adds a teacher's record for a day and fills in its Id.
    /// Procedure: USP_Tuition_InsertTeacherAttendance.
    /// </summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>False when the teacher already has a record that day (for example a double-clicked check-in).</returns>
    public async Task<bool> InsertTeacherAttendance(TeacherAttendance r, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int64);
        try
        {
            await db.ExecuteAsync(
                "USP_Tuition_InsertTeacherAttendance",
                ct,
                Db.In("p_TeacherUserId", r.TeacherUserId),
                Db.In("p_Date", r.Date),
                Db.In("p_Status", r.Status),
                Db.In("p_CheckInAtUtc", r.CheckInAtUtc),
                Db.In("p_CheckOutAtUtc", r.CheckOutAtUtc),
                Db.In("p_Remarks", r.Remarks),
                Db.In("p_MarkedByUserId", r.MarkedByUserId),
                Db.In("p_UpdatedAtUtc", r.UpdatedAtUtc),
                newId);
        }
        catch (MySqlException ex) when (Db.IsDuplicateKey(ex))
        {
            return false;
        }
        r.Id = Convert.ToInt64(newId.Value);
        return true;
    }

    /// <summary>Saves every field of an existing teacher record. Procedure: USP_Tuition_UpdateTeacherAttendance.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateTeacherAttendance(TeacherAttendance r, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_UpdateTeacherAttendance",
            ct,
            Db.In("p_Id", r.Id),
            Db.In("p_Status", r.Status),
            Db.In("p_CheckInAtUtc", r.CheckInAtUtc),
            Db.In("p_CheckOutAtUtc", r.CheckOutAtUtc),
            Db.In("p_Remarks", r.Remarks),
            Db.In("p_MarkedByUserId", r.MarkedByUserId),
            Db.In("p_UpdatedAtUtc", r.UpdatedAtUtc));

    private static TeacherAttendance Map(DbDataReader r) => new()
    {
        Id = r.Long("Id"),
        TeacherUserId = r.Int("TeacherUserId"),
        Date = r.Date("Date"),
        Status = r.Str("Status"),
        CheckInAtUtc = r.NullableDateTime("CheckInAtUtc"),
        CheckOutAtUtc = r.NullableDateTime("CheckOutAtUtc"),
        Remarks = r.NullableStr("Remarks"),
        MarkedByUserId = r.NullableInt("MarkedByUserId"),
        UpdatedAtUtc = r.DateTime("UpdatedAtUtc"),
    };
}
