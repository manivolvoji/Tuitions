using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for announcements.
/// Procedures: StoredProcedures/06_Communication.sql.
/// </summary>
public sealed class AnnouncementDAL(DbHelper db)
{
    /// <summary>Every announcement that has not expired, newest first. Procedure: USP_Tuition_ListCurrentAnnouncements.</summary>
    /// <param name="nowUtc">The current time (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<AnnouncementResponse>> ListCurrentAnnouncements(DateTime nowUtc, CancellationToken ct)
        => List(nowUtc, false, null, null, ct);

    /// <summary>
    /// Current centre-wide announcements plus those for one class (a student's view).
    /// Procedure: USP_Tuition_ListCurrentAnnouncements.
    /// </summary>
    /// <param name="classId">The student's class, or null when the student has none (centre-wide only).</param>
    /// <param name="nowUtc">The current time (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<AnnouncementResponse>> ListCurrentAnnouncementsForClass(int? classId, DateTime nowUtc, CancellationToken ct)
        => List(nowUtc, true, classId, null, ct);

    /// <summary>
    /// Current centre-wide announcements plus those for the classes a teacher is assigned to.
    /// Procedure: USP_Tuition_ListCurrentAnnouncements.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="nowUtc">The current time (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<AnnouncementResponse>> ListCurrentAnnouncementsForTeacher(int teacherId, DateTime nowUtc, CancellationToken ct)
        => List(nowUtc, false, null, teacherId, ct);

    private Task<List<AnnouncementResponse>> List(DateTime nowUtc, bool forClass, int? classId, int? teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListCurrentAnnouncements",
            r => new AnnouncementResponse(
                r.Int("Id"),
                r.Str("Title"),
                r.Str("Message"),
                r.NullableInt("ClassRoomId"),
                r.DateTime("CreatedDate"),
                r.NullableDateTime("ExpiryDate")),
            ct,
            Db.In("p_NowUtc", nowUtc),
            Db.In("p_ForClass", forClass),
            Db.In("p_ClassRoomId", classId),
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>Publishes an announcement and fills in its Id. Procedure: USP_Tuition_InsertAnnouncement.</summary>
    /// <param name="a">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertAnnouncement(Announcement a, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertAnnouncement",
            ct,
            Db.In("p_Title", a.Title),
            Db.In("p_Message", a.Message),
            Db.In("p_ClassRoomId", a.ClassRoomId),
            Db.In("p_ExpiryDate", a.ExpiryDate),
            Db.In("p_CreatedByUserId", a.CreatedByUserId),
            Db.In("p_CreatedDate", a.CreatedDate),
            newId);
        a.Id = Convert.ToInt32(newId.Value);
    }
}
