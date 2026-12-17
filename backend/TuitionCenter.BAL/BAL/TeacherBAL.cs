using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for admin teacher management: teacher accounts and their class / subject assignments.
/// </summary>
public sealed class TeacherBAL(TeacherDAL teacherDal, UserDAL userDal, ClassDAL classDal, SubjectDAL subjectDal)
{
    /// <summary>
    /// Lists every teacher, active or not.
    /// DAL: TeacherDAL.ListTeachers (USP_Tuition_ListTeachers).
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the teachers, ordered by last then first name.</returns>
    public async Task<ServiceResult> List(CancellationToken ct) =>
        ApiReply.Create(200, "Teachers loaded", await teacherDal.ListTeachers(ct));

    /// <summary>
    /// Creates a teacher account.
    /// Validations: first and last name required; e-mail required with '@'; password 10-128 characters;
    /// the e-mail must not already be registered (409).
    /// DAL: UserDAL.EmailExists, TeacherDAL.InsertTeacher (USP_Tuition_InsertUser).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, name, e-mail, role, phone and active flag.</returns>
    public async Task<ServiceResult> Create(TeacherRequest request, CancellationToken ct)
    {
        var first = request.FirstName?.Trim();
        var last = request.LastName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(first)
            || string.IsNullOrWhiteSpace(last)
            || string.IsNullOrWhiteSpace(email)
            || !email.Contains('@')
            ||
            string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 10 || request.Password.Length > 128)
            return ApiReply.Fail(400, "Enter the teacher's name, a valid email, and a password between 10 and 128 characters");
        if (await userDal.EmailExists(email, null, ct)) return ApiReply.Fail(409, "Email is already registered");

        var user = new AppUser
        {
            FirstName = first,
            LastName = last,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = "Teacher",
            Phone = request.Phone?.Trim(),
            Gender = request.Gender?.Trim(),
            DateOfBirth = request.DateOfBirth,
            Address = request.Address?.Trim(),
            Qualification = request.Qualification?.Trim(),
            Specialization = request.Specialization?.Trim(),
            JoiningDate = request.JoiningDate,
        };
        await teacherDal.InsertTeacher(user, ct);
        return ApiReply.Create(201, "Teacher created", new
        {
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Role,
            user.Phone,
            user.IsActive,
        });
    }

    /// <summary>
    /// Edits a teacher's profile.
    /// Validations: the teacher must exist (404); first and last name required; e-mail required with '@';
    /// the e-mail must not belong to another account (409).
    /// DAL: TeacherDAL.GetTeacherById, UserDAL.EmailExists, TeacherDAL.UpdateTeacher (USP_Tuition_UpdateTeacher).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with id, name, e-mail, phone and active flag.</returns>
    public async Task<ServiceResult> Update(int id, TeacherUpdateRequest request, CancellationToken ct)
    {
        var user = await teacherDal.GetTeacherById(id, ct);
        if (user is null) return ApiReply.Fail(404, "Teacher not found");
        var first = request.FirstName?.Trim();
        var last = request.LastName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last) || string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return ApiReply.Fail(400, "Enter a valid name and email");
        if (await userDal.EmailExists(email, id, ct)) return ApiReply.Fail(409, "Email is already registered");

        user.FirstName = first;
        user.LastName = last;
        user.Email = email;
        user.Phone = request.Phone?.Trim();
        user.Gender = request.Gender?.Trim();
        user.DateOfBirth = request.DateOfBirth;
        user.Address = request.Address?.Trim();
        user.Qualification = request.Qualification?.Trim();
        user.Specialization = request.Specialization?.Trim();
        user.JoiningDate = request.JoiningDate;
        user.UpdatedDate = DateTime.UtcNow;
        await teacherDal.UpdateTeacher(user, ct);
        return ApiReply.Create(200, "Teacher updated", new
        {
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Phone,
            user.IsActive,
        });
    }

    /// <summary>
    /// Activates or deactivates a teacher account.
    /// Validation: the teacher must exist (404).
    /// DAL: TeacherDAL.GetTeacherById, TeacherDAL.SetTeacherActive (USP_Tuition_SetTeacherActive).
    /// </summary>
    /// <param name="active">True to activate, false to deactivate.</param>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with id and the new active flag.</returns>
    public async Task<ServiceResult> SetActive(int id, bool active, CancellationToken ct)
    {
        var user = await teacherDal.GetTeacherById(id, ct);
        if (user is null) return ApiReply.Fail(404, "Teacher not found");
        await teacherDal.SetTeacherActive(id, active, DateTime.UtcNow, ct);
        return ApiReply.Create(200, active ? "Teacher activated" : "Teacher deactivated", new { user.Id, IsActive = active });
    }

    /// <summary>
    /// Lists a teacher's class + subject assignments.
    /// Validation: the teacher must exist (404).
    /// DAL: TeacherDAL.TeacherExists, TeacherDAL.ListTeacherAssignments (USP_Tuition_ListTeacherAssignments).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> GetAssignments(int teacherId, CancellationToken ct)
    {
        if (!await teacherDal.TeacherExists(teacherId, activeOnly: false, ct)) return ApiReply.Fail(404, "Teacher not found");
        return ApiReply.Create(200, "Teacher assignments loaded", await teacherDal.ListTeacherAssignments(teacherId, ct));
    }

    /// <summary>
    /// Assigns a teacher to a class + subject.
    /// Validations: the teacher must be active (404); the class must be active; a subject is required and must be active;
    /// the subject must already be taught in that class; the same assignment must not exist (409).
    /// DAL: TeacherDAL.TeacherExists, ClassDAL.IsClassActive, SubjectDAL.IsSubjectActive, ClassDAL.ClassHasSubject,
    /// TeacherDAL.IsAssignedToSubject, TeacherDAL.InsertTeacherAssignment (USP_Tuition_InsertTeacherAssignment).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the assignment's id, teacher, class and subject.</returns>
    public async Task<ServiceResult> AddAssignment(int teacherId, TeacherAssignmentRequest request, CancellationToken ct)
    {
        if (!await teacherDal.TeacherExists(teacherId, activeOnly: true, ct)) return ApiReply.Fail(404, "Active teacher not found");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct)) return ApiReply.Fail(400, "Select an active class");
        if (request.SubjectId is not int subjectId || !await subjectDal.IsSubjectActive(subjectId, ct))
            return ApiReply.Fail(400, "Select an active subject");
        if (!await classDal.ClassHasSubject(request.ClassRoomId, subjectId, ct))
            return ApiReply.Fail(400, "Assign the subject to this class before assigning its teacher");
        if (await teacherDal.IsAssignedToSubject(teacherId, request.ClassRoomId, subjectId, ct))
            return ApiReply.Fail(409, "This teacher assignment already exists");

        var id = await teacherDal.InsertTeacherAssignment(teacherId, request.ClassRoomId, subjectId, ct);
        return ApiReply.Create(201, "Teacher assigned", new
        {
            Id = id,
            TeacherUserId = teacherId,
            request.ClassRoomId,
            SubjectId = (int?)subjectId,
        });
    }

    /// <summary>
    /// Removes one of a teacher's assignments.
    /// Validation: the assignment must exist for this teacher (404).
    /// DAL: TeacherDAL.DeleteTeacherAssignment (USP_Tuition_DeleteTeacherAssignment).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="assignmentId">The teacher assignment id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> RemoveAssignment(int teacherId, int assignmentId, CancellationToken ct) =>
        await teacherDal.DeleteTeacherAssignment(assignmentId, teacherId, ct)
            ? ApiReply.Create(200, "Teacher assignment removed")
            : ApiReply.Fail(404, "Teacher assignment not found");
}
