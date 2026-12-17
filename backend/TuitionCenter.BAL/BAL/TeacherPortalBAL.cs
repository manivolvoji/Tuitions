using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>The signed-in teacher's own classes, students, timetable and homework.</summary>
public sealed class TeacherPortalBAL(
    StudentDAL studentDal,
    TeacherDAL teacherDal,
    TimetableDAL timetableDal,
    AttendanceDAL attendanceDal,
    HomeworkDAL homeworkDal,
    NotificationDAL notificationDal)
{
    private static ServiceResult NotYourClass() => ApiReply.Fail(403, "You are not assigned to this class");
    private static ServiceResult NotYourSubject() => ApiReply.Fail(403, "You are not assigned to this class and subject");

    /// <summary>The teacher's assignments to active classes and subjects. DAL: TeacherDAL.ListTeacherClasses.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Classes(int teacherId, CancellationToken ct) =>
        ApiReply.Create(200, "Assigned classes loaded", await teacherDal.ListTeacherClasses(teacherId, ct));

    /// <summary>Active students across all the teacher's classes, searchable and paged. DAL: StudentDAL.SearchActiveStudents.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="search">Optional text matched against name, e-mail or admission number.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> AllStudents(int teacherId, int? page, int? pageSize, string? search, CancellationToken ct)
    {
        var paging = Paging.From(page, pageSize);
        var result = await studentDal.SearchActiveStudents(search, null, teacherId, paging.Skip, paging.PageSize, ct);
        var items = result.Items.Select(s => new
        {
            s.Id,
            s.AdmissionNumber,
            s.FirstName,
            s.LastName,
            className = s.ClassName,
            s.Section,
        }).ToList();
        return ApiReply.Create(200, "Assigned students loaded", new
        {
            items,
            total = result.Total,
            page = paging.Page,
            pageSize = paging.PageSize,
        });
    }

    /// <summary>
    /// A class's active students by last name.
    /// Validation: the teacher must be assigned to the class (403).
    /// DAL: TeacherDAL.IsAssignedToClass, StudentDAL.ListActiveStudentsInClass.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Students(int teacherId, int classId, CancellationToken ct)
    {
        if (!await teacherDal.IsAssignedToClass(teacherId, classId, ct)) return NotYourClass();
        var roster = await studentDal.ListActiveStudentsInClass(classId, orderByLastName: true, ct);
        return ApiReply.Create(200, "Class students loaded", roster.Select(s => new
        {
            s.Id,
            s.AdmissionNumber,
            s.FirstName,
            s.LastName,
            s.Email,
            s.ClassRoomId,
        }).ToList());
    }

    /// <summary>The teacher's timetable. DAL: TimetableDAL.ListTeacherTimetable.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Timetable(int teacherId, CancellationToken ct) =>
        ApiReply.Create(200, "Timetable loaded", await timetableDal.ListTeacherTimetable(teacherId, ct));

    /// <summary>
    /// A class's students with any attendance already saved for the day.
    /// Validation: the teacher must be assigned to the class (403).
    /// DAL: TeacherDAL.IsAssignedToClass, StudentDAL.ListActiveStudentsInClass, AttendanceDAL.ListAttendanceForDay.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="date">The day.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> AttendanceRoster(int teacherId, int classId, DateOnly date, CancellationToken ct)
    {
        if (!await teacherDal.IsAssignedToClass(teacherId, classId, ct)) return NotYourClass();
        var roster = await studentDal.ListActiveStudentsInClass(classId, orderByLastName: true, ct);
        var marks = await attendanceDal.ListAttendanceForDay(date, roster.Select(s => s.Id).ToList(), ct);
        var data = roster.Select(s => new
        {
            s.Id,
            s.AdmissionNumber,
            s.FirstName,
            s.LastName,
            attendance = marks.TryGetValue(s.Id, out var m) ? new { m.Id, m.Status } : null
        }).ToList();
        return ApiReply.Create(200, "Attendance roster loaded", data);
    }

    /// <summary>Homework of the teacher's classes, newest first. DAL: HomeworkDAL.ListTeacherHomework.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> HomeworkList(int teacherId, CancellationToken ct) =>
        ApiReply.Create(200, "Assignments loaded", await homeworkDal.ListTeacherHomework(teacherId, ct));

    /// <summary>
    /// Sets homework for a class + subject the teacher teaches and notifies the class's active students.
    /// Validations: title (up to 160) and instructions required; due date today (UTC) or later; the teacher must be
    /// assigned to the class + subject (403).
    /// DAL: TeacherDAL.IsAssignedToSubject, HomeworkDAL.InsertHomework (USP_Tuition_InsertHomework),
    /// StudentDAL.ListActiveStudentUserIdsInClass, NotificationDAL.InsertNotifications.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the new homework.</returns>
    public async Task<ServiceResult> CreateHomework(int teacherId, HomeworkRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title)
            || request.Title.Length > 160
            || string.IsNullOrWhiteSpace(request.Description)
            || request.DueDate < DateOnly.FromDateTime(DateTime.UtcNow))
            return ApiReply.Fail(400, "Enter a title, instructions, and a due date today or later");
        if (!await teacherDal.IsAssignedToSubject(teacherId, request.ClassRoomId, request.SubjectId, ct)) return NotYourSubject();

        var item = new Homework
        {
            ClassRoomId = request.ClassRoomId,
            SubjectId = request.SubjectId,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            DueDate = request.DueDate,
            AttachmentUrl = request.AttachmentUrl?.Trim(),
            CreatedByUserId = teacherId,
        };
        await homeworkDal.InsertHomework(item, ct);

        var recipients = await studentDal.ListActiveStudentUserIdsInClass(item.ClassRoomId, ct);
        await notificationDal.InsertNotifications(
            recipients,
            "Homework",
            "New homework assigned",
            $"{item.Title} is due {item.DueDate:dd MMM yyyy}.",
            "/student/homework",
            ct);
        return ApiReply.Create(201, "Assignment created", new { item.Id, item.Title, item.ClassRoomId, item.SubjectId, item.DueDate });
    }

    /// <summary>
    /// A homework's submissions.
    /// Validations: the homework must exist (404); the teacher must teach its class + subject (403).
    /// DAL: HomeworkDAL.GetHomeworkById, TeacherDAL.IsAssignedToSubject, HomeworkDAL.ListHomeworkSubmissions.
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Submissions(int teacherId, int homeworkId, CancellationToken ct)
    {
        var task = await homeworkDal.GetHomeworkById(homeworkId, ct);
        if (task is null) return ApiReply.Fail(404, "Assignment not found");
        if (!await teacherDal.IsAssignedToSubject(teacherId, task.ClassRoomId, task.SubjectId, ct)) return NotYourSubject();
        return ApiReply.Create(200, "Submissions loaded", await homeworkDal.ListHomeworkSubmissions(homeworkId, ct));
    }

    /// <summary>
    /// Gives marks and feedback. The submission becomes Evaluated and can no longer be resubmitted.
    /// Validations: the submission must exist (404); the teacher must teach the homework's class + subject (403);
    /// marks 0-100 (400).
    /// DAL: HomeworkDAL.GetSubmissionById, HomeworkDAL.GetHomeworkById, TeacherDAL.IsAssignedToSubject,
    /// HomeworkDAL.EvaluateSubmission (USP_Tuition_EvaluateHomeworkSubmission).
    /// </summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="submissionId">The submission id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Evaluate(int teacherId, int submissionId, HomeworkEvaluationRequest request, CancellationToken ct)
    {
        var submission = await homeworkDal.GetSubmissionById(submissionId, ct);
        if (submission is null) return ApiReply.Fail(404, "Submission not found");
        var task = await homeworkDal.GetHomeworkById(submission.HomeworkId, ct);
        if (task is null || !await teacherDal.IsAssignedToSubject(teacherId, task.ClassRoomId, task.SubjectId, ct)) return NotYourSubject();
        if (request.Marks < 0 || request.Marks > 100) return ApiReply.Fail(400, "Marks must be between 0 and 100");

        var feedback = request.Feedback?.Trim();
        await homeworkDal.EvaluateSubmission(submissionId, request.Marks, feedback, ct);
        return ApiReply.Create(200, "Submission evaluated", new
        {
            submission.Id,
            Marks = (decimal?)request.Marks,
            Feedback = feedback,
            Status = "Evaluated",
        });
    }
}
