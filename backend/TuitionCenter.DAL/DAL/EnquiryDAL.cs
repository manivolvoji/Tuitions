using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for website admission enquiries and approved admissions.
/// Procedures: StoredProcedures/06_Communication.sql (and 02_People.sql for the new student).
/// </summary>
public sealed class EnquiryDAL(DbHelper db)
{
    /// <summary>Saves a website enquiry and fills in its Id. Procedure: USP_Tuition_InsertEnquiry.</summary>
    /// <param name="e">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertEnquiry(Enquiry e, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertEnquiry",
            ct,
            Db.In("p_ParentName", e.ParentName),
            Db.In("p_Phone", e.Phone),
            Db.In("p_Email", e.Email),
            Db.In("p_ClassRoomId", e.ClassRoomId),
            Db.In("p_Message", e.Message),
            Db.In("p_Status", e.Status),
            Db.In("p_CreatedDate", e.CreatedDate),
            newId);
        e.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>Every enquiry, newest first. Procedure: USP_Tuition_ListEnquiries.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<EnquiryResponse>> ListEnquiries(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListEnquiries",
            r => new EnquiryResponse(
                r.Int("Id"),
                r.Str("ParentName"),
                r.Str("Phone"),
                r.NullableStr("Email"),
                r.NullableInt("ClassRoomId"),
                r.NullableStr("Message"),
                r.DateTime("CreatedDate"),
                r.Str("Status")),
            ct);

    /// <summary>
    /// One enquiry.
    /// Procedure: USP_Tuition_GetEnquiryById.
    /// </summary>
    /// <param name="enquiryId">The enquiry id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The enquiry, or null.</returns>
    public Task<Enquiry?> GetEnquiryById(int enquiryId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetEnquiryById", r => new Enquiry
        {
            Id = r.Int("Id"),
            ParentName = r.Str("ParentName"),
            Phone = r.Str("Phone"),
            Email = r.NullableStr("Email"),
            ClassRoomId = r.NullableInt("ClassRoomId"),
            Message = r.NullableStr("Message"),
            CreatedDate = r.DateTime("CreatedDate"),
            Status = r.Str("Status"),
        }, ct, Db.In("p_EnquiryId", enquiryId));

    /// <summary>Sets an enquiry's status. Procedure: USP_Tuition_UpdateEnquiryStatus.</summary>
    /// <param name="enquiryId">The enquiry id.</param>
    /// <param name="status">The status to set.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateEnquiryStatus(int enquiryId, string status, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_UpdateEnquiryStatus", ct, Db.In("p_EnquiryId", enquiryId), Db.In("p_Status", status));

    /// <summary>True when the enquiry already has an admission. Procedure: USP_Tuition_EnquiryHasAdmission.</summary>
    /// <param name="enquiryId">The enquiry id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> EnquiryHasAdmission(int enquiryId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync("USP_Tuition_EnquiryHasAdmission", ct, Db.In("p_EnquiryId", enquiryId)));

    /// <summary>
    /// Approves an enquiry in one transaction: creates the student's login account, the student record and
    /// the admission record, and marks the enquiry Approved. Ids are filled in on the objects passed.
    /// Procedures: USP_Tuition_InsertUser, USP_Tuition_InsertStudent, USP_Tuition_InsertAdmission, USP_Tuition_UpdateEnquiryStatus.
    /// </summary>
    /// <param name="user">The user account row.</param>
    /// <param name="student">The student row.</param>
    /// <param name="admission">The admission row to insert.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task ApproveEnquiry(AppUser user, Student student, Admission admission, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                await UserDAL.InsertUser(tx, user, ct);
                student.UserId = user.Id;
                await StudentDAL.InsertStudent(tx, student, ct);
                var newId = Db.Out("p_NewId", MySqlDbType.Int32);
                await tx.ExecuteAsync(
                    "USP_Tuition_InsertAdmission",
                    ct,
                    Db.In("p_EnquiryId", admission.EnquiryId),
                    Db.In("p_StudentId", student.Id),
                    Db.In("p_ApprovedByUserId", admission.ApprovedByUserId),
                    Db.In("p_AdmissionNumber", admission.AdmissionNumber),
                    Db.In("p_Status", admission.Status),
                    Db.In("p_ApprovedAtUtc", admission.ApprovedAtUtc),
                    newId);
                admission.Id = Convert.ToInt32(newId.Value);
                admission.StudentId = student.Id;
                await tx.ExecuteAsync(
                    "USP_Tuition_UpdateEnquiryStatus",
                    ct,
                    Db.In("p_EnquiryId", admission.EnquiryId),
                    Db.In("p_Status", "Approved"));
                return true;
            },
            ct);

    /// <summary>Admissions with the student's name and class, newest first. Procedure: USP_Tuition_ListAdmissions.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<AdmissionResponse>> ListAdmissions(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListAdmissions",
            r => new AdmissionResponse(
                r.Int("Id"),
                r.Str("AdmissionNumber"),
                r.Str("Status"),
                r.DateTime("ApprovedAtUtc"),
                r.Int("StudentId"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.Int("ClassRoomId")),
            ct);
}
