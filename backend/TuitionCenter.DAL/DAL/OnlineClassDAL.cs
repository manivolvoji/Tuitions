using System.Data.Common;
using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>A notice to send to a class's students together with an online-class change.</summary>
public sealed record ClassNotice(IReadOnlyCollection<int> StudentUserIds, string Title, string Message);

/// <summary>
/// Data access for online classes and who joined them.
/// Procedures: StoredProcedures/08_OnlineClasses.sql.
/// </summary>
public sealed class OnlineClassDAL(DbHelper db)
{
    /// <summary>
    /// One page of online classes for a student's class, a teacher, or (admin) everyone.
    /// Procedure: USP_Tuition_ListOnlineClasses (returns the total, then the page).
    /// </summary>
    /// <param name="filter">Which rows to list.</param>
    /// <param name="skip">Rows to skip (from paging).</param>
    /// <param name="take">Rows to return at most.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total number of matching rows and the rows of the requested page.</returns>
    public async Task<PagedResponse<OnlineClassResponse>> ListOnlineClasses(
        OnlineClassFilter filter,
        int skip,
        int take,
        CancellationToken ct)
    {
        var (total, rows) = await db.QueryPageAsync(
            "USP_Tuition_ListOnlineClasses",
            r => new OnlineClassResponse(
                r.Long("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Int("SubjectId"),
                r.Str("Subject"),
                r.Int("TeacherUserId"),
                r.Str("TeacherName"),
                r.Str("Title"),
                r.NullableStr("Description"),
                r.Str("Platform"),
                r.Str("MeetingUrl"),
                r.NullableStr("MeetingId"),
                r.NullableStr("Passcode"),
                r.DateTime("StartsAtUtc"),
                r.Int("DurationMinutes"),
                r.Str("Status"),
                r.NullableStr("RecordingUrl")),
            ct,
            Db.In("p_StudentClassId", filter.StudentClassId),
            Db.In("p_TeacherUserId", filter.TeacherId),
            Db.In("p_ClassRoomId", filter.ClassId),
            Db.In("p_Upcoming", filter.Upcoming),
            Db.In("p_NowUtc", filter.NowUtc),
            Db.In("p_Skip", skip),
            Db.In("p_Take", take));
        return new PagedResponse<OnlineClassResponse>(total, rows);
    }

    /// <summary>
    /// One online class; with <paramref name="classId"/>, only if it belongs to that class.
    /// Procedure: USP_Tuition_GetOnlineClassById.
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The class, or null.</returns>
    public Task<OnlineClass?> GetOnlineClassById(long id, int? classId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetOnlineClassById", Map, ct, Db.In("p_OnlineClassId", id), Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// Classes (not cancelled) of the same teacher or class starting strictly between two times, for clash checks.
    /// Procedure: USP_Tuition_ListNearbyOnlineClasses.
    /// </summary>
    /// <param name="excludeId">The class being edited (0 when creating).</param>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="startsAfterUtc">Only classes starting after this time (UTC).</param>
    /// <param name="startsBeforeUtc">Only classes starting before this time (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<OnlineClassSlotResponse>> ListNearbyOnlineClasses(
        long excludeId,
        int teacherId,
        int classId,
        DateTime startsAfterUtc,
        DateTime startsBeforeUtc,
        CancellationToken ct)
        =>
            db.QueryAsync(
                "USP_Tuition_ListNearbyOnlineClasses",
                r => new OnlineClassSlotResponse(
                    r.Int("TeacherUserId"),
                    r.DateTime("StartsAtUtc"),
                    r.Int("DurationMinutes"),
                    r.Str("Title")),
                ct,
                Db.In("p_ExcludeId", excludeId),
                Db.In("p_TeacherUserId", teacherId),
                Db.In("p_ClassRoomId", classId),
                Db.In("p_StartsAfterUtc", startsAfterUtc),
                Db.In("p_StartsBeforeUtc", startsBeforeUtc));

    /// <summary>
    /// Schedules a class and notifies the class's students, in one transaction; fills in the class's Id.
    /// Procedures: USP_Tuition_InsertOnlineClass, USP_Tuition_InsertNotifications.
    /// </summary>
    /// <param name="o">The row to save.</param>
    /// <param name="notice">The notification to send to the class's students with the change.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertOnlineClass(OnlineClass o, ClassNotice notice, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                var newId = Db.Out("p_NewId", MySqlDbType.Int64);
                await tx.ExecuteAsync(
                    "USP_Tuition_InsertOnlineClass",
                    ct,
                    Db.In("p_ClassRoomId", o.ClassRoomId),
                    Db.In("p_SubjectId", o.SubjectId),
                    Db.In("p_TeacherUserId", o.TeacherUserId),
                    Db.In("p_CreatedByUserId", o.CreatedByUserId),
                    Db.In("p_Title", o.Title),
                    Db.In("p_Description", o.Description),
                    Db.In("p_Platform", o.Platform),
                    Db.In("p_MeetingUrl", o.MeetingUrl),
                    Db.In("p_MeetingId", o.MeetingId),
                    Db.In("p_Passcode", o.Passcode),
                    Db.In("p_StartsAtUtc", o.StartsAtUtc),
                    Db.In("p_DurationMinutes", o.DurationMinutes),
                    Db.In("p_Status", o.Status),
                    Db.In("p_RecordingUrl", o.RecordingUrl),
                    Db.In("p_CreatedAtUtc", o.CreatedAtUtc),
                    newId);
                o.Id = Convert.ToInt64(newId.Value);
                await Notify(tx, notice, ct);
                return true;
            },
            ct);

    /// <summary>
    /// Saves an edited (or cancelled) class and, when given, notifies the class's students, in one transaction.
    /// Procedures: USP_Tuition_UpdateOnlineClass, USP_Tuition_InsertNotifications.
    /// </summary>
    /// <param name="notice">The notice to send, or null for none.</param>
    /// <param name="o">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateOnlineClass(OnlineClass o, ClassNotice? notice, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                await tx.ExecuteAsync(
                    "USP_Tuition_UpdateOnlineClass",
                    ct,
                    Db.In("p_OnlineClassId", o.Id),
                    Db.In("p_ClassRoomId", o.ClassRoomId),
                    Db.In("p_SubjectId", o.SubjectId),
                    Db.In("p_TeacherUserId", o.TeacherUserId),
                    Db.In("p_Title", o.Title),
                    Db.In("p_Description", o.Description),
                    Db.In("p_Platform", o.Platform),
                    Db.In("p_MeetingUrl", o.MeetingUrl),
                    Db.In("p_MeetingId", o.MeetingId),
                    Db.In("p_Passcode", o.Passcode),
                    Db.In("p_StartsAtUtc", o.StartsAtUtc),
                    Db.In("p_DurationMinutes", o.DurationMinutes),
                    Db.In("p_Status", o.Status),
                    Db.In("p_RecordingUrl", o.RecordingUrl),
                    Db.In("p_UpdatedAtUtc", o.UpdatedAtUtc));
                if (notice is not null) await Notify(tx, notice, ct);
                return true;
            },
            ct);

    private static Task Notify(DbTransactionContext tx, ClassNotice notice, CancellationToken ct) =>
        NotificationDAL.InsertNotifications(
            tx,
            notice.StudentUserIds,
            "OnlineClass",
            notice.Title,
            notice.Message,
            "/student/online-classes",
            ct);

    /// <summary>
    /// Number of students who joined each of the given classes (classes nobody joined are left out).
    /// Procedure: USP_Tuition_ListOnlineClassJoins.
    /// </summary>
    /// <param name="onlineClassIds">The online class ids to look at.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The rows found, keyed by id.</returns>
    public async Task<Dictionary<long, int>> CountOnlineClassJoins(IReadOnlyCollection<long> onlineClassIds, CancellationToken ct) =>
        (await ListJoins(onlineClassIds, null, ct)).GroupBy(j => j.OnlineClassId).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>Which of the given classes a student joined. Procedure: USP_Tuition_ListOnlineClassJoins.</summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="onlineClassIds">The online class ids to look at.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The ids found.</returns>
    public async Task<HashSet<long>> ListOnlineClassesJoinedByStudent(
        int studentId,
        IReadOnlyCollection<long> onlineClassIds,
        CancellationToken ct)
        =>
            (await ListJoins(onlineClassIds, studentId, ct)).Select(j => j.OnlineClassId).ToHashSet();

    /// <summary>When each student joined one class, keyed by student id. Procedure: USP_Tuition_ListOnlineClassJoins.</summary>
    /// <param name="onlineClassId">The online class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The rows found, keyed by id.</returns>
    public async Task<Dictionary<int, DateTime>> GetOnlineClassJoinTimes(long onlineClassId, CancellationToken ct) =>
        (await ListJoins([onlineClassId], null, ct)).ToDictionary(j => j.StudentId, j => j.JoinedAtUtc);

    private Task<List<(long OnlineClassId, int StudentId, DateTime JoinedAtUtc)>> ListJoins(
        IReadOnlyCollection<long> onlineClassIds,
        int? studentId,
        CancellationToken ct)
        =>
            onlineClassIds.Count == 0
                ? Task.FromResult(new List<(long, int, DateTime)>())
                : db.QueryAsync(
                    "USP_Tuition_ListOnlineClassJoins",
                    r => (r.Long("OnlineClassId"), r.Int("StudentId"), r.DateTime("JoinedAtUtc")),
                    ct,
                    Db.In("p_OnlineClassIds", string.Join(',', onlineClassIds)),
                    Db.In("p_StudentId", studentId));

    /// <summary>
    /// Records that a student joined a class.
    /// Procedure: USP_Tuition_InsertOnlineClassJoin.
    /// </summary>
    /// <param name="onlineClassId">The online class id.</param>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>False when the student had already joined (the unique index rejects a second row).</returns>
    public async Task<bool> InsertOnlineClassJoin(long onlineClassId, int studentId, CancellationToken ct)
    {
        try
        {
            await db.ExecuteAsync("USP_Tuition_InsertOnlineClassJoin", ct,
                Db.In("p_OnlineClassId", onlineClassId), Db.In("p_StudentId", studentId), Db.In("p_JoinedAtUtc", DateTime.UtcNow));
            return true;
        }
        catch (MySqlException ex) when (Db.IsDuplicateKey(ex))
        {
            return false;
        }
    }

    private static OnlineClass Map(DbDataReader r) => new()
    {
        Id = r.Long("Id"),
        ClassRoomId = r.Int("ClassRoomId"),
        SubjectId = r.Int("SubjectId"),
        TeacherUserId = r.Int("TeacherUserId"),
        CreatedByUserId = r.Int("CreatedByUserId"),
        Title = r.Str("Title"),
        Description = r.NullableStr("Description"),
        Platform = r.Str("Platform"),
        MeetingUrl = r.Str("MeetingUrl"),
        MeetingId = r.NullableStr("MeetingId"),
        Passcode = r.NullableStr("Passcode"),
        StartsAtUtc = r.DateTime("StartsAtUtc"),
        DurationMinutes = r.Int("DurationMinutes"),
        Status = r.Str("Status"),
        RecordingUrl = r.NullableStr("RecordingUrl"),
        CreatedAtUtc = r.DateTime("CreatedAtUtc"),
        UpdatedAtUtc = r.NullableDateTime("UpdatedAtUtc"),
    };
}
