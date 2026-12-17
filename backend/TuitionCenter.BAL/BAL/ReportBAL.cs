using TuitionCenter.BAL.Common;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>Admin reports: a summary for the reports screen and CSV downloads.</summary>
public sealed class ReportBAL(ReportDAL reportDal, ClassDAL classDal, StudentDAL studentDal, FeeDAL feeDal)
{
    /// <summary>
    /// Active students and classes, this calendar month's collections, and enrolment per class.
    /// DAL: ReportDAL.ListEnrollmentByClass, StudentDAL.CountActiveStudents, FeeDAL.SumPaidSince.
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Summary(CancellationToken ct)
    {
        var byClass = await reportDal.ListEnrollmentByClass(ct);
        return ApiReply.Create(200, "Report summary loaded", new
        {
            activeStudents = await studentDal.CountActiveStudents(null, null, ct),
            activeClasses = byClass.Count,
            collectionsThisMonth = await feeDal.SumPaidSince(CentreClock.MonthStartUtc, ct),
            enrollmentByClass = byClass
        });
    }

    /// <summary>students.csv: active students with parent details. DAL: ReportDAL.ListActiveStudents (USP_Tuition_ReportActiveStudents).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The CSV file name and content.</returns>
    public async Task<CsvReport> StudentRoster(CancellationToken ct) => CsvReport.Build("students.csv",
        "Admission Number,First Name,Last Name,Student Email,Class,Section,Parent,Parent Phone,Parent Email",
        (await reportDal.ListActiveStudents(ct)).Select(s => new[]
        {
            s.AdmissionNumber, s.FirstName, s.LastName, s.Email, s.ClassName, s.Section, s.ParentName ?? "", s.ParentPhone ?? "",
            s.ParentEmail ?? ""
        }));

    /// <summary>fee-payments.csv: every payment. DAL: ReportDAL.ListPayments (USP_Tuition_ReportPayments).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The CSV file name and content.</returns>
    public async Task<CsvReport> FeePayments(CancellationToken ct) => CsvReport.Build("fee-payments.csv",
        "Receipt,Admission Number,First Name,Last Name,Amount,Month,Method,Paid At UTC",
        (await reportDal.ListPayments(ct)).Select(p => new[]
        {
            p.ReceiptNumber, p.AdmissionNumber, p.FirstName, p.LastName, CsvReport.Number(p.Amount, "0.00"), p.Month, p.Method,
            p.PaidAt.ToString("O")
        }));

    /// <summary>teachers.csv: every teacher. DAL: ReportDAL.ListTeachers (USP_Tuition_ReportTeachers).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The CSV file name and content.</returns>
    public async Task<CsvReport> TeacherRoster(CancellationToken ct) => CsvReport.Build("teachers.csv",
        "Employee Number,First Name,Last Name,Email,Phone,Specialization,Active",
        (await reportDal.ListTeachers(ct)).Select(t => new[]
        {
            t.EmployeeNumber ?? "", t.FirstName, t.LastName, t.Email, t.Phone ?? "", t.Specialization ?? "", t.IsActive ? "Yes" : "No"
        }));

    /// <summary>attendance-report.csv: every attendance record. DAL: ReportDAL.ListAttendance (USP_Tuition_ReportAttendance).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The CSV file name and content.</returns>
    public async Task<CsvReport> AttendanceReport(CancellationToken ct) => CsvReport.Build("attendance-report.csv",
        "Date,Admission Number,Student,Class,Section,Status",
        (await reportDal.ListAttendance(ct)).Select(a => new[]
        {
            a.Date.ToString("yyyy-MM-dd"), a.AdmissionNumber, $"{a.FirstName} {a.LastName}", a.ClassName, a.Section, a.Status
        }));

    /// <summary>examination-report.csv: every mark. DAL: ReportDAL.ListExamMarks (USP_Tuition_ReportExamMarks).</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The CSV file name and content.</returns>
    public async Task<CsvReport> ExaminationReport(CancellationToken ct) => CsvReport.Build("examination-report.csv",
        "Exam,Date,Admission Number,Student,Subject,Obtained Marks,Maximum Marks,Remarks",
        (await reportDal.ListExamMarks(ct)).Select(x => new[]
        {
            x.Exam, x.ExamDate.ToString("yyyy-MM-dd"), x.AdmissionNumber, $"{x.FirstName} {x.LastName}", x.Subject,
            CsvReport.Number(x.Marks, "0.##"), CsvReport.Number(x.MaximumMarks, "0.##"), x.Remarks ?? ""
        }));

    /// <summary>
    /// class-performance.csv: per active class, how many students have published marks and their average percentage
    /// (a student's percentage = total marks / total maximum marks across their papers).
    /// DAL: ReportDAL.ListPublishedMarks (USP_Tuition_ReportPublishedMarks), ClassDAL.ListActiveClassSummaries.
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The CSV file name and content.</returns>
    public async Task<CsvReport> ClassPerformanceReport(CancellationToken ct)
    {
        var marks = await reportDal.ListPublishedMarks(ct);
        var activeClasses = await classDal.ListActiveClassSummaries(null, ct);
        var rows = activeClasses.Select(classroom =>
        {
            var byStudent = marks.Where(x => x.ClassRoomId == classroom.Id && x.MaximumMarks > 0)
                .GroupBy(x => x.StudentId)
                .Select(g => g.Sum(x => x.Marks) / g.Sum(x => x.MaximumMarks) * 100m).ToList();
            var average = byStudent.Count == 0 ? 0m : byStudent.Average();
            return new[] { classroom.Name, classroom.Section, byStudent.Count.ToString(), CsvReport.Number(average, "0.0") };
        });
        return CsvReport.Build("class-performance.csv", "Class,Section,Student Count,Average Percentage", rows);
    }
}
