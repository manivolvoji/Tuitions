using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for exams, their subject papers and students' marks.
/// Procedures: StoredProcedures/03_Academics.sql.
/// </summary>
public sealed class ExamDAL(DbHelper db)
{
    /// <summary>
    /// Exams with class names, ordered by exam date.
    /// Procedure: USP_Tuition_ListExams.
    /// </summary>
    /// <param name="classId">Only this class, or null.</param>
    /// <param name="publishedOnly">True to list published exams only.</param>
    /// <param name="teacherId">Only the classes this teacher is assigned to, or null.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<ExamResponse>> ListExams(int? classId, bool publishedOnly, int? teacherId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListExams",
            r => new ExamResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Str("Name"),
                r.Date("ExamDate"),
                r.Bool("IsPublished"),
                r.DateTime("CreatedDate")),
            ct,
            Db.In("p_ClassRoomId", classId),
            Db.In("p_PublishedOnly", publishedOnly),
            Db.In("p_TeacherUserId", teacherId));

    /// <summary>
    /// One exam.
    /// Procedure: USP_Tuition_GetExamById.
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The exam, or null when it does not exist.</returns>
    public Task<Exam?> GetExamById(int examId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetExamById", r => new Exam
        {
            Id = r.Int("Id"),
            ClassRoomId = r.Int("ClassRoomId"),
            Name = r.Str("Name"),
            ExamDate = r.Date("ExamDate"),
            IsPublished = r.Bool("IsPublished"),
            CreatedByUserId = r.Int("CreatedByUserId"),
            CreatedDate = r.DateTime("CreatedDate"),
        }, ct, Db.In("p_ExamId", examId));

    /// <summary>
    /// Creates an unpublished exam and fills in its Id.
    /// Procedure: USP_Tuition_InsertExam.
    /// </summary>
    /// <param name="e">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertExam(Exam e, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertExam",
            ct,
            Db.In("p_ClassRoomId", e.ClassRoomId),
            Db.In("p_Name", e.Name),
            Db.In("p_ExamDate", e.ExamDate),
            Db.In("p_CreatedByUserId", e.CreatedByUserId),
            Db.In("p_CreatedDate", e.CreatedDate),
            newId);
        e.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>Publishes an exam. Procedure: USP_Tuition_PublishExam.</summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task PublishExam(int examId, CancellationToken ct) => db.ExecuteAsync("USP_Tuition_PublishExam", ct, Db.In("p_ExamId", examId));

    /// <summary>
    /// True when the exam has a paper for this subject, or (subject null) any paper at all.
    /// Procedure: USP_Tuition_ExamHasPaper.
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> ExamHasPaper(int examId, int? subjectId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync("USP_Tuition_ExamHasPaper", ct, Db.In("p_ExamId", examId), Db.In("p_SubjectId", subjectId)));

    /// <summary>
    /// One exam paper: its maximum marks and the exam's class.
    /// Procedure: USP_Tuition_GetExamPaper.
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The paper, or null when the exam has no paper for that subject.</returns>
    public Task<ExamPaperResponse?> GetExamPaper(int examId, int subjectId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetExamPaper", r => new ExamPaperResponse(r.Dec("MaximumMarks"), r.Int("ClassRoomId")),
            ct, Db.In("p_ExamId", examId), Db.In("p_SubjectId", subjectId));

    /// <summary>
    /// Adds a subject paper to an exam.
    /// Procedure: USP_Tuition_InsertExamPaper.
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="maximumMarks">The paper's maximum marks.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The new paper's id.</returns>
    public async Task<int> InsertExamPaper(int examId, int subjectId, decimal maximumMarks, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_InsertExamPaper",
            ct,
            Db.In("p_ExamId", examId),
            Db.In("p_SubjectId", subjectId),
            Db.In("p_MaximumMarks", maximumMarks),
            newId);
        return Convert.ToInt32(newId.Value);
    }

    /// <summary>
    /// Saves a student's marks for one paper: inserts them, or overwrites the existing marks.
    /// Procedure: USP_Tuition_SaveStudentMark.
    /// </summary>
    /// <param name="examId">The exam id.</param>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="marks">The marks.</param>
    /// <param name="remarks">Optional remarks.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The mark's id.</returns>
    public async Task<int> SaveStudentMark(int examId, int studentId, int subjectId, decimal marks, string? remarks, CancellationToken ct)
    {
        var markId = Db.Out("p_MarkId", MySqlDbType.Int32);
        await db.ExecuteAsync(
            "USP_Tuition_SaveStudentMark",
            ct,
            Db.In("p_ExamId", examId),
            Db.In("p_StudentId", studentId),
            Db.In("p_SubjectId", subjectId),
            Db.In("p_Marks", marks),
            Db.In("p_Remarks", remarks),
            markId);
        return Convert.ToInt32(markId.Value);
    }

    /// <summary>
    /// A student's marks in published exams.
    /// Procedure: USP_Tuition_ListStudentPublishedResults.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentResultResponse>> ListStudentPublishedResults(int studentId, CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListStudentPublishedResults", r => new StudentResultResponse(
            r.Str("Exam"), r.Date("ExamDate"), r.Dec("Marks"), r.NullableStr("Remarks"), r.Str("Subject"), r.Dec("MaximumMarks")),
            ct, Db.In("p_StudentId", studentId));
}
