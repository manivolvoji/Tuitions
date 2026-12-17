using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for classes and the subjects taught in each class.
/// Procedures: StoredProcedures/03_Academics.sql.
/// </summary>
public sealed class ClassDAL(DbHelper db)
{
    /// <summary>
    /// Active classes with the number of active students in each, ordered by id.
    /// Procedure: USP_Tuition_ListActiveClasses.
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<ClassListResponse>> ListActiveClasses(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListActiveClasses",
            r => new ClassListResponse(
                r.Int("Id"),
                r.Str("Name"),
                r.Str("Section"),
                r.Str("AcademicYear"),
                r.Int("Capacity"),
                r.NullableInt("ClassTeacherId"),
                Convert.ToInt32(r["Students"])),
            ct);

    /// <summary>
    /// Active classes (id, name, section, year), optionally only those a teacher is assigned to.
    /// Procedure: USP_Tuition_ListActiveClassSummaries.
    /// </summary>
    /// <param name="teacherId">A teacher's user id, or null for every active class.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<ClassSummaryResponse>> ListActiveClassSummaries(int? teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListActiveClassSummaries",
            r => new ClassSummaryResponse(r.Int("Id"), r.Str("Name"), r.Str("Section"), r.Str("AcademicYear")),
            ct,
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>
    /// One active class.
    /// Procedure: USP_Tuition_GetActiveClassById.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The class, or null when it does not exist or is inactive.</returns>
    public Task<ClassRoom?> GetActiveClassById(int classId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveClassById", r => new ClassRoom
        {
            Id = r.Int("Id"),
            Name = r.Str("Name"),
            Section = r.Str("Section"),
            AcademicYear = r.Str("AcademicYear"),
            Capacity = r.Int("Capacity"),
            IsActive = r.Bool("IsActive"),
            ClassTeacherId = r.NullableInt("ClassTeacherId"),
            UpdatedDate = r.NullableDateTime("UpdatedDate"),
            CreatedDate = r.DateTime("CreatedDate"),
        }, ct, Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// True when the class exists and is active.
    /// Procedure: USP_Tuition_GetActiveClassById.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> IsClassActive(int classId, CancellationToken ct) => await GetActiveClassById(classId, ct) is not null;

    /// <summary>
    /// True when another class already has this name, section and academic year.
    /// Procedure: USP_Tuition_ClassExists.
    /// </summary>
    /// <param name="exceptClassId">The class being edited, or null when creating.</param>
    /// <param name="name">The name.</param>
    /// <param name="section">The section.</param>
    /// <param name="academicYear">The academic year.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> ClassExists(string name, string section, string academicYear, int? exceptClassId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync(
            "USP_Tuition_ClassExists",
            ct,
            Db.In("p_Name", name),
            Db.In("p_Section", section),
            Db.In("p_AcademicYear", academicYear),
            Db.In("p_ExceptClassRoomId", exceptClassId)));

    /// <summary>Number of active classes. Procedure: USP_Tuition_CountActiveClasses.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of matching rows.</returns>
    public async Task<int> CountActiveClasses(CancellationToken ct)
        => Convert.ToInt32(await db.ScalarAsync("USP_Tuition_CountActiveClasses", ct));

    /// <summary>
    /// Creates an active class and fills in its Id.
    /// Procedure: USP_Tuition_InsertClass.
    /// </summary>
    /// <param name="c">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertClass(ClassRoom c, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertClass",
            ct,
            Db.In("p_Name", c.Name),
            Db.In("p_Section", c.Section),
            Db.In("p_AcademicYear", c.AcademicYear),
            Db.In("p_Capacity", c.Capacity),
            Db.In("p_ClassTeacherId", c.ClassTeacherId),
            Db.In("p_CreatedDate", c.CreatedDate),
            newId);
        c.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>
    /// Saves a class's name, section, year, capacity and class teacher.
    /// Procedure: USP_Tuition_UpdateClass.
    /// </summary>
    /// <param name="c">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateClass(ClassRoom c, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_UpdateClass", ct,
            Db.In("p_ClassRoomId", c.Id), Db.In("p_Name", c.Name), Db.In("p_Section", c.Section), Db.In("p_AcademicYear", c.AcademicYear),
            Db.In("p_Capacity", c.Capacity), Db.In("p_ClassTeacherId", c.ClassTeacherId), Db.In("p_UpdatedDate", c.UpdatedDate));

    /// <summary>Deactivates a class. Procedure: USP_Tuition_DeactivateClass.</summary>
    /// <param name="classId">The class id.</param>
    /// <param name="updatedAtUtc">The time to record as the last update (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task DeactivateClass(int classId, DateTime updatedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_DeactivateClass", ct, Db.In("p_ClassRoomId", classId), Db.In("p_UpdatedDate", updatedAtUtc));

    /// <summary>
    /// The active subjects taught in a class, ordered by name.
    /// Procedure: USP_Tuition_ListClassSubjects.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<IdNameResponse>> ListClassSubjects(int classId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListClassSubjects",
            r => new IdNameResponse(r.Int("Id"), r.Str("Name")),
            ct,
            Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// True when the subject is taught in the class.
    /// Procedure: USP_Tuition_ClassHasSubject.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> ClassHasSubject(int classId, int subjectId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync(
            "USP_Tuition_ClassHasSubject",
            ct,
            Db.In("p_ClassRoomId", classId),
            Db.In("p_SubjectId", subjectId)));

    /// <summary>Adds a subject to a class. Procedure: USP_Tuition_InsertClassSubject.</summary>
    /// <param name="classId">The class id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertClassSubject(int classId, int subjectId, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_InsertClassSubject", ct, Db.In("p_ClassRoomId", classId), Db.In("p_SubjectId", subjectId));
}
