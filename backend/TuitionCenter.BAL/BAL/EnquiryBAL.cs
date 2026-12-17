using System.Security.Cryptography;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for admission enquiries from the public website and their approval into admissions.
/// </summary>
public sealed class EnquiryBAL(EnquiryDAL enquiryDal, ClassDAL classDal, UserDAL userDal)
{
    /// <summary>
    /// Saves a website enquiry. Public: called without signing in.
    /// Validations: parent name 1-120 characters; phone 1-40 characters; an optional e-mail must contain '@' and be
    /// up to 255 characters; an optional class must be active.
    /// DAL: ClassDAL.IsClassActive, EnquiryDAL.InsertEnquiry (USP_Tuition_InsertEnquiry).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, status (New) and created time.</returns>
    public async Task<ServiceResult> Create(EnquiryRequest request, CancellationToken ct)
    {
        var parent = request.ParentName?.Trim();
        var phone = request.Phone?.Trim();
        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(parent)
            || parent.Length > 120
            || string.IsNullOrWhiteSpace(phone)
            || phone.Length > 40
            || (email is not null && (email.Length > 255 || !email.Contains('@'))))
            return ApiReply.Fail(400, "Enter a parent name, phone number, and a valid email");
        if (request.ClassRoomId.HasValue && !await classDal.IsClassActive(request.ClassRoomId.Value, ct))
            return ApiReply.Fail(400, "Select an active class");

        var item = new Enquiry
        {
            ParentName = parent,
            Phone = phone,
            Email = email,
            ClassRoomId = request.ClassRoomId,
            Message = request.Message?.Trim(),
        };
        await enquiryDal.InsertEnquiry(item, ct);
        return ApiReply.Create(201, "Thank you. Your admission enquiry has been received.", new { item.Id, item.Status, item.CreatedDate });
    }

    /// <summary>Lists every enquiry, newest first. DAL: EnquiryDAL.ListEnquiries (USP_Tuition_ListEnquiries).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(CancellationToken ct) =>
        ApiReply.Create(200, "Admission enquiries loaded", await enquiryDal.ListEnquiries(ct));

    /// <summary>
    /// Moves an enquiry to Contacted, Rejected or Closed (approval has its own action).
    /// Validations: status must be one of those three; the enquiry must exist (404) and not be Approved (409).
    /// DAL: EnquiryDAL.GetEnquiryById, EnquiryDAL.UpdateEnquiryStatus (USP_Tuition_UpdateEnquiryStatus).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="status">The status to set.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> SetStatus(int id, string status, CancellationToken ct)
    {
        if (status is not ("Contacted" or "Rejected" or "Closed"))
            return ApiReply.Fail(400, "Use the admission approval action to approve an enquiry");
        var item = await enquiryDal.GetEnquiryById(id, ct);
        if (item is null) return ApiReply.Fail(404, "Enquiry not found");
        if (item.Status == "Approved") return ApiReply.Fail(409, "An approved admission cannot be changed from the enquiry screen");
        await enquiryDal.UpdateEnquiryStatus(id, status, ct);
        return ApiReply.Create(200, "Enquiry status updated", new { item.Id, Status = status });
    }

    /// <summary>
    /// Approves an enquiry: creates the student's account (with a random temporary password shown once to the
    /// admin), the student record and the admission record, all in one transaction.
    /// Validations: the enquiry must exist (404) and not already be approved (409); first and last name 1-100
    /// characters; e-mail with '@' up to 255 characters; the class must be active; the e-mail must be unused (409).
    /// DAL: EnquiryDAL.GetEnquiryById, EnquiryDAL.EnquiryHasAdmission, ClassDAL.IsClassActive, UserDAL.EmailExists,
    /// EnquiryDAL.ApproveEnquiry (USP_Tuition_InsertUser, USP_Tuition_InsertStudent, USP_Tuition_InsertAdmission,
    /// USP_Tuition_UpdateEnquiryStatus).
    /// </summary>
    /// <param name="adminUserId">The admin approving the admission.</param>
    /// <param name="enquiryId">The enquiry id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the admission id and number, the student id and e-mail, and the temporary password.</returns>
    public async Task<ServiceResult> Approve(int adminUserId, int enquiryId, ApproveAdmissionRequest request, CancellationToken ct)
    {
        var enquiry = await enquiryDal.GetEnquiryById(enquiryId, ct);
        if (enquiry is null) return ApiReply.Fail(404, "Enquiry not found");
        if (enquiry.Status == "Approved" || await enquiryDal.EnquiryHasAdmission(enquiryId, ct))
            return ApiReply.Fail(409, "This enquiry has already been approved");

        var firstName = request.StudentFirstName?.Trim();
        var lastName = request.StudentLastName?.Trim();
        var email = request.StudentEmail?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(firstName)
            || firstName.Length > 100
            || string.IsNullOrWhiteSpace(lastName)
            || lastName.Length > 100
            ||
            string.IsNullOrWhiteSpace(email) || email.Length > 255 || !email.Contains('@'))
            return ApiReply.Fail(400, "Enter the student's first name, last name, and a valid email");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct)) return ApiReply.Fail(400, "Select an active class");
        if (await userDal.EmailExists(email, null, ct)) return ApiReply.Fail(409, "An account already uses this email address");

        var random = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', 'A').Replace('/', 'z').TrimEnd('=');
        var temporaryPassword = $"A9!a{random}"; // prefix guarantees upper, digit, symbol and lower case
        var admissionNumber = $"ADM-{DateTime.UtcNow:yy}-{Guid.NewGuid():N}"[..15].ToUpperInvariant();

        var user = new AppUser
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(temporaryPassword),
            FirstName = firstName,
            LastName = lastName,
            Role = "Student",
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender?.Trim(),
            Address = request.Address?.Trim(),
        };
        var student = new Student
        {
            AdmissionNumber = admissionNumber,
            ClassRoomId = request.ClassRoomId,
            ParentName = enquiry.ParentName,
            ParentPhone = enquiry.Phone,
            ParentEmail = enquiry.Email,
        };
        var admission = new Admission
        {
            EnquiryId = enquiry.Id,
            ApprovedByUserId = adminUserId,
            AdmissionNumber = admissionNumber,
            ApprovedAtUtc = DateTime.UtcNow,
        };
        await enquiryDal.ApproveEnquiry(user, student, admission, ct);

        return ApiReply.Create(201, "Admission approved and student account created", new
        {
            admission.Id,
            admission.AdmissionNumber,
            studentId = student.Id,
            studentEmail = user.Email,
            temporaryPassword,
        });
    }

    /// <summary>Lists admissions, newest first. DAL: EnquiryDAL.ListAdmissions (USP_Tuition_ListAdmissions).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Admissions(CancellationToken ct) =>
        ApiReply.Create(200, "Admissions loaded", await enquiryDal.ListAdmissions(ct));
}
