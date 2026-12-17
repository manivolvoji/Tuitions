using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for classes (name + section + academic year) and the subjects taught in each class.
/// </summary>
public sealed class ClassBAL(ClassDAL classDal, SubjectDAL subjectDal, TeacherDAL teacherDal, StudentDAL studentDal)
{
    /// <summary>
    /// Lists active classes with their student counts. Public: the website enquiry form uses it.
    /// DAL: ClassDAL.ListActiveClasses (USP_Tuition_ListActiveClasses).
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(CancellationToken ct) =>
        ApiReply.Create(200, "Classes loaded", await classDal.ListActiveClasses(ct));

    /// <summary>
    /// Creates a class.
    /// Validations (see <see cref="Validate"/>): name, section and year required; capacity 1-500; an optional class
    /// teacher must be an active teacher; the name + section + year must be unique (409).
    /// DAL: ClassDAL.InsertClass (USP_Tuition_InsertClass).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, name, section, academic year and capacity.</returns>
    public async Task<ServiceResult> Create(ClassRequest request, CancellationToken ct)
    {
        var (error, name, section, year) = await Validate(request, existingId: null, ct);
        if (error is not null) return error;

        var item = new ClassRoom
        {
            Name = name,
            Section = section,
            AcademicYear = year,
            Capacity = request.Capacity,
            ClassTeacherId = request.ClassTeacherId,
        };
        await classDal.InsertClass(item, ct);
        return ApiReply.Create(201, "Class created", new { item.Id, item.Name, item.Section, item.AcademicYear, item.Capacity });
    }

    /// <summary>
    /// Edits an active class.
    /// Validations: the class must be active (404), then the same rules as <see cref="Create"/>.
    /// DAL: ClassDAL.GetActiveClassById, ClassDAL.UpdateClass (USP_Tuition_UpdateClass).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with id, name, section, academic year and capacity.</returns>
    public async Task<ServiceResult> Update(int id, ClassRequest request, CancellationToken ct)
    {
        var item = await classDal.GetActiveClassById(id, ct);
        if (item is null) return ApiReply.Fail(404, "Class not found");
        var (error, name, section, year) = await Validate(request, existingId: id, ct);
        if (error is not null) return error;

        item.Name = name;
        item.Section = section;
        item.AcademicYear = year;
        item.Capacity = request.Capacity;
        item.ClassTeacherId = request.ClassTeacherId;
        item.UpdatedDate = DateTime.UtcNow;
        await classDal.UpdateClass(item, ct);
        return ApiReply.Create(200, "Class updated", new { item.Id, item.Name, item.Section, item.AcademicYear, item.Capacity });
    }

    /// <summary>
    /// Deactivates a class.
    /// Validations: the class must be active (404); no active student may be enrolled in it (409).
    /// DAL: ClassDAL.GetActiveClassById, StudentDAL.CountActiveStudents, ClassDAL.DeactivateClass (USP_Tuition_DeactivateClass).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Deactivate(int id, CancellationToken ct)
    {
        var item = await classDal.GetActiveClassById(id, ct);
        if (item is null) return ApiReply.Fail(404, "Class not found");
        if (await studentDal.CountActiveStudents(id, null, ct) > 0)
            return ApiReply.Fail(409, "A class with enrolled students cannot be deactivated");
        await classDal.DeactivateClass(id, DateTime.UtcNow, ct);
        return ApiReply.Create(200, "Class deactivated", new { item.Id, IsActive = false });
    }

    /// <summary>
    /// Lists the active subjects taught in a class.
    /// Validation: the class must be active (404).
    /// DAL: ClassDAL.IsClassActive, ClassDAL.ListClassSubjects (USP_Tuition_ListClassSubjects).
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> ListSubjects(int classId, CancellationToken ct)
    {
        if (!await classDal.IsClassActive(classId, ct)) return ApiReply.Fail(404, "Class not found");
        return ApiReply.Create(200, "Class subjects loaded", await classDal.ListClassSubjects(classId, ct));
    }

    /// <summary>
    /// Adds a subject to a class by name, creating the subject first when no subject has that name.
    /// Validations: name 1-100 characters; the class must be active (404); the subject must not already be in the class (409).
    /// DAL: ClassDAL.IsClassActive, SubjectDAL.GetSubjectByName, SubjectDAL.InsertSubject, ClassDAL.ClassHasSubject,
    /// ClassDAL.InsertClassSubject (USP_Tuition_InsertClassSubject).
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the subject's id and name.</returns>
    public async Task<ServiceResult> AddSubject(int classId, SubjectRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return ApiReply.Fail(400, "Enter a subject name of up to 100 characters");
        if (!await classDal.IsClassActive(classId, ct)) return ApiReply.Fail(404, "Class not found");

        var subject = await subjectDal.GetSubjectByName(name, ct);
        if (subject is null)
        {
            subject = new Subject { Name = name };
            subject.Id = await subjectDal.InsertSubject(name, ct);
        }
        if (await classDal.ClassHasSubject(classId, subject.Id, ct))
            return ApiReply.Fail(409, "This subject is already assigned to the class");

        await classDal.InsertClassSubject(classId, subject.Id, ct);
        return ApiReply.Create(201, "Subject added to class", new { subject.Id, subject.Name });
    }

    /// <summary>Shared validation for create and update; returns the trimmed values or an error.</summary>
    private async Task<(ServiceResult? Error, string Name, string Section, string Year)> Validate(
        ClassRequest request,
        int? existingId,
        CancellationToken ct)
    {
        var name = request.Name?.Trim();
        var section = request.Section?.Trim();
        var year = request.AcademicYear?.Trim();
        if (string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(section)
            || string.IsNullOrWhiteSpace(year)
            || request.Capacity < 1
            || request.Capacity > 500)
            return (ApiReply.Fail(400, "Enter a class, section, academic year, and capacity between 1 and 500"), "", "", "");
        if (request.ClassTeacherId.HasValue && !await teacherDal.TeacherExists(request.ClassTeacherId.Value, activeOnly: true, ct))
            return (ApiReply.Fail(400, "Select an active teacher"), "", "", "");
        if (await classDal.ClassExists(name, section, year, existingId, ct))
            return (ApiReply.Fail(409, "This class, section, and academic year already exist"), "", "", "");
        return (null, name, section, year);
    }
}
