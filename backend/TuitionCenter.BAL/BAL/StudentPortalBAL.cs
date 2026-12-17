using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>Everything the signed-in student sees about themselves: profile, subjects, timetable, homework, results and fees.</summary>
public sealed class StudentPortalBAL(
    StudentDAL studentDal,
    ClassDAL classDal,
    TimetableDAL timetableDal,
    HomeworkDAL homeworkDal,
    ExamDAL examDal,
    FeeDAL feeDal,
    UploadBAL uploadBal)
{
    private static ServiceResult NoStudent() => ApiReply.Fail(404, "Student record not found");

    /// <summary>The student's profile (404 without a student record). DAL: StudentDAL.GetStudentProfileByUserId.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Profile(int userId, CancellationToken ct)
    {
        var data = await studentDal.GetStudentProfileByUserId(userId, ct);
        return data is null ? NoStudent() : ApiReply.Create(200, "Profile loaded", data);
    }

    /// <summary>
    /// Students may change their contact and parent details, not their name or class. Values are trimmed.
    /// Validation: the account must have a student record (404).
    /// DAL: StudentDAL.GetStudentByUserId, StudentDAL.UpdateStudentOwnProfile (USP_Tuition_UpdateStudentOwnProfile).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> UpdateProfile(int userId, StudentProfileUpdateRequest request, CancellationToken ct)
    {
        if (await studentDal.GetStudentByUserId(userId, activeOnly: false, ct) is null) return NoStudent();
        await studentDal.UpdateStudentOwnProfile(
            userId,
            request.Phone?.Trim(),
            request.Address?.Trim(),
            request.Gender?.Trim(),
            request.DateOfBirth,
            request.ParentName?.Trim(),
            request.ParentPhone?.Trim(),
            request.ParentEmail?.Trim(),
            DateTime.UtcNow,
            ct);
        return ApiReply.Create(200, "Profile updated");
    }

    /// <summary>The active subjects of the student's class. DAL: StudentDAL.GetStudentByUserId, ClassDAL.ListClassSubjects.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Subjects(int userId, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        return student is null
            ? NoStudent()
            : ApiReply.Create(200, "Subjects loaded", await classDal.ListClassSubjects(student.ClassRoomId, ct));
    }

    /// <summary>The student's class timetable. DAL: StudentDAL.GetStudentByUserId, TimetableDAL.ListClassTimetable.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Timetable(int userId, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        return student is null
            ? NoStudent()
            : ApiReply.Create(200, "Timetable loaded", await timetableDal.ListClassTimetable(student.ClassRoomId, ct));
    }

    /// <summary>
    /// The class's homework with this student's submission and a Submitted / Overdue / Pending status.
    /// DAL: StudentDAL.GetStudentByUserId, HomeworkDAL.ListStudentHomework (USP_Tuition_ListStudentHomework).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> HomeworkList(int userId, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        if (student is null) return NoStudent();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return ApiReply.Create(
            200,
            "Assignments loaded",
            await homeworkDal.ListStudentHomework(student.ClassRoomId, student.Id, today, ct));
    }

    /// <summary>
    /// Submits (or re-submits) an answer.
    /// Validations: student record (404); the homework must belong to the student's class (404); not already evaluated (409);
    /// an answer or an attachment is required (400).
    /// DAL: HomeworkDAL.GetHomeworkForClass, HomeworkDAL.GetStudentSubmission, HomeworkDAL.SaveSubmission (USP_Tuition_SaveHomeworkSubmission).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> SubmitHomework(int userId, int homeworkId, HomeworkSubmissionRequest request, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        if (student is null) return NoStudent();
        if (await homeworkDal.GetHomeworkForClass(homeworkId, student.ClassRoomId, ct) is null)
            return ApiReply.Fail(404, "Assignment not found for your class");
        var existing = await homeworkDal.GetStudentSubmission(homeworkId, student.Id, ct);
        if (existing?.Status == "Evaluated") return ApiReply.Fail(409, "This assignment has already been evaluated");
        if (string.IsNullOrWhiteSpace(request.AttachmentUrl) && string.IsNullOrWhiteSpace(request.Remarks))
            return ApiReply.Fail(400, "Add an answer or an attachment before submitting");

        var submission = new HomeworkSubmission
        {
            HomeworkId = homeworkId,
            StudentId = student.Id,
            AttachmentUrl = request.AttachmentUrl?.Trim(),
            Remarks = request.Remarks?.Trim(),
            SubmittedAt = DateTime.UtcNow,
            Status = "Submitted",
        };
        await homeworkDal.SaveSubmission(submission, ct);
        return ApiReply.Create(200, "Assignment submitted", new { submission.Id, submission.Status, submission.SubmittedAt });
    }

    /// <summary>
    /// Checks a homework can still be submitted, before an attachment is uploaded for it.
    /// Validations: active student record (404); homework of the student's class (404); not evaluated (409).
    /// DAL: StudentDAL.GetStudentByUserId, HomeworkDAL.GetHomeworkForClass, HomeworkDAL.GetStudentSubmission.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> ValidateHomeworkForSubmission(int userId, int homeworkId, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: true, ct);
        if (student is null) return NoStudent();
        if (await homeworkDal.GetHomeworkForClass(homeworkId, student.ClassRoomId, ct) is null)
            return ApiReply.Fail(404, "Assignment not found for your class");
        var submission = await homeworkDal.GetStudentSubmission(homeworkId, student.Id, ct);
        return submission?.Status == "Evaluated"
            ? ApiReply.Fail(409, "This assignment has already been evaluated")
            : ApiReply.Create(200, "Assignment is available for submission");
    }

    /// <summary>
    /// Uploads a file and submits it as the answer. The homework is checked first (see
    /// <see cref="ValidateHomeworkForSubmission"/>) so no orphan file is stored; then the file is checked and stored
    /// (see <see cref="UploadBAL.Store"/>, 400 with the reason); then it is submitted with the file's link as the
    /// attachment and its original name as the remarks (see <see cref="SubmitHomework"/>).
    /// </summary>
    /// <param name="userId">The signed-in student's user id.</param>
    /// <param name="homeworkId">The homework to answer.</param>
    /// <param name="file">The answer file, or null when none was sent.</param>
    /// <param name="baseUrl">The API's scheme and host, used to build the file's link.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>200 with the submission's id, status and time; or the first failure.</returns>
    public async Task<ServiceResult> SubmitHomeworkAttachment(
        int userId,
        int homeworkId,
        UploadFileRequest? file,
        string baseUrl,
        CancellationToken ct)
    {
        var validation = await ValidateHomeworkForSubmission(userId, homeworkId, ct);
        if (validation.StatusCode >= 400) return validation;
        var (stored, error) = await uploadBal.Store(file, ct);
        if (stored is null) return ApiReply.Fail(400, error!);
        return await SubmitHomework(
            userId,
            homeworkId,
            new HomeworkSubmissionRequest(UploadBAL.FileUrl(baseUrl, stored.Name), stored.OriginalName),
            ct);
    }

    /// <summary>
    /// Marks from published exams with percentage and grade.
    /// DAL: StudentDAL.GetStudentByUserId, ExamDAL.ListStudentPublishedResults (USP_Tuition_ListStudentPublishedResults).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Results(int userId, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        if (student is null) return NoStudent();
        var rows = await examDal.ListStudentPublishedResults(student.Id, ct);
        var data = rows.Select(x =>
        {
            var percentage = x.MaximumMarks == 0 ? 0 : Math.Round((double)(x.Marks * 100m / x.MaximumMarks), 1);
            return new { x.Exam, x.ExamDate, x.Subject, x.Marks, x.MaximumMarks, x.Remarks, percentage, grade = Grade(percentage) };
        }).ToList();
        return ApiReply.Create(200, "Published results loaded", data);
    }

    /// <summary>A+ from 90%, A from 80%, B from 70%, C from 60%, D from 50%, otherwise F.</summary>
    private static string Grade(double percentage) => percentage switch
    {
        >= 90 => "A+",
        >= 80 => "A",
        >= 70 => "B",
        >= 60 => "C",
        >= 50 => "D",
        _ => "F"
    };

    /// <summary>
    /// Fee summary. With invoices, the amount due and pending come from the invoices; without any, they fall back
    /// to the class's fee structures minus everything paid.
    /// DAL: FeeDAL.ListClassFeeStructures, FeeDAL.ListStudentPayments, FeeDAL.ListStudentInvoices.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Fees(int userId, CancellationToken ct)
    {
        var student = await studentDal.GetStudentByUserId(userId, activeOnly: false, ct);
        if (student is null) return NoStudent();

        var structures = await feeDal.ListClassFeeStructures(student.ClassRoomId, ct);
        var history = await feeDal.ListStudentPayments(student.Id, ct);
        var invoices = await feeDal.ListStudentInvoices(student.Id, ct);

        var totalDue = invoices.Count > 0 ? invoices.Sum(i => i.AmountDue) : structures.Sum(x => x.Amount);
        var totalPaid = history.Sum(x => x.Amount);
        var pending = invoices.Count > 0 ? invoices.Sum(i => Math.Max(0m, i.AmountDue - i.Paid)) : Math.Max(0m, totalDue - totalPaid);
        return ApiReply.Create(200, "Fee summary loaded", new
        {
            structures,
            invoices = invoices.Select(i => new
            {
                i.InvoiceNumber,
                i.BillingPeriod,
                i.FeeName,
                i.AmountDue,
                i.DueDate,
                i.Status,
                i.Paid,
                balance = Math.Max(0m, i.AmountDue - i.Paid),
            }),
            payments = history,
            totalDue,
            totalPaid,
            pending,
        });
    }
}
