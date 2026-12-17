using System.Data.Common;
using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for student records (tuition_students joined to their login account and class).
/// Procedures: StoredProcedures/02_People.sql.
/// </summary>
public sealed class StudentDAL(DbHelper db)
{
    /// <summary>
    /// Returns one page of active students, optionally filtered.
    /// Procedure: USP_Tuition_SearchActiveStudents (returns the total, then the page).
    /// </summary>
    /// <param name="search">Text to find in first name, last name or admission number; null or blank for no search.</param>
    /// <param name="classId">Only this class, or null.</param>
    /// <param name="teacherId">Only classes this teacher is assigned to, or null.</param>
    /// <param name="skip">Rows to skip (paging).</param>
    /// <param name="take">Rows to return (paging).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of matching students and the requested page, ordered by first then last name.</returns>
    public async Task<PagedResponse<StudentListResponse>> SearchActiveStudents(
        string? search,
        int? classId,
        int? teacherId,
        int skip,
        int take,
        CancellationToken ct)
    {
        var (total, items) = await db.QueryPageAsync(
            "USP_Tuition_SearchActiveStudents",
            r => new StudentListResponse(
                r.Int("Id"),
                r.Str("AdmissionNumber"),
                r.Int("ClassRoomId"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.NullableStr("ParentName"),
                r.NullableStr("ParentPhone"),
                r.Str("Status")),
            ct,
            Db.In("p_Search", string.IsNullOrWhiteSpace(search) ? null : search),
            Db.In("p_ClassRoomId", classId),
            Db.In("p_TeacherUserId", teacherId),
            Db.In("p_Skip", skip),
            Db.In("p_Take", take));
        return new PagedResponse<StudentListResponse>(total, items);
    }

    /// <summary>
    /// Full details of one student (any status) for the admin screen.
    /// Procedure: USP_Tuition_GetStudentById.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The student's details, or null when the id does not exist.</returns>
    public Task<StudentDetailsResponse?> GetStudentById(int studentId, CancellationToken ct) =>
        db.QuerySingleAsync(
            "USP_Tuition_GetStudentById",
            r => new StudentDetailsResponse(
                r.Int("Id"),
                r.Str("AdmissionNumber"),
                r.Date("AdmissionDate"),
                r.Str("Status"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Str("AcademicYear"),
                r.NullableStr("ParentName"),
                r.NullableStr("ParentPhone"),
                r.NullableStr("ParentEmail"),
                r.NullableStr("ProfileImage"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.NullableStr("Phone"),
                r.NullableStr("Address"),
                r.NullableStr("Gender"),
                r.NullableDate("DateOfBirth")),
            ct,
            Db.In("p_StudentId", studentId));

    /// <summary>
    /// The core columns of one active student (id, user, class, admission date, status).
    /// Procedure: USP_Tuition_GetActiveStudentById.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The student, or null when the id does not exist or the student is inactive.</returns>
    public Task<Student?> GetActiveStudentById(int studentId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveStudentById", MapStudent, ct, Db.In("p_StudentId", studentId));

    /// <summary>
    /// The student record that belongs to a login account.
    /// Procedure: USP_Tuition_GetStudentByUserId.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="activeOnly">True to ignore an inactive student record.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The student, or null.</returns>
    public Task<Student?> GetStudentByUserId(int userId, bool activeOnly, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetStudentByUserId", MapStudent, ct, Db.In("p_UserId", userId), Db.In("p_ActiveOnly", activeOnly));

    /// <summary>
    /// The signed-in student's own profile with class and contact details.
    /// Procedure: USP_Tuition_GetStudentProfileByUserId.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The profile, or null when the account has no student record.</returns>
    public Task<StudentProfileResponse?> GetStudentProfileByUserId(int userId, CancellationToken ct) =>
        db.QuerySingleAsync(
            "USP_Tuition_GetStudentProfileByUserId",
            r => new StudentProfileResponse(
                r.Int("Id"),
                r.Str("AdmissionNumber"),
                r.Date("AdmissionDate"),
                r.Str("Status"),
                r.NullableStr("ParentName"),
                r.NullableStr("ParentPhone"),
                r.NullableStr("ParentEmail"),
                r.NullableStr("ProfileImage"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Str("AcademicYear"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.NullableStr("Phone"),
                r.NullableStr("Address"),
                r.NullableStr("Gender"),
                r.NullableDate("DateOfBirth")),
            ct,
            Db.In("p_UserId", userId));

    /// <summary>
    /// The active students of one class (registers, rosters and notification recipients).
    /// Procedure: USP_Tuition_ListActiveStudentsInClass.
    /// </summary>
    /// <param name="classId">The class.</param>
    /// <param name="orderByLastName">True to sort by last name, false to sort by first name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentRosterResponse>> ListActiveStudentsInClass(int classId, bool orderByLastName, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListActiveStudentsInClass",
            r => new StudentRosterResponse(
                r.Int("Id"),
                r.Int("UserId"),
                r.Str("AdmissionNumber"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.Int("ClassRoomId"),
                r.Date("AdmissionDate")),
            ct,
            Db.In("p_ClassRoomId", classId),
            Db.In("p_OrderByLastName", orderByLastName));

    /// <summary>
    /// The login account ids of a class's active students (to send them notifications).
    /// Procedure: USP_Tuition_ListActiveStudentsInClass.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public async Task<List<int>> ListActiveStudentUserIdsInClass(int classId, CancellationToken ct) =>
        (await ListActiveStudentsInClass(classId, orderByLastName: false, ct)).Select(s => s.UserId).ToList();

    /// <summary>
    /// Counts active students: all of them, those in one class, or those in a teacher's classes.
    /// Procedure: USP_Tuition_CountActiveStudents.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of matching rows.</returns>
    public async Task<int> CountActiveStudents(int? classId, int? teacherId, CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync(
            "USP_Tuition_CountActiveStudents",
            ct,
            Db.In("p_ClassRoomId", classId),
            Db.In("p_TeacherUserId", teacherId)));

    /// <summary>
    /// Creates a student's login account and student record in one transaction.
    /// Procedures: USP_Tuition_InsertUser, USP_Tuition_InsertStudent.
    /// </summary>
    /// <param name="user">The login account; its Id is filled in.</param>
    /// <param name="student">The student record; its Id and UserId are filled in.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertStudentWithAccount(AppUser user, Student student, CancellationToken ct) =>
        db.InTransactionAsync(async tx =>
        {
            await UserDAL.InsertUser(tx, user, ct);
            student.UserId = user.Id;
            await InsertStudent(tx, student, ct);
            return true;
        }, ct);

    /// <summary>Inserts a student record through an open transaction and fills in its Id. Procedure: USP_Tuition_InsertStudent.</summary>
    /// <param name="tx">The open transaction to run in.</param>
    /// <param name="s">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    internal static async Task InsertStudent(DbTransactionContext tx, Student s, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await tx.ExecuteAsync(
            "USP_Tuition_InsertStudent",
            ct,
            Db.In("p_AdmissionNumber", s.AdmissionNumber),
            Db.In("p_UserId", s.UserId),
            Db.In("p_ClassRoomId", s.ClassRoomId),
            Db.In("p_AdmissionDate", s.AdmissionDate),
            Db.In("p_ParentName", s.ParentName),
            Db.In("p_ParentPhone", s.ParentPhone),
            Db.In("p_ParentEmail", s.ParentEmail),
            Db.In("p_CreatedDate", s.CreatedDate),
            newId);
        s.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>
    /// Saves an admin's edit of a student: account fields and student fields together.
    /// Procedure: USP_Tuition_UpdateStudent.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="user">The user account row.</param>
    /// <param name="student">The student row.</param>
    /// <param name="updatedAtUtc">The time to record as the last update (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateStudent(int studentId, AppUser user, Student student, DateTime updatedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_UpdateStudent",
            ct,
            Db.In("p_StudentId", studentId),
            Db.In("p_FirstName", user.FirstName),
            Db.In("p_LastName", user.LastName),
            Db.In("p_Email", user.Email),
            Db.In("p_Phone", user.Phone),
            Db.In("p_Address", user.Address),
            Db.In("p_Gender", user.Gender),
            Db.In("p_DateOfBirth", user.DateOfBirth),
            Db.In("p_ClassRoomId", student.ClassRoomId),
            Db.In("p_ParentName", student.ParentName),
            Db.In("p_ParentPhone", student.ParentPhone),
            Db.In("p_ParentEmail", student.ParentEmail),
            Db.In("p_UpdatedDate", updatedAtUtc));

    /// <summary>
    /// Saves a student's edit of their own contact and parent details.
    /// Procedure: USP_Tuition_UpdateStudentOwnProfile.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="phone">The new phone number.</param>
    /// <param name="address">The new address.</param>
    /// <param name="gender">The new gender.</param>
    /// <param name="dateOfBirth">The new date of birth.</param>
    /// <param name="parentName">The new parent name.</param>
    /// <param name="parentPhone">The new parent phone number.</param>
    /// <param name="parentEmail">The new parent e-mail.</param>
    /// <param name="updatedAtUtc">The time to record as the last update (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateStudentOwnProfile(int userId, string? phone, string? address, string? gender, DateOnly? dateOfBirth,
        string? parentName, string? parentPhone, string? parentEmail, DateTime updatedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_UpdateStudentOwnProfile",
            ct,
            Db.In("p_UserId", userId),
            Db.In("p_Phone", phone),
            Db.In("p_Address", address),
            Db.In("p_Gender", gender),
            Db.In("p_DateOfBirth", dateOfBirth),
            Db.In("p_ParentName", parentName),
            Db.In("p_ParentPhone", parentPhone),
            Db.In("p_ParentEmail", parentEmail),
            Db.In("p_UpdatedDate", updatedAtUtc));

    /// <summary>
    /// Marks a student Inactive and disables their login account.
    /// Procedure: USP_Tuition_DeactivateStudent.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="updatedAtUtc">The time to record as the last update (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task DeactivateStudent(int studentId, DateTime updatedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_DeactivateStudent", ct, Db.In("p_StudentId", studentId), Db.In("p_UpdatedDate", updatedAtUtc));

    private static Student MapStudent(DbDataReader r) => new()
    {
        Id = r.Int("Id"),
        AdmissionNumber = r.Str("AdmissionNumber"),
        UserId = r.Int("UserId"),
        ClassRoomId = r.Int("ClassRoomId"),
        AdmissionDate = r.Date("AdmissionDate"),
        Status = r.Str("Status")
    };
}
