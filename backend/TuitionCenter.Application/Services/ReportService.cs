using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed record CsvReport(string FileName, string Content);

public sealed class ReportService(
    IRepository<Student> students,
    IRepository<FeePayment> payments,
    IRepository<ClassRoom> classes,
    IRepository<AppUser> users,
    IRepository<AttendanceRecord> attendance,
    IRepository<Exam> exams,
    IRepository<ExamSubject> examSubjects,
    IRepository<StudentMark> marks,
    IRepository<Subject> subjects)
{
    public async Task<object> Summary(CancellationToken ct)
    {
        var byClass = await classes.Query.AsNoTracking().Where(c => c.IsActive)
            .OrderBy(c => c.Name).ThenBy(c => c.Section)
            .Select(c => new { c.Name, c.Section, enrolled = students.Query.Count(s => s.ClassRoomId == c.Id && s.Status == "Active") })
            .ToListAsync(ct);
        var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var monthTotal = await payments.Query.Where(p => p.PaidAt >= monthStart).SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        return new { activeStudents = await students.Query.CountAsync(s => s.Status == "Active", ct), activeClasses = byClass.Count, collectionsThisMonth = monthTotal, enrollmentByClass = byClass };
    }

    public async Task<CsvReport> StudentRoster(CancellationToken ct)
    {
        var rows = await students.Query.AsNoTracking().Where(s => s.Status == "Active")
            .OrderBy(s => s.ClassRoom.Name).ThenBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
            .Select(s => new { s.AdmissionNumber, s.User.FirstName, s.User.LastName, s.User.Email, s.ClassRoom.Name, s.ClassRoom.Section, s.ParentName, s.ParentPhone, s.ParentEmail })
            .ToListAsync(ct);
        var lines = new List<string> { "Admission Number,First Name,Last Name,Student Email,Class,Section,Parent,Parent Phone,Parent Email" };
        lines.AddRange(rows.Select(s => string.Join(',', new[] { s.AdmissionNumber, s.FirstName, s.LastName, s.Email, s.Name, s.Section, s.ParentName ?? "", s.ParentPhone ?? "", s.ParentEmail ?? "" }.Select(Escape))));
        return new CsvReport("students.csv", string.Join("\r\n", lines));
    }

    public async Task<CsvReport> FeePayments(CancellationToken ct)
    {
        var rows = await payments.Query.AsNoTracking().OrderByDescending(p => p.PaidAt)
            .Select(p => new { p.ReceiptNumber, p.Student.AdmissionNumber, p.Student.User.FirstName, p.Student.User.LastName, p.Amount, p.Month, p.Method, p.PaidAt })
            .ToListAsync(ct);
        var lines = new List<string> { "Receipt,Admission Number,First Name,Last Name,Amount,Month,Method,Paid At UTC" };
        lines.AddRange(rows.Select(p => string.Join(',', new[] { p.ReceiptNumber, p.AdmissionNumber, p.FirstName, p.LastName, p.Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), p.Month, p.Method, p.PaidAt.ToString("O") }.Select(Escape))));
        return new CsvReport("fee-payments.csv", string.Join("\r\n", lines));
    }

    public async Task<CsvReport> TeacherRoster(CancellationToken ct)
    {
        var rows = await users.Query.AsNoTracking().Where(u => u.Role == "Teacher").OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Select(u => new { u.EmployeeNumber, u.FirstName, u.LastName, u.Email, u.Phone, u.Specialization, u.IsActive }).ToListAsync(ct);
        var lines = new List<string> { "Employee Number,First Name,Last Name,Email,Phone,Specialization,Active" };
        lines.AddRange(rows.Select(x => string.Join(',', new[] { x.EmployeeNumber ?? "", x.FirstName, x.LastName, x.Email, x.Phone ?? "", x.Specialization ?? "", x.IsActive ? "Yes" : "No" }.Select(Escape))));
        return new CsvReport("teachers.csv", string.Join("\r\n", lines));
    }

    public async Task<CsvReport> AttendanceReport(CancellationToken ct)
    {
        var rows = await attendance.Query.AsNoTracking()
            .Join(students.Query, a => a.StudentId, s => s.Id, (a, s) => new { a, s })
            .Join(users.Query, x => x.s.UserId, u => u.Id, (x, u) => new { x.a, x.s, u })
            .Join(classes.Query, x => x.s.ClassRoomId, c => c.Id, (x, c) => new { x.a.Date, x.a.Status, x.s.AdmissionNumber, x.u.FirstName, x.u.LastName, Class = c.Name, c.Section })
            .OrderBy(x => x.Date).ThenBy(x => x.Class).ThenBy(x => x.LastName).ToListAsync(ct);
        var lines = new List<string> { "Date,Admission Number,Student,Class,Section,Status" };
        lines.AddRange(rows.Select(x => string.Join(',', new[] { x.Date.ToString("yyyy-MM-dd"), x.AdmissionNumber, $"{x.FirstName} {x.LastName}", x.Class, x.Section, x.Status }.Select(Escape))));
        return new CsvReport("attendance-report.csv", string.Join("\r\n", lines));
    }

    public async Task<CsvReport> ExaminationReport(CancellationToken ct)
    {
        var rows = await marks.Query.AsNoTracking().Join(exams.Query, m => m.ExamId, e => e.Id, (m, e) => new { m, e })
            .Join(examSubjects.Query, x => new { x.m.ExamId, x.m.SubjectId }, es => new { es.ExamId, es.SubjectId }, (x, es) => new { x.m, x.e, es.MaximumMarks })
            .Join(students.Query, x => x.m.StudentId, s => s.Id, (x, s) => new { x.m, x.e, x.MaximumMarks, s })
            .Join(users.Query, x => x.s.UserId, u => u.Id, (x, u) => new { x.m, x.e, x.MaximumMarks, x.s.AdmissionNumber, u.FirstName, u.LastName })
            .Join(subjects.Query, x => x.m.SubjectId, s => s.Id, (x, s) => new { x.m, x.e, x.MaximumMarks, x.AdmissionNumber, x.FirstName, x.LastName, Subject = s.Name })
            .OrderBy(x => x.e.Name).ThenBy(x => x.AdmissionNumber).ThenBy(x => x.Subject).ToListAsync(ct);
        var lines = new List<string> { "Exam,Date,Admission Number,Student,Subject,Obtained Marks,Maximum Marks,Remarks" };
        lines.AddRange(rows.Select(x => string.Join(',', new[] { x.e.Name, x.e.ExamDate.ToString("yyyy-MM-dd"), x.AdmissionNumber, $"{x.FirstName} {x.LastName}", x.Subject, x.m.Marks.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), x.MaximumMarks.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), x.m.Remarks ?? "" }.Select(Escape))));
        return new CsvReport("examination-report.csv", string.Join("\r\n", lines));
    }

    public async Task<CsvReport> ClassPerformanceReport(CancellationToken ct)
    {
        var results = await marks.Query.AsNoTracking().Join(exams.Query.Where(e => e.IsPublished), m => m.ExamId, e => e.Id, (m, e) => new { m.Marks, m.StudentId, m.ExamId, m.SubjectId, e.ClassRoomId })
            .Join(examSubjects.Query, x => new { x.ExamId, x.SubjectId }, es => new { es.ExamId, es.SubjectId }, (x, es) => new { x.ClassRoomId, x.StudentId, x.Marks, es.MaximumMarks })
            .ToListAsync(ct);
        var classRows = await classes.Query.AsNoTracking().Where(c => c.IsActive).Select(c => new { c.Id, c.Name, c.Section }).ToListAsync(ct);
        var lines = new List<string> { "Class,Section,Student Count,Average Percentage" };
        foreach (var classroom in classRows)
        {
            var classResults = results.Where(x => x.ClassRoomId == classroom.Id && x.MaximumMarks > 0).ToList();
            var byStudent = classResults.GroupBy(x => x.StudentId).Select(g => g.Sum(x => x.Marks) / g.Sum(x => x.MaximumMarks) * 100m).ToList();
            var average = byStudent.Count == 0 ? 0m : byStudent.Average();
            lines.Add(string.Join(',', new[] { classroom.Name, classroom.Section, byStudent.Count.ToString(), average.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) }.Select(Escape)));
        }
        return new CsvReport("class-performance.csv", string.Join("\r\n", lines));
    }

    private static string Escape(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
