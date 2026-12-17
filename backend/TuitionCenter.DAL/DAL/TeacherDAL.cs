using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for teacher accounts and their class / subject assignments.
/// Procedures: StoredProcedures/02_People.sql.
/// </summary>
public sealed class TeacherDAL(DbHelper db, UserDAL userDal)
{
    /// <summary>
    /// Every teacher (active or not) with profile fields, ordered by last then first name.
    /// Procedure: USP_Tuition_ListTeachers.
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherListResponse>> ListTeachers(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListTeachers",
            r => new TeacherListResponse(
                r.Int("Id"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.NullableStr("EmployeeNumber"),
                r.NullableStr("Phone"),
                r.NullableStr("Gender"),
                r.NullableDate("DateOfBirth"),
                r.NullableStr("Address"),
                r.NullableStr("Qualification"),
                r.NullableStr("Specialization"),
                r.NullableDate("JoiningDate"),
                r.Bool("IsActive")),
            ct);

    /// <summary>
    /// Active teachers' names and employee numbers, ordered by first then last name.
    /// Procedure: USP_Tuition_ListActiveTeacherNames.
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherNameResponse>> ListActiveTeacherNames(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListActiveTeacherNames",
            r => new TeacherNameResponse(r.Int("Id"), r.Str("FirstName"), r.Str("LastName"), r.NullableStr("EmployeeNumber")),
            ct);

    /// <summary>
    /// One teacher account, active or not.
    /// Procedure: USP_Tuition_GetTeacherById.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The teacher, or null when the id is not a teacher.</returns>
    public Task<AppUser?> GetTeacherById(int teacherId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetTeacherById", AuthDAL.MapUser, ct, Db.In("p_TeacherUserId", teacherId));

    /// <summary>
    /// Checks that a teacher exists (and optionally is active).
    /// Procedure: USP_Tuition_GetTeacherById.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="activeOnly">True to consider active records only.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> TeacherExists(int teacherId, bool activeOnly, CancellationToken ct) =>
        await GetTeacherById(teacherId, ct) is { } teacher && (!activeOnly || teacher.IsActive);

    /// <summary>Number of active teachers. Procedure: USP_Tuition_CountActiveTeachers.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of matching rows.</returns>
    public async Task<int> CountActiveTeachers(CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync("USP_Tuition_CountActiveTeachers", ct));

    /// <summary>
    /// Creates a teacher's login account; its Id is filled in.
    /// Procedure: USP_Tuition_InsertUser.
    /// </summary>
    /// <param name="teacher">The teacher's user row.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertTeacher(AppUser teacher, CancellationToken ct) => userDal.InsertUser(teacher, ct);

    /// <summary>
    /// Saves a teacher's profile fields (name, e-mail, contact, qualification, joining date).
    /// Procedure: USP_Tuition_UpdateTeacher.
    /// </summary>
    /// <param name="t">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateTeacher(AppUser t, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_UpdateTeacher", ct,
            Db.In("p_TeacherUserId", t.Id), Db.In("p_FirstName", t.FirstName), Db.In("p_LastName", t.LastName), Db.In("p_Email", t.Email),
            Db.In("p_Phone", t.Phone), Db.In("p_Gender", t.Gender), Db.In("p_DateOfBirth", t.DateOfBirth), Db.In("p_Address", t.Address),
            Db.In("p_Qualification", t.Qualification), Db.In("p_Specialization", t.Specialization), Db.In("p_JoiningDate", t.JoiningDate),
            Db.In("p_UpdatedDate", t.UpdatedDate));

    /// <summary>
    /// Activates or deactivates a teacher account.
    /// Procedure: USP_Tuition_SetTeacherActive.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="isActive">The new active flag.</param>
    /// <param name="updatedAtUtc">The time to record as the last update (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task SetTeacherActive(int teacherId, bool isActive, DateTime updatedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_SetTeacherActive",
            ct,
            Db.In("p_TeacherUserId", teacherId),
            Db.In("p_IsActive", isActive),
            Db.In("p_UpdatedDate", updatedAtUtc));

    /// <summary>
    /// A teacher's class + subject assignments (class-level assignments without a subject are not listed).
    /// Procedure: USP_Tuition_ListTeacherAssignments.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherAssignmentResponse>> ListTeacherAssignments(int teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListTeacherAssignments",
            r => new TeacherAssignmentResponse(
                r.Int("Id"),
                r.Int("TeacherUserId"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.NullableInt("SubjectId"),
                r.Str("SubjectName")),
            ct,
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>
    /// A teacher's assignments to active classes and subjects, for the teacher portal.
    /// Procedure: USP_Tuition_ListTeacherClasses.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherClassResponse>> ListTeacherClasses(int teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListTeacherClasses",
            r => new TeacherClassResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Str("AcademicYear"),
                r.Int("SubjectId"),
                r.Str("Subject")),
            ct,
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>
    /// True when the teacher is assigned to the class (any subject).
    /// Procedure: USP_Tuition_IsTeacherAssigned.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public Task<bool> IsAssignedToClass(int teacherId, int classId, CancellationToken ct) => IsAssigned(teacherId, classId, null, ct);

    /// <summary>
    /// True when the teacher is assigned to this class and subject.
    /// Procedure: USP_Tuition_IsTeacherAssigned.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public Task<bool> IsAssignedToSubject(int teacherId, int classId, int subjectId, CancellationToken ct)
        => IsAssigned(teacherId, classId, subjectId, ct);

    private async Task<bool> IsAssigned(int teacherId, int classId, int? subjectId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync("USP_Tuition_IsTeacherAssigned", ct,
            Db.In("p_TeacherUserId", teacherId), Db.In("p_ClassRoomId", classId), Db.In("p_SubjectId", subjectId)));

    /// <summary>Number of different classes a teacher is assigned to. Procedure: USP_Tuition_CountTeacherClasses.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of matching rows.</returns>
    public async Task<int> CountTeacherClasses(int teacherId, CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync("USP_Tuition_CountTeacherClasses", ct, Db.In("p_TeacherUserId", teacherId)));

    /// <summary>Ids of the teachers assigned to a class. Procedure: USP_Tuition_ListTeacherIdsForClass.</summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<int>> ListTeacherIdsForClass(int classId, CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListTeacherIdsForClass", r => r.Int("TeacherUserId"), ct, Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// Assigns a teacher to a class + subject.
    /// Procedure: USP_Tuition_InsertTeacherAssignment.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The new assignment id.</returns>
    public async Task<int> InsertTeacherAssignment(int teacherId, int classId, int subjectId, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertTeacherAssignment",
            ct,
            Db.In("p_TeacherUserId", teacherId),
            Db.In("p_ClassRoomId", classId),
            Db.In("p_SubjectId", subjectId),
            newId);
        return Convert.ToInt32(newId.Value);
    }

    /// <summary>
    /// Removes one of a teacher's assignments.
    /// Procedure: USP_Tuition_DeleteTeacherAssignment.
    /// </summary>
    /// <param name="assignmentId">The teacher assignment id.</param>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>False when the assignment does not exist for that teacher.</returns>
    public async Task<bool> DeleteTeacherAssignment(int assignmentId, int teacherId, CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync(
            "USP_Tuition_DeleteTeacherAssignment",
            ct,
            Db.In("p_AssignmentId", assignmentId),
            Db.In("p_TeacherUserId", teacherId))) > 0;
}
