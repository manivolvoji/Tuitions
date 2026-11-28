using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class StudentService(
    IRepository<AppUser> users,
    IRepository<Student> students,
    IRepository<ClassRoom> classes)
{
    public async Task<ServiceResult> Create(CreateStudentRequest request, CancellationToken cancellationToken)
    {
        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();
        var password = request.Password;

        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            string.IsNullOrWhiteSpace(email) || !email.Contains('@') ||
            string.IsNullOrEmpty(password) || password.Length < 10 || password.Length > 128)
            return ApiReply.Create(400, "Enter the student's name, a valid email, and a password between 10 and 128 characters", success: false);

        if (await users.Query.AnyAsync(x => x.Email.ToLower() == email, cancellationToken))
            return ApiReply.Create(409, "Email is already registered", success: false);

        var classExists = await classes.Query.AnyAsync(x => x.Id == request.ClassRoomId && x.IsActive, cancellationToken);
        if (!classExists)
            return ApiReply.Create(400, "Select an active class", success: false);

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
            User = user,
            ClassRoomId = request.ClassRoomId,
            AdmissionNumber = $"ADM-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid():N}",
            ParentName = request.ParentName?.Trim(),
            ParentPhone = request.ParentPhone?.Trim(),
            ParentEmail = request.ParentEmail?.Trim()
        };

        students.Add(student);
        await students.SaveChangesAsync(cancellationToken);

        return ApiReply.Create(201, "Student admitted. The student can sign in with the email and password you entered.", new
        {
            student.Id,
            student.AdmissionNumber,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Role,
            student.ClassRoomId
        });
    }

    public async Task<ServiceResult> Get(int id, CancellationToken ct)
    {
        var student = await students.Query.AsNoTracking().Include(s => s.User).Include(s => s.ClassRoom).SingleOrDefaultAsync(s => s.Id == id, ct);
        if (student is null) return ApiReply.Create(404, "Student not found", success: false);
        return ApiReply.Create(200, "Student loaded", new { student.Id, student.AdmissionNumber, student.AdmissionDate, student.Status, student.ClassRoomId, ClassName = student.ClassRoom.Name, student.ClassRoom.Section, student.ClassRoom.AcademicYear, student.ParentName, student.ParentPhone, student.ParentEmail, student.ProfileImage, student.User.FirstName, student.User.LastName, student.User.Email, student.User.Phone, student.User.Address, student.User.Gender, student.User.DateOfBirth });
    }

    public async Task<ServiceResult> Update(int id, UpdateStudentRequest request, CancellationToken ct)
    {
        var student = await students.Query.Include(s => s.User).SingleOrDefaultAsync(s => s.Id == id && s.Status == "Active", ct);
        if (student is null) return ApiReply.Create(404, "Active student not found", success: false);
        var first = request.FirstName?.Trim(); var last = request.LastName?.Trim(); var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last) || string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return ApiReply.Create(400, "Enter a valid student name and email", success: false);
        if (await users.Query.AnyAsync(u => u.Id != student.UserId && u.Email.ToLower() == email, ct)) return ApiReply.Create(409, "Email is already registered", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        student.User.FirstName = first; student.User.LastName = last; student.User.Email = email; student.User.Phone = request.Phone?.Trim(); student.User.Address = request.Address?.Trim(); student.User.Gender = request.Gender?.Trim(); student.User.DateOfBirth = request.DateOfBirth; student.User.UpdatedDate = DateTime.UtcNow;
        student.ClassRoomId = request.ClassRoomId; student.ParentName = request.ParentName?.Trim(); student.ParentPhone = request.ParentPhone?.Trim(); student.ParentEmail = request.ParentEmail?.Trim(); student.UpdatedDate = DateTime.UtcNow;
        await students.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Student updated", new { student.Id, student.AdmissionNumber, student.User.FirstName, student.User.LastName, student.User.Email, student.ClassRoomId, student.Status });
    }

    public async Task<ServiceResult> Deactivate(int id, CancellationToken ct)
    {
        var student = await students.Query.Include(s => s.User).SingleOrDefaultAsync(s => s.Id == id && s.Status == "Active", ct);
        if (student is null) return ApiReply.Create(404, "Active student not found", success: false);
        student.Status = "Inactive"; student.User.IsActive = false; student.UpdatedDate = DateTime.UtcNow; student.User.UpdatedDate = DateTime.UtcNow;
        await students.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Student deactivated", new { student.Id, student.Status });
    }
}
