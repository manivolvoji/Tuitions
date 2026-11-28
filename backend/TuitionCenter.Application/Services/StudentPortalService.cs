using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class StudentPortalService(
    IRepository<Student> students,
    IRepository<AppUser> users,
    IRepository<Subject> subjects,
    IRepository<ClassSubject> classSubjects,
    IRepository<TimetableEntry> timetable,
    IRepository<Homework> homework,
    IRepository<HomeworkSubmission> submissions,
    IRepository<Exam> exams,
    IRepository<ExamSubject> examSubjects,
    IRepository<StudentMark> marks,
    IRepository<FeeStructure> feeStructures,
    IRepository<FeePayment> payments,
    IRepository<StudentFee> studentFees)
{
    public async Task<ServiceResult> Profile(int userId, CancellationToken ct)
    {
        var data = await students.Query.AsNoTracking().Where(s => s.UserId == userId)
            .Select(s => new { s.Id, s.AdmissionNumber, s.AdmissionDate, s.Status, s.ParentName, s.ParentPhone, s.ParentEmail, s.ProfileImage,
                s.ClassRoom.Name, s.ClassRoom.Section, s.ClassRoom.AcademicYear,
                s.User.FirstName, s.User.LastName, s.User.Email, s.User.Phone, s.User.Address, s.User.Gender, s.User.DateOfBirth })
            .SingleOrDefaultAsync(ct);
        return data is null ? ApiReply.Create(404, "Student record not found", success: false) : ApiReply.Create(200, "Profile loaded", data);
    }

    public async Task<ServiceResult> UpdateProfile(int userId, StudentProfileUpdateRequest request, CancellationToken ct)
    {
        var student = await students.Query.SingleOrDefaultAsync(s => s.UserId == userId, ct);
        var user = await users.Query.SingleOrDefaultAsync(u => u.Id == userId && u.Role == "Student", ct);
        if (student is null || user is null) return ApiReply.Create(404, "Student record not found", success: false);
        user.Phone = request.Phone?.Trim(); user.Address = request.Address?.Trim(); user.Gender = request.Gender?.Trim(); user.DateOfBirth = request.DateOfBirth; user.UpdatedDate = DateTime.UtcNow;
        student.ParentName = request.ParentName?.Trim(); student.ParentPhone = request.ParentPhone?.Trim(); student.ParentEmail = request.ParentEmail?.Trim(); student.UpdatedDate = DateTime.UtcNow;
        await students.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Profile updated");
    }

    public async Task<ServiceResult> Subjects(int userId, CancellationToken ct)
    {
        var classId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);
        if (classId is null) return ApiReply.Create(404, "Student record not found", success: false);
        var data = await classSubjects.Query.Where(link => link.ClassRoomId == classId)
            .Join(subjects.Query.Where(x => x.IsActive), link => link.SubjectId, subject => subject.Id, (link, subject) => new { subject.Id, subject.Name })
            .OrderBy(x => x.Name).ToListAsync(ct);
        return ApiReply.Create(200, "Subjects loaded", data);
    }

    public async Task<ServiceResult> Timetable(int userId, CancellationToken ct)
    {
        var classId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);
        if (classId is null) return ApiReply.Create(404, "Student record not found", success: false);
        var data = await timetable.Query.AsNoTracking().Where(t => t.ClassRoomId == classId)
            .Join(subjects.Query, t => t.SubjectId, s => s.Id, (t, s) => new { t.Id, t.ClassRoomId, Subject = s.Name, t.TeacherUserId, t.DayOfWeek, t.StartTime, t.EndTime, t.Room, t.PeriodNumber })
            .Join(users.Query, x => x.TeacherUserId, u => u.Id, (x, u) => new { x.Id, x.ClassRoomId, x.Subject, Teacher = u.FirstName + " " + u.LastName, x.DayOfWeek, x.StartTime, x.EndTime, x.Room, x.PeriodNumber })
            .OrderBy(x => x.DayOfWeek).ThenBy(x => x.StartTime).ToListAsync(ct);
        return ApiReply.Create(200, "Timetable loaded", data);
    }

    public async Task<ServiceResult> HomeworkList(int userId, CancellationToken ct)
    {
        var classId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);
        if (classId is null) return ApiReply.Create(404, "Student record not found", success: false);
        var studentId = await students.Query.Where(s => s.UserId == userId).Select(s => s.Id).SingleAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var data = await homework.Query.AsNoTracking().Where(h => h.ClassRoomId == classId)
            .Join(subjects.Query, h => h.SubjectId, s => s.Id, (h, s) => new { h.Id, h.Title, h.Description, h.DueDate, h.AttachmentUrl, Subject = s.Name, h.CreatedDate })
            .OrderBy(x => x.DueDate)
            .Select(x => new { x.Id, x.Title, x.Description, x.DueDate, x.AttachmentUrl, x.Subject, x.CreatedDate,
                submission = submissions.Query.Where(sub => sub.HomeworkId == x.Id && sub.StudentId == studentId).Select(sub => new { sub.Id, sub.SubmittedAt, sub.Status, sub.Remarks, sub.AttachmentUrl, sub.Marks, sub.Feedback }).FirstOrDefault(),
                status = submissions.Query.Any(sub => sub.HomeworkId == x.Id && sub.StudentId == studentId) ? "Submitted" : x.DueDate < today ? "Overdue" : "Pending" })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Assignments loaded", data);
    }

    public async Task<ServiceResult> SubmitHomework(int userId, int homeworkId, HomeworkSubmissionRequest request, CancellationToken ct)
    {
        var student = await students.Query.SingleOrDefaultAsync(s => s.UserId == userId, ct);
        if (student is null) return ApiReply.Create(404, "Student record not found", success: false);
        var task = await homework.Query.SingleOrDefaultAsync(h => h.Id == homeworkId && h.ClassRoomId == student.ClassRoomId, ct);
        if (task is null) return ApiReply.Create(404, "Assignment not found for your class", success: false);
        var existing = await submissions.Query.SingleOrDefaultAsync(s => s.HomeworkId == homeworkId && s.StudentId == student.Id, ct);
        if (existing?.Status == "Evaluated") return ApiReply.Create(409, "This assignment has already been evaluated", success: false);
        if (string.IsNullOrWhiteSpace(request.AttachmentUrl) && string.IsNullOrWhiteSpace(request.Remarks)) return ApiReply.Create(400, "Add an answer or an attachment before submitting", success: false);
        if (existing is null) { existing = new HomeworkSubmission { HomeworkId = homeworkId, StudentId = student.Id }; submissions.Add(existing); }
        existing.AttachmentUrl = request.AttachmentUrl?.Trim(); existing.Remarks = request.Remarks?.Trim(); existing.SubmittedAt = DateTime.UtcNow; existing.Status = "Submitted";
        await submissions.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Assignment submitted", new { existing.Id, existing.Status, existing.SubmittedAt });
    }

    public async Task<ServiceResult> ValidateHomeworkForSubmission(int userId, int homeworkId, CancellationToken ct)
    {
        var student = await students.Query.SingleOrDefaultAsync(s => s.UserId == userId && s.Status == "Active", ct);
        if (student is null) return ApiReply.Create(404, "Student record not found", success: false);
        var task = await homework.Query.SingleOrDefaultAsync(h => h.Id == homeworkId && h.ClassRoomId == student.ClassRoomId, ct);
        if (task is null) return ApiReply.Create(404, "Assignment not found for your class", success: false);
        var existing = await submissions.Query.SingleOrDefaultAsync(s => s.HomeworkId == homeworkId && s.StudentId == student.Id, ct);
        return existing?.Status == "Evaluated"
            ? ApiReply.Create(409, "This assignment has already been evaluated", success: false)
            : ApiReply.Create(200, "Assignment is available for submission");
    }

    public async Task<ServiceResult> Results(int userId, CancellationToken ct)
    {
        var studentId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.Id).SingleOrDefaultAsync(ct);
        if (studentId is null) return ApiReply.Create(404, "Student record not found", success: false);
        var rows = await marks.Query.AsNoTracking().Where(m => m.StudentId == studentId)
            .Join(exams.Query.Where(e => e.IsPublished), m => m.ExamId, e => e.Id, (m, e) => new { m.ExamId, m.SubjectId, m.Marks, m.Remarks, Exam = e.Name, e.ExamDate })
            .Join(examSubjects.Query, x => new { x.ExamId, x.SubjectId }, es => new { es.ExamId, es.SubjectId }, (x, es) => new { x, es })
            .Join(subjects.Query, x => x.x.SubjectId, s => s.Id, (x, s) => new { x.x.Exam, x.x.ExamDate, x.x.Marks, x.x.Remarks, Subject = s.Name, x.es.MaximumMarks })
            .ToListAsync(ct);
        var data = rows.Select(x => { var percentage = x.MaximumMarks == 0 ? 0 : Math.Round((double)(x.Marks * 100m / x.MaximumMarks), 1); var grade = percentage >= 90 ? "A+" : percentage >= 80 ? "A" : percentage >= 70 ? "B" : percentage >= 60 ? "C" : percentage >= 50 ? "D" : "F"; return new { x.Exam, x.ExamDate, x.Subject, x.Marks, x.MaximumMarks, x.Remarks, percentage, grade }; }).ToList();
        return ApiReply.Create(200, "Published results loaded", data);
    }

    public async Task<ServiceResult> Fees(int userId, CancellationToken ct)
    {
        var classId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);
        var studentId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.Id).SingleOrDefaultAsync(ct);
        if (classId is null || studentId is null) return ApiReply.Create(404, "Student record not found", success: false);
        var structures = await feeStructures.Query.AsNoTracking().Where(f => f.ClassRoomId == classId && f.IsActive).Select(f => new { f.Name, f.Amount, f.Frequency, f.DueDate }).ToListAsync(ct);
        var history = await payments.Query.AsNoTracking().Where(p => p.StudentId == studentId).OrderByDescending(p => p.PaidAt).Select(p => new { p.Amount, p.Month, p.Method, p.ReceiptNumber, p.PaidAt, p.StudentFeeId }).ToListAsync(ct);
        var invoiceRows = await studentFees.Query.AsNoTracking().Where(i => i.StudentId == studentId)
            .Join(feeStructures.Query, i => i.FeeStructureId, f => f.Id, (i, f) => new { i.Id, i.InvoiceNumber, i.BillingPeriod, FeeName = f.Name, i.AmountDue, i.DueDate, i.Status })
            .Select(i => new { i.Id, i.InvoiceNumber, i.BillingPeriod, i.FeeName, i.AmountDue, i.DueDate, i.Status,
                Paid = payments.Query.Where(p => p.StudentFeeId == i.Id).Sum(p => (decimal?)p.Amount) ?? 0m })
            .OrderBy(i => i.DueDate).ToListAsync(ct);
        var totalDue = invoiceRows.Count > 0 ? invoiceRows.Sum(i => i.AmountDue) : structures.Sum(x => x.Amount);
        var totalPaid = history.Sum(x => x.Amount);
        var pending = invoiceRows.Count > 0 ? invoiceRows.Sum(i => Math.Max(0m, i.AmountDue - i.Paid)) : Math.Max(0m, totalDue - totalPaid);
        return ApiReply.Create(200, "Fee summary loaded", new { structures, invoices = invoiceRows.Select(i => new { i.InvoiceNumber, i.BillingPeriod, i.FeeName, i.AmountDue, i.DueDate, i.Status, i.Paid, balance = Math.Max(0m, i.AmountDue - i.Paid) }), payments = history, totalDue, totalPaid, pending });
    }
}
