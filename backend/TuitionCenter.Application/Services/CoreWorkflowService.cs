using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class CoreWorkflowService(
    IRepository<ClassRoom> classes,
    IRepository<Subject> subjects,
    IRepository<ClassSubject> classSubjects,
    IRepository<Student> students,
    IRepository<AppUser> users,
    IRepository<TeacherAssignment> assignments,
    IRepository<AttendanceRecord> attendance,
    IRepository<FeePayment> payments,
    IRepository<StudentFee> studentFees,
    IRepository<Announcement> announcements,
    IRepository<Notification> notifications)
{
    public async Task<ServiceResult> ClassSubjects(int classId, CancellationToken ct)
    {
        if (!await classes.Query.AnyAsync(c => c.Id == classId && c.IsActive, ct)) return ApiReply.Create(404, "Class not found", success: false);
        var rows = await classSubjects.Query.Where(link => link.ClassRoomId == classId)
            .Join(subjects.Query.Where(s => s.IsActive), link => link.SubjectId, subject => subject.Id, (link, subject) => new { subject.Id, subject.Name })
            .OrderBy(x => x.Name).ToListAsync(ct);
        return ApiReply.Create(200, "Class subjects loaded", rows);
    }

    public async Task<ServiceResult> AddClassSubject(int classId, SubjectRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return ApiReply.Create(400, "Enter a subject name of up to 100 characters", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == classId && c.IsActive, ct)) return ApiReply.Create(404, "Class not found", success: false);
        var subject = await subjects.Query.FirstOrDefaultAsync(s => s.Name.ToLower() == name.ToLower(), ct);
        if (subject is null) { subject = new Subject { Name = name }; subjects.Add(subject); await subjects.SaveChangesAsync(ct); }
        if (await classSubjects.Query.AnyAsync(x => x.ClassRoomId == classId && x.SubjectId == subject.Id, ct)) return ApiReply.Create(409, "This subject is already assigned to the class", success: false);
        classSubjects.Add(new ClassSubject { ClassRoomId = classId, SubjectId = subject.Id });
        await classSubjects.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Subject added to class", new { subject.Id, subject.Name });
    }

    public async Task<ServiceResult> ListStudents(int? page, int? pageSize, string? search, int? classId, CancellationToken ct)
    {
        var query = students.Query.AsNoTracking().Where(s => s.Status == "Active");
        if (classId.HasValue) query = query.Where(s => s.ClassRoomId == classId.Value);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(s => s.User.FirstName.Contains(search) || s.User.LastName.Contains(search) || s.AdmissionNumber.Contains(search));
        var total = await query.CountAsync(ct); var currentPage = Math.Max(page ?? 1, 1); var size = Math.Clamp(pageSize ?? 20, 1, 100);
        var rows = await query.OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName).Skip((currentPage - 1) * size).Take(size)
            .Select(s => new { s.Id, s.AdmissionNumber, s.ClassRoomId, s.User.FirstName, s.User.LastName, s.User.Email, className = s.ClassRoom.Name, s.ClassRoom.Section, s.ParentName, s.ParentPhone, s.Status })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Students loaded", new { items = rows, total, page = currentPage, pageSize = size });
    }

    public async Task<ServiceResult> ListTeacherStudents(int teacherId, int? page, int? pageSize, string? search, CancellationToken ct)
    {
        var classIds = assignments.Query.Where(a => a.TeacherUserId == teacherId).Select(a => a.ClassRoomId).Distinct();
        var query = students.Query.AsNoTracking().Where(s => classIds.Contains(s.ClassRoomId) && s.Status == "Active");
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(s => s.User.FirstName.Contains(search) || s.User.LastName.Contains(search) || s.AdmissionNumber.Contains(search));
        var total = await query.CountAsync(ct); var currentPage = Math.Max(page ?? 1, 1); var size = Math.Clamp(pageSize ?? 20, 1, 100);
        var rows = await query.OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName).Skip((currentPage - 1) * size).Take(size)
            .Select(s => new { s.Id, s.AdmissionNumber, s.User.FirstName, s.User.LastName, className = s.ClassRoom.Name, s.ClassRoom.Section })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Assigned students loaded", new { items = rows, total, page = currentPage, pageSize = size });
    }

    public async Task<ServiceResult> AttendanceForStudent(int userId, string? month, CancellationToken ct)
    {
        var student = await students.Query.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId, ct);
        if (student is null) return ApiReply.Create(404, "Student record not found", success: false);
        var query = attendance.Query.AsNoTracking().Where(a => a.StudentId == student.Id);
        if (!string.IsNullOrWhiteSpace(month))
        {
            if (!CentreClock.TryParseMonth(month, out var first)) return ApiReply.Create(400, "Use a month in the form yyyy-MM", success: false);
            var last = first.AddMonths(1).AddDays(-1);
            query = query.Where(a => a.Date >= first && a.Date <= last);
        }
        var rows = await query.OrderByDescending(a => a.Date).Take(120).Select(a => new { a.Date, a.Status }).ToListAsync(ct);
        var present = rows.Count(a => a.Status is "Present" or "Late");
        var percentage = rows.Count == 0 ? 0 : Math.Round(100d * present / rows.Count, 1);
        return ApiReply.Create(200, "Attendance loaded", new { records = rows, total = rows.Count, present, late = rows.Count(a => a.Status == "Late"), absent = rows.Count(a => a.Status == "Absent"), leave = rows.Count(a => a.Status == "Leave"), percentage, low = rows.Count > 0 && percentage < CentreClock.LowAttendancePercent, lowThreshold = CentreClock.LowAttendancePercent, month });
    }

    public async Task<ServiceResult> MarkAttendance(int userId, string role, AttendanceInput request, CancellationToken ct)
    {
        if (!AttendanceService.Statuses.Contains(request.Status)) return ApiReply.Create(400, "Use Present, Late, Absent or Leave", success: false);
        var dateRule = AttendanceService.DateRule(role, request.Date);
        if (dateRule is not null) return ApiReply.Create(400, dateRule, success: false);
        var student = await students.Query.SingleOrDefaultAsync(s => s.Id == request.StudentId && s.Status == "Active", ct);
        if (student is null) return ApiReply.Create(404, "Active student not found", success: false);
        if (request.Date < student.AdmissionDate) return ApiReply.Create(400, "Attendance cannot be recorded before the student's admission date", success: false);
        if (role == "Teacher" && !await assignments.Query.AnyAsync(a => a.TeacherUserId == userId && a.ClassRoomId == student.ClassRoomId, ct)) return ApiReply.Create(403, "You are not assigned to this student's class", success: false);
        var record = await attendance.Query.SingleOrDefaultAsync(a => a.StudentId == request.StudentId && a.Date == request.Date, ct);
        var priorStatus = record?.Status;
        if (record is null) { record = new AttendanceRecord { StudentId = request.StudentId, Date = request.Date }; attendance.Add(record); }
        record.Status = request.Status; record.MarkedByUserId = userId; await attendance.SaveChangesAsync(ct);
        if ((request.Status is "Absent" or "Leave") && priorStatus != request.Status)
        {
            notifications.Add(new Notification { RecipientUserId = student.UserId, Type = "AttendanceAlert", Title = $"Attendance marked {request.Status.ToLowerInvariant()}", Message = $"Your attendance for {request.Date:dd MMM yyyy} was marked {request.Status.ToLowerInvariant()}.", Link = "/student/attendance" });
            await notifications.SaveChangesAsync(ct);
        }
        return ApiReply.Create(200, "Attendance saved", new { record.Id, record.StudentId, record.Date, record.Status });
    }

    public async Task<ServiceResult> StudentPayments(int userId, CancellationToken ct)
    {
        var rows = await payments.Query.AsNoTracking().Where(p => p.Student.UserId == userId).OrderByDescending(p => p.PaidAt)
            .Select(p => new { p.Amount, p.Month, p.Method, p.ReceiptNumber, p.PaidAt }).ToListAsync(ct);
        return ApiReply.Create(200, "Payments loaded", new { payments = rows, totalPaid = rows.Sum(x => x.Amount) });
    }

    public async Task<ServiceResult> RecordPayment(PaymentInput request, CancellationToken ct)
    {
        if (request.Amount <= 0 || request.Amount > 1_000_000 || string.IsNullOrWhiteSpace(request.Month) || request.Month.Length > 40 || request.Method is not ("Cash" or "Bank transfer" or "UPI" or "Online Payment" or "Card")) return ApiReply.Create(400, "Enter a valid amount, month, and payment method", success: false);
        if (!await students.Query.AnyAsync(s => s.Id == request.StudentId && s.Status == "Active", ct)) return ApiReply.Create(404, "Active student not found", success: false);
        StudentFee? invoice = null;
        if (request.StudentFeeId.HasValue)
        {
            invoice = await studentFees.Query.SingleOrDefaultAsync(f => f.Id == request.StudentFeeId.Value, ct);
            if (invoice is null) return ApiReply.Create(404, "Fee invoice not found", success: false);
            if (invoice.StudentId != request.StudentId) return ApiReply.Create(400, "This invoice does not belong to the selected student", success: false);
            var alreadyPaid = await payments.Query.Where(p => p.StudentFeeId == invoice.Id).SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
            if (request.Amount > invoice.AmountDue - alreadyPaid) return ApiReply.Create(400, "Payment exceeds the invoice balance", success: false);
            invoice.Version++;
            invoice.Status = alreadyPaid + request.Amount >= invoice.AmountDue ? "Paid" : "Partial";
        }
        var payment = new FeePayment { StudentId = request.StudentId, StudentFeeId = invoice?.Id, Amount = request.Amount, Month = request.Month.Trim(), Method = request.Method };
        payments.Add(payment); await payments.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Payment recorded", new { payment.Id, payment.Amount, payment.Month, payment.Method, payment.ReceiptNumber, payment.PaidAt });
    }

    public async Task<ServiceResult> ListAnnouncements(int userId, string role, CancellationToken ct)
    {
        var query = announcements.Query.AsNoTracking().Where(a => a.ExpiryDate == null || a.ExpiryDate >= DateTime.UtcNow);
        if (role == "Student") { var id = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct); query = query.Where(a => a.ClassRoomId == null || a.ClassRoomId == id); }
        if (role == "Teacher") { var ids = assignments.Query.Where(a => a.TeacherUserId == userId).Select(a => a.ClassRoomId).Distinct(); query = query.Where(a => a.ClassRoomId == null || ids.Contains(a.ClassRoomId.Value)); }
        var rows = await query.OrderByDescending(a => a.CreatedDate).Select(a => new { a.Id, a.Title, a.Message, a.ClassRoomId, a.CreatedDate, a.ExpiryDate }).ToListAsync(ct);
        return ApiReply.Create(200, "Announcements loaded", rows);
    }

    public async Task<ServiceResult> PublishAnnouncement(int userId, string role, AnnouncementInput request, CancellationToken ct)
    {
        var title = request.Title?.Trim(); var message = request.Message?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 160 || string.IsNullOrWhiteSpace(message) || message.Length > 5000 || request.ExpiryDate < DateTime.UtcNow) return ApiReply.Create(400, "Enter a title, message, and valid expiry date", success: false);
        if (request.ClassRoomId.HasValue && !await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        if (role == "Teacher" && (!request.ClassRoomId.HasValue || !await assignments.Query.AnyAsync(a => a.TeacherUserId == userId && a.ClassRoomId == request.ClassRoomId, ct))) return ApiReply.Create(403, "Teachers can only announce to their assigned classes", success: false);
        var item = new Announcement { Title = title, Message = message, ClassRoomId = request.ClassRoomId, ExpiryDate = request.ExpiryDate, CreatedByUserId = userId };
        announcements.Add(item); await announcements.SaveChangesAsync(ct);
        var recipientIds = request.ClassRoomId.HasValue
            ? await students.Query.Where(s => s.Status == "Active" && s.ClassRoomId == request.ClassRoomId.Value).Select(s => s.UserId)
                .Concat(assignments.Query.Where(a => a.ClassRoomId == request.ClassRoomId.Value).Select(a => a.TeacherUserId)).Distinct().ToListAsync(ct)
            : await users.Query.Where(u => u.IsActive && (u.Role == "Student" || u.Role == "Teacher")).Select(u => u.Id).ToListAsync(ct);
        var recipients = await users.Query.Where(u => recipientIds.Contains(u.Id)).Select(u => new { u.Id, u.Role }).ToListAsync(ct);
        foreach (var recipient in recipients)
            notifications.Add(new Notification { RecipientUserId = recipient.Id, Type = "Announcement", Title = item.Title, Message = item.Message, Link = "/" + recipient.Role.ToLowerInvariant() + "/announcements" });
        if (recipientIds.Count > 0) await notifications.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Announcement published", new { item.Id, item.Title, item.Message, item.ClassRoomId, item.CreatedDate, item.ExpiryDate });
    }

    public async Task<ServiceResult> Dashboard(int userId, string role, CancellationToken ct)
    {
        if (role == "Admin")
        {
            var totalStudents = await students.Query.CountAsync(s => s.Status == "Active", ct); var totalTeachers = await users.Query.CountAsync(u => u.Role == "Teacher" && u.IsActive, ct); var totalClasses = await classes.Query.CountAsync(c => c.IsActive, ct);
            var collection = await payments.Query.Where(p => p.PaidAt >= DateTime.UtcNow.AddDays(-30)).SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
            return ApiReply.Create(200, "Dashboard loaded", new { students = totalStudents, teachers = totalTeachers, classes = totalClasses, monthlyCollection = collection });
        }
        if (role == "Student")
        {
            var sid = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.Id).SingleOrDefaultAsync(ct); if (sid is null) return ApiReply.Create(404, "Student record not found", success: false);
            var rows = await attendance.Query.Where(a => a.StudentId == sid).Select(a => a.Status).ToListAsync(ct); var paid = await payments.Query.Where(p => p.StudentId == sid).SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
            return ApiReply.Create(200, "Dashboard loaded", new { attendancePercent = rows.Count == 0 ? 0 : Math.Round(100d * rows.Count(s => s is "Present" or "Late") / rows.Count, 1), attendanceRecords = rows.Count, feesPaid = paid });
        }
        var classIds = assignments.Query.Where(a => a.TeacherUserId == userId).Select(a => a.ClassRoomId).Distinct();
        return ApiReply.Create(200, "Dashboard loaded", new { assignedClasses = await classIds.CountAsync(ct), assignedStudents = await students.Query.CountAsync(s => classIds.Contains(s.ClassRoomId) && s.Status == "Active", ct) });
    }
}
