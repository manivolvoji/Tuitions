using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for admin student management: admit, list, view, edit and deactivate students.
/// Students are never deleted; deactivation keeps their history and blocks their sign-in.
/// </summary>
public sealed class StudentBAL(StudentDAL studentDal, UserDAL userDal, ClassDAL classDal)
{
    /// <summary>
    /// Lists active students one page at a time.
    /// DAL: StudentDAL.SearchActiveStudents (USP_Tuition_SearchActiveStudents).
    /// </summary>
    /// <param name="page">1-based page number; defaults to 1.</param>
    /// <param name="pageSize">Rows per page; defaults and limits come from <see cref="Paging"/>.</param>
    /// <param name="search">Optional text to find in first name, last name or admission number.</param>
    /// <param name="classId">Optional class filter.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with items, total, page and pageSize.</returns>
    public async Task<ServiceResult> List(int? page, int? pageSize, string? search, int? classId, CancellationToken ct)
    {
        var paging = Paging.From(page, pageSize);
        var result = await studentDal.SearchActiveStudents(search, classId, teacherId: null, paging.Skip, paging.PageSize, ct);
        return ApiReply.Create(200, "Students loaded", new
        {
            items = result.Items,
            total = result.Total,
            page = paging.Page,
            pageSize = paging.PageSize,
        });
    }

    /// <summary>
    /// Admits a student: creates the login account and the student record in one transaction.
    /// Validations: first and last name required; e-mail required and must contain '@'; password 10-128 characters;
    /// the e-mail must not already be registered (409); the class must be active.
    /// DAL: UserDAL.EmailExists, ClassDAL.IsClassActive, StudentDAL.InsertStudentWithAccount
    /// (USP_Tuition_InsertUser + USP_Tuition_InsertStudent).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the new student's id, admission number, name, e-mail, role and class.</returns>
    public async Task<ServiceResult> Create(CreateStudentRequest request, CancellationToken ct)
    {
        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();
        var password = request.Password;

        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            string.IsNullOrWhiteSpace(email) || !email.Contains('@') ||
            string.IsNullOrEmpty(password) || password.Length < 10 || password.Length > 128)
            return ApiReply.Fail(400, "Enter the student's name, a valid email, and a password between 10 and 128 characters");
        if (await userDal.EmailExists(email, null, ct)) return ApiReply.Fail(409, "Email is already registered");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct)) return ApiReply.Fail(400, "Select an active class");

        var user = new AppUser
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            FirstName = firstName,
            LastName = lastName,
            Role = "Student",
            Phone = request.Phone?.Trim(),
            Address = request.Address?.Trim(),
            Gender = request.Gender?.Trim(),
            DateOfBirth = request.DateOfBirth
        };
        var student = new Student
        {
            ClassRoomId = request.ClassRoomId,
            AdmissionNumber = $"ADM-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid():N}",
            ParentName = request.ParentName?.Trim(),
            ParentPhone = request.ParentPhone?.Trim(),
            ParentEmail = request.ParentEmail?.Trim()
        };
        await studentDal.InsertStudentWithAccount(user, student, ct);

        return ApiReply.Create(201, "Student admitted. The student can sign in with the email and password you entered.",
            new { student.Id, student.AdmissionNumber, user.FirstName, user.LastName, user.Email, user.Role, student.ClassRoomId });
    }

    /// <summary>
    /// Returns one student's full details (any status).
    /// DAL: StudentDAL.GetStudentById (USP_Tuition_GetStudentById).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the details, or 404 when the student does not exist.</returns>
    public async Task<ServiceResult> Get(int id, CancellationToken ct)
    {
        var student = await studentDal.GetStudentById(id, ct);
        return student is null ? ApiReply.Fail(404, "Student not found") : ApiReply.Create(200, "Student loaded", student);
    }

    /// <summary>
    /// Edits an active student's account and student details.
    /// Validations: the student must be active (404); first and last name required; e-mail required with '@';
    /// the e-mail must not belong to another account (409); the class must be active.
    /// DAL: StudentDAL.GetActiveStudentById, UserDAL.EmailExists, ClassDAL.IsClassActive, StudentDAL.UpdateStudent
    /// (USP_Tuition_UpdateStudent).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with id, admission number, name, e-mail, class and status.</returns>
    public async Task<ServiceResult> Update(int id, UpdateStudentRequest request, CancellationToken ct)
    {
        var student = await studentDal.GetActiveStudentById(id, ct);
        if (student is null) return ApiReply.Fail(404, "Active student not found");

        var first = request.FirstName?.Trim();
        var last = request.LastName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last) || string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return ApiReply.Fail(400, "Enter a valid student name and email");
        if (await userDal.EmailExists(email, student.UserId, ct)) return ApiReply.Fail(409, "Email is already registered");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct)) return ApiReply.Fail(400, "Select an active class");

        var user = new AppUser
        {
            Id = student.UserId,
            FirstName = first,
            LastName = last,
            Email = email,
            Phone = request.Phone?.Trim(),
            Address = request.Address?.Trim(),
            Gender = request.Gender?.Trim(),
            DateOfBirth = request.DateOfBirth
        };
        student.ClassRoomId = request.ClassRoomId;
        student.ParentName = request.ParentName?.Trim();
        student.ParentPhone = request.ParentPhone?.Trim();
        student.ParentEmail = request.ParentEmail?.Trim();
        await studentDal.UpdateStudent(id, user, student, DateTime.UtcNow, ct);

        return ApiReply.Create(200, "Student updated", new
        {
            student.Id,
            student.AdmissionNumber,
            user.FirstName,
            user.LastName,
            user.Email,
            student.ClassRoomId,
            student.Status,
        });
    }

    /// <summary>
    /// Deactivates a student: the record becomes Inactive and the account can no longer sign in.
    /// Validation: the student must be active (404).
    /// DAL: StudentDAL.GetActiveStudentById, StudentDAL.DeactivateStudent (USP_Tuition_DeactivateStudent).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with id and the new status.</returns>
    public async Task<ServiceResult> Deactivate(int id, CancellationToken ct)
    {
        var student = await studentDal.GetActiveStudentById(id, ct);
        if (student is null) return ApiReply.Fail(404, "Active student not found");
        await studentDal.DeactivateStudent(id, DateTime.UtcNow, ct);
        return ApiReply.Create(200, "Student deactivated", new { student.Id, Status = "Inactive" });
    }
}
