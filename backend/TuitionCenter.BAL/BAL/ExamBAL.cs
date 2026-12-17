using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for exams: create, add subject papers, publish, and record marks.
/// Students see an exam's results only once it is published.
/// </summary>
public sealed class ExamBAL(
    ExamDAL examDal,
    StudentDAL studentDal,
    ClassDAL classDal,
    TeacherDAL teacherDal,
    NotificationDAL notificationDal)
{
    /// <summary>
    /// Lists exams by role: a student sees their class's published exams, a teacher sees their classes' exams,
    /// an admin sees all.
    /// Validation: a student must have a student record (404).
    /// DAL: StudentDAL.GetStudentByUserId, ExamDAL.ListExams (USP_Tuition_ListExams).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(int userId, string role, CancellationToken ct)
    {
        var data = role switch
        {
            "Student" => await studentDal.GetStudentByUserId(userId, activeOnly: false, ct) is { } student
                ? await examDal.ListExams(student.ClassRoomId, publishedOnly: true, teacherId: null, ct)
                : null,
            "Teacher" => await examDal.ListExams(null, publishedOnly: false, teacherId: userId, ct),
            _ => await examDal.ListExams(null, publishedOnly: false, teacherId: null, ct)
        };
        return data is null ? ApiReply.Fail(404, "Student record not found") : ApiReply.Create(200, "Examinations loaded", data);
    }

    /// <summary>
    /// Creates an exam and notifies every active student in the class.
    /// Validations: name 1-120 characters; the class must be active.
    /// DAL: ClassDAL.IsClassActive, ExamDAL.InsertExam (USP_Tuition_InsertExam), StudentDAL.ListActiveStudentUserIdsInClass,
    /// NotificationDAL.InsertNotifications (USP_Tuition_InsertNotifications).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, name, class, date and published flag.</returns>
    public async Task<ServiceResult> Create(int userId, ExamRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120) return ApiReply.Fail(400, "Enter an exam name up to 120 characters");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct)) return ApiReply.Fail(400, "Select an active class");

        var item = new Exam { ClassRoomId = request.ClassRoomId, Name = name, ExamDate = request.ExamDate, CreatedByUserId = userId };
        await examDal.InsertExam(item, ct);

        var recipients = await studentDal.ListActiveStudentUserIdsInClass(item.ClassRoomId, ct);
        await notificationDal.InsertNotifications(
            recipients,
            "UpcomingExam",
            "Upcoming examination",
            $"{item.Name} is scheduled for {item.ExamDate:dd MMM yyyy}.",
            "/student/results",
            ct);
        return ApiReply.Create(201, "Examination created", new { item.Id, item.Name, item.ClassRoomId, item.ExamDate, item.IsPublished });
    }

    /// <summary>
    /// Adds a subject paper to an exam.
    /// Validations: the exam must exist (404) and be unpublished (409); maximum marks 1-10000;
    /// the subject must be taught in the exam's class; the subject must not already be in the exam (409).
    /// DAL: ExamDAL.GetExamById, ClassDAL.ClassHasSubject, ExamDAL.ExamHasPaper, ExamDAL.InsertExamPaper (USP_Tuition_InsertExamPaper).
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> AddSubject(int examId, ExamSubjectRequest request, CancellationToken ct)
    {
        var exam = await examDal.GetExamById(examId, ct);
        if (exam is null) return ApiReply.Fail(404, "Examination not found");
        if (exam.IsPublished) return ApiReply.Fail(409, "Published examinations cannot be changed");
        if (request.MaximumMarks <= 0 || request.MaximumMarks > 10000)
            return ApiReply.Fail(400, "Maximum marks must be between 1 and 10000");
        if (!await classDal.ClassHasSubject(exam.ClassRoomId, request.SubjectId, ct))
            return ApiReply.Fail(400, "Subject is not assigned to this class");
        if (await examDal.ExamHasPaper(examId, request.SubjectId, ct))
            return ApiReply.Fail(409, "Subject is already included in this examination");

        var id = await examDal.InsertExamPaper(examId, request.SubjectId, request.MaximumMarks, ct);
        return ApiReply.Create(201, "Subject added to examination", new
        {
            Id = id,
            ExamId = examId,
            request.SubjectId,
            request.MaximumMarks,
        });
    }

    /// <summary>
    /// Publishes an exam so students can see its results.
    /// Validations: the exam must exist (404) and have at least one paper (409).
    /// DAL: ExamDAL.GetExamById, ExamDAL.ExamHasPaper, ExamDAL.PublishExam (USP_Tuition_PublishExam).
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Publish(int examId, CancellationToken ct)
    {
        var exam = await examDal.GetExamById(examId, ct);
        if (exam is null) return ApiReply.Fail(404, "Examination not found");
        if (!await examDal.ExamHasPaper(examId, null, ct)) return ApiReply.Fail(409, "Add at least one subject before publishing");
        await examDal.PublishExam(examId, ct);
        return ApiReply.Create(200, "Examination published", new { exam.Id, IsPublished = true });
    }

    /// <summary>
    /// Saves (or overwrites) a student's marks for one exam paper.
    /// Validations: marks not negative; the paper must exist (404); marks not above the paper's maximum;
    /// the student must be active and in the exam's class; a teacher may only mark subjects they teach in that class (403).
    /// DAL: ExamDAL.GetExamPaper, StudentDAL.GetActiveStudentById, TeacherDAL.IsAssignedToSubject,
    /// ExamDAL.SaveStudentMark (USP_Tuition_SaveStudentMark).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> RecordMark(int userId, string role, MarkRequest request, CancellationToken ct)
    {
        if (request.Marks < 0) return ApiReply.Fail(400, "Marks cannot be negative");
        var paper = await examDal.GetExamPaper(request.ExamId, request.SubjectId, ct);
        if (paper is null) return ApiReply.Fail(404, "Examination subject not found");
        if (request.Marks > paper.MaximumMarks) return ApiReply.Fail(400, "Marks exceed the maximum for this subject");
        var student = await studentDal.GetActiveStudentById(request.StudentId, ct);
        if (student is null || student.ClassRoomId != paper.ClassRoomId)
            return ApiReply.Fail(400, "Student is not enrolled in this examination's class");
        if (role == "Teacher" && !await teacherDal.IsAssignedToSubject(userId, paper.ClassRoomId, request.SubjectId, ct))
            return ApiReply.Fail(403, "You are not assigned to this class and subject");

        var remarks = request.Remarks?.Trim();
        var id = await examDal.SaveStudentMark(request.ExamId, request.StudentId, request.SubjectId, request.Marks, remarks, ct);
        return ApiReply.Create(200, "Marks saved", new
        {
            Id = id,
            request.ExamId,
            request.StudentId,
            request.SubjectId,
            request.Marks,
            Remarks = remarks,
        });
    }
}
