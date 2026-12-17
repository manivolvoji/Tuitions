using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Read-only data for the admin report summary and CSV exports.
/// Procedures: StoredProcedures/10_Reports.sql.
/// </summary>
public sealed class ReportDAL(DbHelper db)
{
    /// <summary>Active classes with their active-student count. Procedure: USP_Tuition_ReportEnrollmentByClass.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<ClassEnrollmentResponse>> ListEnrollmentByClass(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ReportEnrollmentByClass",
            r => new ClassEnrollmentResponse(r.Str("Name"), r.Str("Section"), r.Int("Enrolled")),
            ct);

    /// <summary>Active students with class and parent details. Procedure: USP_Tuition_ReportActiveStudents.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentReportResponse>> ListActiveStudents(CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ReportActiveStudents", r => new StudentReportResponse(
            r.Str("AdmissionNumber"), r.Str("FirstName"), r.Str("LastName"), r.Str("Email"), r.Str("ClassName"), r.Str("Section"),
            r.NullableStr("ParentName"), r.NullableStr("ParentPhone"), r.NullableStr("ParentEmail")), ct);

    /// <summary>Every fee payment, newest first. Procedure: USP_Tuition_ReportPayments.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<PaymentReportResponse>> ListPayments(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ReportPayments",
            r => new PaymentReportResponse(
                r.Str("ReceiptNumber"),
                r.Str("AdmissionNumber"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Dec("Amount"),
                r.Str("Month"),
                r.Str("Method"),
                r.DateTime("PaidAt")),
            ct);

    /// <summary>Every teacher. Procedure: USP_Tuition_ReportTeachers.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<TeacherReportResponse>> ListTeachers(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ReportTeachers",
            r => new TeacherReportResponse(
                r.NullableStr("EmployeeNumber"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("Email"),
                r.NullableStr("Phone"),
                r.NullableStr("Specialization"),
                r.Bool("IsActive")),
            ct);

    /// <summary>Every student attendance record. Procedure: USP_Tuition_ReportAttendance.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<AttendanceReportResponse>> ListAttendance(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ReportAttendance",
            r => new AttendanceReportResponse(
                r.Date("Date"),
                r.Str("Status"),
                r.Str("AdmissionNumber"),
                r.Str("FirstName"),
                r.Str("LastName"),
                r.Str("ClassName"),
                r.Str("Section")),
            ct);

    /// <summary>Every exam mark with paper maximum. Procedure: USP_Tuition_ReportExamMarks.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<ExamReportResponse>> ListExamMarks(CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ReportExamMarks", r => new ExamReportResponse(
            r.Str("Exam"), r.Date("ExamDate"), r.Str("AdmissionNumber"), r.Str("FirstName"), r.Str("LastName"), r.Str("Subject"),
            r.Dec("Marks"), r.Dec("MaximumMarks"), r.NullableStr("Remarks")), ct);

    /// <summary>Marks from published exams with the exam's class. Procedure: USP_Tuition_ReportPublishedMarks.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<PublishedMarkResponse>> ListPublishedMarks(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ReportPublishedMarks",
            r => new PublishedMarkResponse(r.Int("ClassRoomId"), r.Int("StudentId"), r.Dec("Marks"), r.Dec("MaximumMarks")),
            ct);
}
