using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>Business rules for the subject catalogue.</summary>
public sealed class SubjectBAL(SubjectDAL subjectDal)
{
    /// <summary>
    /// Lists active subjects by name.
    /// DAL: SubjectDAL.ListActiveSubjects (USP_Tuition_ListActiveSubjects).
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(CancellationToken ct) =>
        ApiReply.Create(200, "Subjects loaded", await subjectDal.ListActiveSubjects(ct));

    /// <summary>
    /// Creates a subject.
    /// Validations: name 1-100 characters; no other active subject may have the same name (409).
    /// DAL: SubjectDAL.ActiveSubjectNameExists, SubjectDAL.InsertSubject (USP_Tuition_InsertSubject).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id and name.</returns>
    public async Task<ServiceResult> Create(SubjectRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return ApiReply.Fail(400, "Enter a subject name up to 100 characters");
        if (await subjectDal.ActiveSubjectNameExists(name, null, ct)) return ApiReply.Fail(409, "This subject already exists");
        var id = await subjectDal.InsertSubject(name, ct);
        return ApiReply.Create(201, "Subject created", new { Id = id, Name = name });
    }

    /// <summary>
    /// Renames an active subject.
    /// Validations: the subject must be active (404); name 1-100 characters; the name must be unique among active subjects (409).
    /// DAL: SubjectDAL.GetActiveSubjectById, SubjectDAL.ActiveSubjectNameExists, SubjectDAL.UpdateSubject (USP_Tuition_UpdateSubject).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Update(int id, SubjectRequest request, CancellationToken ct)
    {
        var subject = await subjectDal.GetActiveSubjectById(id, ct);
        if (subject is null) return ApiReply.Fail(404, "Subject not found");
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return ApiReply.Fail(400, "Enter a subject name up to 100 characters");
        if (await subjectDal.ActiveSubjectNameExists(name, id, ct)) return ApiReply.Fail(409, "This subject already exists");
        await subjectDal.UpdateSubject(id, name, ct);
        return ApiReply.Create(200, "Subject updated", new { subject.Id, Name = name });
    }

    /// <summary>
    /// Deactivates a subject.
    /// Validations: the subject must be active (404); no class or teacher assignment may still use it (409).
    /// DAL: SubjectDAL.GetActiveSubjectById, SubjectDAL.SubjectIsInUse, SubjectDAL.DeactivateSubject (USP_Tuition_DeactivateSubject).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Deactivate(int id, CancellationToken ct)
    {
        var subject = await subjectDal.GetActiveSubjectById(id, ct);
        if (subject is null) return ApiReply.Fail(404, "Subject not found");
        if (await subjectDal.SubjectIsInUse(id, ct))
            return ApiReply.Fail(409, "Remove this subject from its classes and teacher assignments before deactivating it");
        await subjectDal.DeactivateSubject(id, ct);
        return ApiReply.Create(200, "Subject deactivated", new { subject.Id, IsActive = false });
    }
}
