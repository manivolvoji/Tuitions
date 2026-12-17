using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for study materials, and the checks that decide who may download an uploaded file.
/// Procedures: StoredProcedures/09_Learning.sql.
/// </summary>
public sealed class StudyMaterialDAL(DbHelper db)
{
    /// <summary>
    /// One page of active study materials, newest first, filtered as <paramref name="filter"/> says.
    /// Procedure: USP_Tuition_ListStudyMaterials (returns the total, then the page).
    /// </summary>
    /// <param name="filter">Which rows to list.</param>
    /// <param name="skip">Rows to skip (from paging).</param>
    /// <param name="take">Rows to return at most.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total number of matching rows and the rows of the requested page.</returns>
    public async Task<PagedResponse<StudyMaterialResponse>> ListStudyMaterials(
        StudyMaterialFilter filter,
        int skip,
        int take,
        CancellationToken ct)
    {
        var (total, rows) = await db.QueryPageAsync(
            "USP_Tuition_ListStudyMaterials",
            r => new StudyMaterialResponse(
                r.Long("Id"),
                r.Int("ClassRoomId"),
                r.Str("Name"),
                r.Str("Section"),
                r.Int("SubjectId"),
                r.Str("Subject"),
                r.Str("Title"),
                r.Str("Description"),
                r.Str("ResourceType"),
                r.Str("ResourceUrl"),
                r.DateTime("CreatedAtUtc"),
                r.Int("UploadedByUserId")),
            ct,
            Db.In("p_VisibleToClassId", filter.VisibleToClassId),
            Db.In("p_VisibleToTeacherId", filter.VisibleToTeacherId),
            Db.In("p_ClassRoomId", filter.ClassId),
            Db.In("p_SubjectId", filter.SubjectId),
            Db.In("p_Skip", skip),
            Db.In("p_Take", take));
        return new PagedResponse<StudyMaterialResponse>(total, rows);
    }

    /// <summary>One active study material. Procedure: USP_Tuition_GetActiveStudyMaterialById.</summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The material, or null.</returns>
    public Task<StudyMaterial?> GetActiveStudyMaterialById(long id, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveStudyMaterialById", r => new StudyMaterial
        {
            Id = r.Long("Id"),
            ClassRoomId = r.Int("ClassRoomId"),
            SubjectId = r.Int("SubjectId"),
            UploadedByUserId = r.Int("UploadedByUserId"),
            Title = r.Str("Title"),
            Description = r.Str("Description"),
            ResourceType = r.Str("ResourceType"),
            ResourceUrl = r.Str("ResourceUrl"),
            CreatedAtUtc = r.DateTime("CreatedAtUtc"),
            IsActive = r.Bool("IsActive"),
        }, ct, Db.In("p_StudyMaterialId", id));

    /// <summary>Publishes a study material and fills in its Id. Procedure: USP_Tuition_InsertStudyMaterial.</summary>
    /// <param name="m">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertStudyMaterial(StudyMaterial m, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int64);
        await db.ExecuteAsync(
            "USP_Tuition_InsertStudyMaterial",
            ct,
            Db.In("p_ClassRoomId", m.ClassRoomId),
            Db.In("p_SubjectId", m.SubjectId),
            Db.In("p_UploadedByUserId", m.UploadedByUserId),
            Db.In("p_Title", m.Title),
            Db.In("p_Description", m.Description),
            Db.In("p_ResourceType", m.ResourceType),
            Db.In("p_ResourceUrl", m.ResourceUrl),
            Db.In("p_CreatedAtUtc", m.CreatedAtUtc),
            newId);
        m.Id = Convert.ToInt64(newId.Value);
    }

    /// <summary>Hides a study material. Procedure: USP_Tuition_DeactivateStudyMaterial.</summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task DeactivateStudyMaterial(long id, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_DeactivateStudyMaterial", ct, Db.In("p_StudyMaterialId", id));

    /// <summary>
    /// True when the uploaded file (a URL ending in <paramref name="urlSuffix"/>) belongs to active material or homework
    /// of the student's class, or to the student's own submission. Procedure: USP_Tuition_IsFileVisibleToStudent.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="classId">The class id.</param>
    /// <param name="urlSuffix">The end of the file URL, /api/uploads/{name}.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> IsFileVisibleToStudent(int studentId, int classId, string urlSuffix, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync("USP_Tuition_IsFileVisibleToStudent", ct,
            Db.In("p_StudentId", studentId), Db.In("p_ClassRoomId", classId), Db.In("p_UrlSuffix", urlSuffix)));

    /// <summary>
    /// True when the uploaded file belongs to active material, homework or a submission for a class + subject the
    /// teacher teaches. Procedure: USP_Tuition_IsFileVisibleToTeacher.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="urlSuffix">The end of the file URL, /api/uploads/{name}.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> IsFileVisibleToTeacher(int teacherId, string urlSuffix, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync(
            "USP_Tuition_IsFileVisibleToTeacher",
            ct,
            Db.In("p_TeacherUserId", teacherId),
            Db.In("p_UrlSuffix", urlSuffix)));
}
