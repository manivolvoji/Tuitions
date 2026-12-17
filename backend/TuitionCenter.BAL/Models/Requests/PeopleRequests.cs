namespace TuitionCenter.BAL.Models.Requests;

// ---- Students ----
/// <summary>Body of POST /api/students: a new student and their login account.</summary>
public record CreateStudentRequest(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    int ClassRoomId,
    string? ParentName,
    string? ParentPhone,
    string? ParentEmail = null,
    string? Phone = null,
    string? Address = null,
    string? Gender = null,
    DateOnly? DateOfBirth = null);
/// <summary>Body of PUT /api/students/{id}.</summary>
public record UpdateStudentRequest(
    string FirstName,
    string LastName,
    string Email,
    int ClassRoomId,
    string? ParentName,
    string? ParentPhone,
    string? ParentEmail,
    string? Phone,
    string? Address,
    DateOnly? DateOfBirth,
    string? Gender);
/// <summary>The fields a student may change on their own profile.</summary>
public record StudentProfileUpdateRequest(
    string? Phone,
    string? Address,
    string? Gender,
    DateOnly? DateOfBirth,
    string? ParentName,
    string? ParentPhone,
    string? ParentEmail);

// ---- Teachers ----
/// <summary>Body of POST /api/teachers: a new teacher and their login account.</summary>
public record TeacherRequest(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    string? Phone,
    string? Gender,
    DateOnly? DateOfBirth,
    string? Address,
    string? Qualification,
    string? Specialization,
    DateOnly? JoiningDate);
/// <summary>Body of PUT /api/teachers/{id}.</summary>
public record TeacherUpdateRequest(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? Gender,
    DateOnly? DateOfBirth,
    string? Address,
    string? Qualification,
    string? Specialization,
    DateOnly? JoiningDate);
/// <summary>Body of assigning a teacher to a class (and optionally a subject).</summary>
public record TeacherAssignmentRequest(int TeacherUserId, int ClassRoomId, int? SubjectId);

// ---- Enquiries and admissions ----
/// <summary>Body of POST /api/enquiries: a public admission enquiry.</summary>
public record EnquiryRequest(string ParentName, string Phone, string? Email, int? ClassRoomId, string? Message);
/// <summary>Body of approving an enquiry: the student's details and class.</summary>
public record ApproveAdmissionRequest(
    string StudentFirstName,
    string StudentLastName,
    string StudentEmail,
    int ClassRoomId,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Address);
