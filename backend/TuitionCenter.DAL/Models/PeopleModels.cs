namespace TuitionCenter.DAL.Models;

// ---- Teachers / users ----
/// <summary>A teacher in the admin list.</summary>
public sealed record TeacherListResponse(
    int Id,
    string FirstName,
    string LastName,
    string Email,
    string? EmployeeNumber,
    string? Phone,
    string? Gender,
    DateOnly? DateOfBirth,
    string? Address,
    string? Qualification,
    string? Specialization,
    DateOnly? JoiningDate,
    bool IsActive);
/// <summary>An active teacher's id, name and employee number.</summary>
public sealed record TeacherNameResponse(int Id, string FirstName, string LastName, string? EmployeeNumber);
/// <summary>A user's id and role.</summary>
public sealed record UserRoleResponse(int Id, string Role);
/// <summary>The signed-in user's profile card: name, role, email and stored photo file name (if any).</summary>
public sealed record UserProfileResponse(int Id, string Email, string FirstName, string LastName, string Role, string? ProfileImage);

// ---- Students ----
/// <summary>A student in the admin list or the teacher's student search.</summary>
public sealed record StudentListResponse(
    int Id,
    string AdmissionNumber,
    int ClassRoomId,
    string FirstName,
    string LastName,
    string Email,
    string ClassName,
    string Section,
    string? ParentName,
    string? ParentPhone,
    string Status);
/// <summary>An active student of a class.</summary>
public sealed record StudentRosterResponse(
    int Id,
    int UserId,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    string Email,
    int ClassRoomId,
    DateOnly AdmissionDate);
/// <summary>A student's full record (admin view).</summary>
public sealed record StudentDetailsResponse(
    int Id,
    string AdmissionNumber,
    DateOnly AdmissionDate,
    string Status,
    int ClassRoomId,
    string ClassName,
    string Section,
    string AcademicYear,
    string? ParentName,
    string? ParentPhone,
    string? ParentEmail,
    string? ProfileImage,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? Address,
    string? Gender,
    DateOnly? DateOfBirth);
/// <summary>The signed-in student's own profile. <see cref="Name"/> is the class name.</summary>
public sealed record StudentProfileResponse(
    int Id,
    string AdmissionNumber,
    DateOnly AdmissionDate,
    string Status,
    string? ParentName,
    string? ParentPhone,
    string? ParentEmail,
    string? ProfileImage,
    string Name,
    string Section,
    string AcademicYear,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? Address,
    string? Gender,
    DateOnly? DateOfBirth);

// ---- Enquiries and admissions ----
/// <summary>An admission enquiry.</summary>
public sealed record EnquiryResponse(
    int Id,
    string ParentName,
    string Phone,
    string? Email,
    int? ClassRoomId,
    string? Message,
    DateTime CreatedDate,
    string Status);
/// <summary>An approved admission with the student's name and class.</summary>
public sealed record AdmissionResponse(
    int Id,
    string AdmissionNumber,
    string Status,
    DateTime ApprovedAtUtc,
    int StudentId,
    string FirstName,
    string LastName,
    string Email,
    int ClassRoomId);
