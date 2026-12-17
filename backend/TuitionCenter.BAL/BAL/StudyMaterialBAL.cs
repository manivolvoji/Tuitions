using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for study material (notes, documents, images, video links) shared with a class for a subject.
/// Students see their class's material; teachers see and manage material for subjects they teach.
/// </summary>
public sealed class StudyMaterialBAL(
    StudyMaterialDAL studyMaterialDal,
    StudentDAL studentDal,
    ClassDAL classDal,
    SubjectDAL subjectDal,
    TeacherDAL teacherDal)
{
    private static readonly string[] ResourceTypes = ["PDF Notes", "Document", "Image", "Video Link"];

    /// <summary>
    /// One page of active material visible to the user, newest first, optionally for one class and/or subject.
    /// Validation: a student must have an active student record (404).
    /// DAL: StudentDAL.GetStudentByUserId, StudyMaterialDAL.ListStudyMaterials (USP_Tuition_ListStudyMaterials).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(
        int userId,
        string role,
        int? classId,
        int? subjectId,
        int? page,
        int? pageSize,
        CancellationToken ct)
    {
        int? studentClassId = null;
        if (role == "Student")
        {
            studentClassId = (await studentDal.GetStudentByUserId(userId, activeOnly: true, ct))?.ClassRoomId;
            if (studentClassId is null) return ApiReply.Fail(404, "Student record not found");
        }
        var paging = Paging.From(page, pageSize);
        var filter = new StudyMaterialFilter(studentClassId, role == "Teacher" ? userId : null, classId, subjectId);
        var result = await studyMaterialDal.ListStudyMaterials(filter, paging.Skip, paging.PageSize, ct);
        return ApiReply.Create(200, "Study materials loaded", new
        {
            items = result.Items,
            total = result.Total,
            page = paging.Page,
            pageSize = paging.PageSize,
        });
    }

    /// <summary>
    /// Publishes material for a class + subject.
    /// Validations: title (up to 160), description (up to 4000), a supported type and a resource link (up to 1000)
    /// are required; the link must be http(s); class and subject active; the subject taught in the class; a teacher
    /// must be assigned to the class + subject (403).
    /// DAL: ClassDAL.IsClassActive, SubjectDAL.IsSubjectActive, ClassDAL.ClassHasSubject, TeacherDAL.IsAssignedToSubject,
    /// StudyMaterialDAL.InsertStudyMaterial (USP_Tuition_InsertStudyMaterial).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the new material.</returns>
    public async Task<ServiceResult> Create(int userId, string role, StudyMaterialRequest request, CancellationToken ct)
    {
        var title = request.Title?.Trim();
        var url = request.ResourceUrl?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 160 || string.IsNullOrWhiteSpace(url) || url.Length > 1000 ||
            string.IsNullOrWhiteSpace(request.Description)
            || request.Description.Length > 4000
            || !ResourceTypes.Contains(request.ResourceType))
            return ApiReply.Fail(400, "Enter a title, description, supported material type, and resource link");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return ApiReply.Fail(400, "Use a valid HTTP or HTTPS resource link");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct) || !await subjectDal.IsSubjectActive(request.SubjectId, ct))
            return ApiReply.Fail(400, "Select an active class and subject");
        if (!await classDal.ClassHasSubject(request.ClassRoomId, request.SubjectId, ct))
            return ApiReply.Fail(400, "This subject is not assigned to the selected class");
        if (role == "Teacher" && !await teacherDal.IsAssignedToSubject(userId, request.ClassRoomId, request.SubjectId, ct))
            return ApiReply.Fail(403, "You are not assigned to this class and subject");

        var material = new StudyMaterial
        {
            ClassRoomId = request.ClassRoomId,
            SubjectId = request.SubjectId,
            UploadedByUserId = userId,
            Title = title,
            Description = request.Description.Trim(),
            ResourceType = request.ResourceType,
            ResourceUrl = url
        };
        await studyMaterialDal.InsertStudyMaterial(material, ct);
        return ApiReply.Create(201, "Study material published", new
        {
            material.Id,
            material.Title,
            material.ClassRoomId,
            material.SubjectId,
            material.ResourceType,
            material.ResourceUrl,
        });
    }

    /// <summary>
    /// Hides material.
    /// Validations: it must be active (404); a teacher may remove only material they uploaded for a subject they still teach (403).
    /// DAL: StudyMaterialDAL.GetActiveStudyMaterialById, TeacherDAL.IsAssignedToSubject, StudyMaterialDAL.DeactivateStudyMaterial.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Deactivate(int userId, string role, long id, CancellationToken ct)
    {
        var material = await studyMaterialDal.GetActiveStudyMaterialById(id, ct);
        if (material is null) return ApiReply.Fail(404, "Study material not found");
        if (role == "Teacher"
            && (material.UploadedByUserId != userId
                || !await teacherDal.IsAssignedToSubject(userId, material.ClassRoomId, material.SubjectId, ct)))
            return ApiReply.Fail(403, "You cannot remove this study material");
        await studyMaterialDal.DeactivateStudyMaterial(id, ct);
        return ApiReply.Create(200, "Study material removed");
    }
}
