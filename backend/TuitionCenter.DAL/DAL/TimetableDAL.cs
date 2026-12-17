using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for the weekly timetable (tuition_timetable).
/// Procedures: StoredProcedures/03_Academics.sql.
/// </summary>
public sealed class TimetableDAL(DbHelper db)
{
    /// <summary>
    /// Timetable periods, all or one class's, ordered by day then start time.
    /// Procedure: USP_Tuition_ListTimetable.
    /// </summary>
    /// <param name="classId">A class, or null for every class.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TimetableResponse>> ListTimetable(int? classId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListTimetable",
            r => new TimetableResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Int("TeacherUserId"),
                r.Int("SubjectId"),
                r.Str("Subject"),
                r.Int("DayOfWeek"),
                r.Time("StartTime"),
                r.Time("EndTime"),
                r.NullableStr("Room"),
                r.Int("PeriodNumber")),
            ct,
            Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// A class's timetable with subject and teacher names (student portal).
    /// Procedure: USP_Tuition_ListClassTimetable.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentTimetableResponse>> ListClassTimetable(int classId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListClassTimetable",
            r => new StudentTimetableResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("Subject"),
                r.Str("Teacher"),
                r.Int("DayOfWeek"),
                r.Time("StartTime"),
                r.Time("EndTime"),
                r.NullableStr("Room"),
                r.Int("PeriodNumber")),
            ct,
            Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// A teacher's periods in the classes they are assigned to (teacher portal).
    /// Procedure: USP_Tuition_ListTeacherTimetable.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherTimetableResponse>> ListTeacherTimetable(int teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListTeacherTimetable",
            r => new TeacherTimetableResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Str("Subject"),
                r.Int("DayOfWeek"),
                r.Time("StartTime"),
                r.Time("EndTime"),
                r.NullableStr("Room"),
                r.Int("PeriodNumber")),
            ct,
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>
    /// True when the class or the teacher already has a period overlapping this time on that day.
    /// Procedure: USP_Tuition_TimetableHasClash.
    /// </summary>
    /// <param name="dayOfWeek">The day of the week (1 = Monday … 7 = Sunday).</param>
    /// <param name="classId">The class id.</param>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="start">The period's start time.</param>
    /// <param name="end">The period's end time.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> TimetableHasClash(int dayOfWeek, int classId, int teacherId, TimeOnly start, TimeOnly end, CancellationToken ct)
        =>
            Convert.ToBoolean(await db.ScalarAsync("USP_Tuition_TimetableHasClash", ct,
                Db.In("p_DayOfWeek", dayOfWeek), Db.In("p_ClassRoomId", classId), Db.In("p_TeacherUserId", teacherId),
                Db.In("p_StartTime", start.ToTimeSpan()), Db.In("p_EndTime", end.ToTimeSpan())));

    /// <summary>
    /// Adds a timetable period and fills in its Id.
    /// Procedure: USP_Tuition_InsertTimetableEntry.
    /// </summary>
    /// <param name="t">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertTimetableEntry(TimetableEntry t, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertTimetableEntry",
            ct,
            Db.In("p_ClassRoomId", t.ClassRoomId),
            Db.In("p_SubjectId", t.SubjectId),
            Db.In("p_TeacherUserId", t.TeacherUserId),
            Db.In("p_DayOfWeek", t.DayOfWeek),
            Db.In("p_StartTime", t.StartTime.ToTimeSpan()),
            Db.In("p_EndTime", t.EndTime.ToTimeSpan()),
            Db.In("p_Room", t.Room),
            Db.In("p_PeriodNumber", t.PeriodNumber),
            newId);
        t.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>
    /// Removes a timetable period.
    /// Procedure: USP_Tuition_DeleteTimetableEntry.
    /// </summary>
    /// <param name="timetableId">The timetable period id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>False when the period does not exist.</returns>
    public async Task<bool> DeleteTimetableEntry(int timetableId, CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync("USP_Tuition_DeleteTimetableEntry", ct, Db.In("p_TimetableId", timetableId))) > 0;
}
