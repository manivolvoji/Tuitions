using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for homework and students' submissions.
/// Procedures: StoredProcedures/09_Learning.sql.
/// </summary>
public sealed class HomeworkDAL(DbHelper db)
{
    /// <summary>One homework. Procedure: USP_Tuition_GetHomeworkById.</summary>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The homework, or null.</returns>
    public Task<Homework?> GetHomeworkById(int homeworkId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetHomeworkById", Map, ct, Db.In("p_HomeworkId", homeworkId), Db.In("p_ClassRoomId", null));

    /// <summary>One homework, only when it belongs to the class. Procedure: USP_Tuition_GetHomeworkById.</summary>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The homework, or null.</returns>
    public Task<Homework?> GetHomeworkForClass(int homeworkId, int classId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetHomeworkById", Map, ct, Db.In("p_HomeworkId", homeworkId), Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// A class's homework with this student's submission and a status: Submitted when there is a submission,
    /// otherwise Overdue when the due date is before <paramref name="today"/>, otherwise Pending.
    /// Procedure: USP_Tuition_ListStudentHomework.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="today">Today's date, for the Overdue / Pending status.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentHomeworkResponse>> ListStudentHomework(int classId, int studentId, DateOnly today, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListStudentHomework",
            r =>
            {
                var submission = r.NullableInt("SubId") is { } subId
                    ? new SubmissionSummaryResponse(
                        subId,
                        r.DateTime("SubSubmittedAt"),
                        r.Str("SubStatus"),
                        r.NullableStr("SubRemarks"),
                        r.NullableStr("SubAttachmentUrl"),
                        r.NullableDec("SubMarks"),
                        r.NullableStr("SubFeedback"))
                    : null;
                var due = r.Date("DueDate");
                return new StudentHomeworkResponse(
                    r.Int("Id"),
                    r.Str("Title"),
                    r.Str("Description"),
                    due,
                    r.NullableStr("AttachmentUrl"),
                    r.Str("Subject"),
                    r.DateTime("CreatedDate"),
                    submission,
                    submission is not null ? "Submitted" : due < today ? "Overdue" : "Pending");
            },
            ct,
            Db.In("p_ClassRoomId", classId),
            Db.In("p_StudentId", studentId));

    /// <summary>Homework of every class the teacher is assigned to, newest first. Procedure: USP_Tuition_ListTeacherHomework.</summary>
    /// <param name="teacherId">The teacher's user id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherHomeworkResponse>> ListTeacherHomework(int teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListTeacherHomework",
            r => new TeacherHomeworkResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Int("SubjectId"),
                r.Str("Subject"),
                r.Str("Title"),
                r.Str("Description"),
                r.Date("DueDate"),
                r.NullableStr("AttachmentUrl"),
                r.DateTime("CreatedDate")),
            ct,
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>Saves new homework and fills in its Id. Procedure: USP_Tuition_InsertHomework.</summary>
    /// <param name="h">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertHomework(Homework h, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertHomework",
            ct,
            Db.In("p_ClassRoomId", h.ClassRoomId),
            Db.In("p_SubjectId", h.SubjectId),
            Db.In("p_Title", h.Title),
            Db.In("p_Description", h.Description),
            Db.In("p_DueDate", h.DueDate),
            Db.In("p_AttachmentUrl", h.AttachmentUrl),
            Db.In("p_CreatedByUserId", h.CreatedByUserId),
            Db.In("p_CreatedDate", h.CreatedDate),
            newId);
        h.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>One submission by its id. Procedure: USP_Tuition_GetHomeworkSubmission.</summary>
    /// <param name="submissionId">The submission id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The submission, or null.</returns>
    public Task<HomeworkSubmission?> GetSubmissionById(int submissionId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetHomeworkSubmission", MapSubmission, ct,
            Db.In("p_SubmissionId", submissionId), Db.In("p_HomeworkId", null), Db.In("p_StudentId", null));

    /// <summary>A student's submission for one homework. Procedure: USP_Tuition_GetHomeworkSubmission.</summary>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The submission, or null.</returns>
    public Task<HomeworkSubmission?> GetStudentSubmission(int homeworkId, int studentId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetHomeworkSubmission", MapSubmission, ct,
            Db.In("p_SubmissionId", null), Db.In("p_HomeworkId", homeworkId), Db.In("p_StudentId", studentId));

    /// <summary>A homework's submissions with student names. Procedure: USP_Tuition_ListHomeworkSubmissions.</summary>
    /// <param name="homeworkId">The homework id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<SubmissionResponse>> ListHomeworkSubmissions(int homeworkId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListHomeworkSubmissions",
            r => new SubmissionResponse(
                r.Int("Id"),
                r.Int("StudentId"),
                r.Str("AdmissionNumber"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.DateTime("SubmittedAt"),
                r.NullableStr("AttachmentUrl"),
                r.NullableStr("Remarks"),
                r.NullableDec("Marks"),
                r.NullableStr("Feedback"),
                r.Str("Status")),
            ct,
            Db.In("p_HomeworkId", homeworkId));

    /// <summary>
    /// Inserts the student's submission or replaces their earlier answer, and fills in its Id.
    /// Procedure: USP_Tuition_SaveHomeworkSubmission.
    /// </summary>
    /// <param name="s">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task SaveSubmission(HomeworkSubmission s, CancellationToken ct)
    {
        var id = Db.Out("p_Id", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_SaveHomeworkSubmission",
            ct,
            Db.In("p_HomeworkId", s.HomeworkId),
            Db.In("p_StudentId", s.StudentId),
            Db.In("p_AttachmentUrl", s.AttachmentUrl),
            Db.In("p_Remarks", s.Remarks),
            Db.In("p_SubmittedAt", s.SubmittedAt),
            Db.In("p_Status", s.Status),
            id);
        s.Id = Convert.ToInt32(id.Value);
    }

    /// <summary>Records marks and feedback; the submission becomes Evaluated. Procedure: USP_Tuition_EvaluateHomeworkSubmission.</summary>
    /// <param name="submissionId">The submission id.</param>
    /// <param name="marks">The marks.</param>
    /// <param name="feedback">Optional feedback to the student.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task EvaluateSubmission(int submissionId, decimal marks, string? feedback, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_EvaluateHomeworkSubmission",
            ct,
            Db.In("p_SubmissionId", submissionId),
            Db.In("p_Marks", marks),
            Db.In("p_Feedback", feedback));

    private static Homework Map(System.Data.Common.DbDataReader r) => new()
    {
        Id = r.Int("Id"),
        ClassRoomId = r.Int("ClassRoomId"),
        SubjectId = r.Int("SubjectId"),
        Title = r.Str("Title"),
        Description = r.Str("Description"),
        DueDate = r.Date("DueDate"),
        AttachmentUrl = r.NullableStr("AttachmentUrl"),
        CreatedByUserId = r.Int("CreatedByUserId"),
        CreatedDate = r.DateTime("CreatedDate"),
    };

    private static HomeworkSubmission MapSubmission(System.Data.Common.DbDataReader r) => new()
    {
        Id = r.Int("Id"),
        HomeworkId = r.Int("HomeworkId"),
        StudentId = r.Int("StudentId"),
        SubmittedAt = r.DateTime("SubmittedAt"),
        AttachmentUrl = r.NullableStr("AttachmentUrl"),
        Remarks = r.NullableStr("Remarks"),
        Marks = r.NullableDec("Marks"),
        Feedback = r.NullableStr("Feedback"),
        Status = r.Str("Status"),
    };
}
