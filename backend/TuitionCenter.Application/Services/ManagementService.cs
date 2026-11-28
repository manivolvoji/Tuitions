using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class TeacherManagementService(
    IRepository<AppUser> users,
    IRepository<ClassRoom> classes,
    IRepository<Subject> subjects,
    IRepository<ClassSubject> classSubjects,
    IRepository<TeacherAssignment> assignments)
{
    public async Task<ServiceResult> List(CancellationToken ct) => ApiReply.Create(200, "Teachers loaded",
        await users.Query.AsNoTracking().Where(x => x.Role == "Teacher").OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .Select(x => new { x.Id, x.FirstName, x.LastName, x.Email, x.EmployeeNumber, x.Phone, x.Gender, x.DateOfBirth, x.Address, x.Qualification, x.Specialization, x.JoiningDate, x.IsActive })
            .ToListAsync(ct));

    public async Task<ServiceResult> Create(TeacherRequest request, CancellationToken ct)
    {
        var first = request.FirstName?.Trim(); var last = request.LastName?.Trim(); var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last) || string.IsNullOrWhiteSpace(email) || !email.Contains('@') || string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 10 || request.Password.Length > 128)
            return ApiReply.Create(400, "Enter the teacher's name, a valid email, and a password between 10 and 128 characters", success: false);
        if (await users.Query.AnyAsync(x => x.Email.ToLower() == email, ct)) return ApiReply.Create(409, "Email is already registered", success: false);
        var user = new AppUser { FirstName = first, LastName = last, Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password), Role = "Teacher", Phone = request.Phone?.Trim(), Gender = request.Gender?.Trim(), DateOfBirth = request.DateOfBirth, Address = request.Address?.Trim(), Qualification = request.Qualification?.Trim(), Specialization = request.Specialization?.Trim(), JoiningDate = request.JoiningDate };
        users.Add(user); await users.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Teacher created", new { user.Id, user.FirstName, user.LastName, user.Email, user.Role, user.Phone, user.IsActive });
    }

    public async Task<ServiceResult> Update(int id, TeacherUpdateRequest request, CancellationToken ct)
    {
        var user = await users.Query.SingleOrDefaultAsync(x => x.Id == id && x.Role == "Teacher", ct);
        if (user is null) return ApiReply.Create(404, "Teacher not found", success: false);
        var first = request.FirstName?.Trim(); var last = request.LastName?.Trim(); var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last) || string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return ApiReply.Create(400, "Enter a valid name and email", success: false);
        if (await users.Query.AnyAsync(x => x.Id != id && x.Email.ToLower() == email, ct)) return ApiReply.Create(409, "Email is already registered", success: false);
        user.FirstName = first; user.LastName = last; user.Email = email; user.Phone = request.Phone?.Trim(); user.Gender = request.Gender?.Trim(); user.DateOfBirth = request.DateOfBirth; user.Address = request.Address?.Trim(); user.Qualification = request.Qualification?.Trim(); user.Specialization = request.Specialization?.Trim(); user.JoiningDate = request.JoiningDate; user.UpdatedDate = DateTime.UtcNow;
        await users.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Teacher updated", new { user.Id, user.FirstName, user.LastName, user.Email, user.Phone, user.IsActive });
    }

    public async Task<ServiceResult> SetActive(int id, bool active, CancellationToken ct)
    {
        var user = await users.Query.SingleOrDefaultAsync(x => x.Id == id && x.Role == "Teacher", ct);
        if (user is null) return ApiReply.Create(404, "Teacher not found", success: false);
        user.IsActive = active; user.UpdatedDate = DateTime.UtcNow; await users.SaveChangesAsync(ct);
        return ApiReply.Create(200, active ? "Teacher activated" : "Teacher deactivated", new { user.Id, user.IsActive });
    }

    public async Task<ServiceResult> GetAssignments(int teacherId, CancellationToken ct)
    {
        if (!await users.Query.AnyAsync(x => x.Id == teacherId && x.Role == "Teacher", ct)) return ApiReply.Create(404, "Teacher not found", success: false);
        var result = await assignments.Query.AsNoTracking().Where(a => a.TeacherUserId == teacherId)
            .Join(classes.Query, a => a.ClassRoomId, c => c.Id, (a, c) => new { a.Id, a.TeacherUserId, a.ClassRoomId, ClassName = c.Name, c.Section, a.SubjectId })
            .Join(subjects.Query, x => x.SubjectId, s => (int?)s.Id, (x, s) => new { x.Id, x.TeacherUserId, x.ClassRoomId, x.ClassName, x.Section, SubjectId = (int?)s.Id, SubjectName = s.Name })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Teacher assignments loaded", result);
    }

    public async Task<ServiceResult> AddAssignment(int teacherId, TeacherAssignmentRequest request, CancellationToken ct)
    {
        if (!await users.Query.AnyAsync(x => x.Id == teacherId && x.Role == "Teacher" && x.IsActive, ct)) return ApiReply.Create(404, "Active teacher not found", success: false);
        if (!await classes.Query.AnyAsync(x => x.Id == request.ClassRoomId && x.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        if (!request.SubjectId.HasValue || !await subjects.Query.AnyAsync(x => x.Id == request.SubjectId && x.IsActive, ct)) return ApiReply.Create(400, "Select an active subject", success: false);
        if (!await classSubjects.Query.AnyAsync(x => x.ClassRoomId == request.ClassRoomId && x.SubjectId == request.SubjectId, ct)) return ApiReply.Create(400, "Assign the subject to this class before assigning its teacher", success: false);
        if (await assignments.Query.AnyAsync(x => x.TeacherUserId == teacherId && x.ClassRoomId == request.ClassRoomId && x.SubjectId == request.SubjectId, ct)) return ApiReply.Create(409, "This teacher assignment already exists", success: false);
        var assignment = new TeacherAssignment { TeacherUserId = teacherId, ClassRoomId = request.ClassRoomId, SubjectId = request.SubjectId };
        assignments.Add(assignment); await assignments.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Teacher assigned", new { assignment.Id, assignment.TeacherUserId, assignment.ClassRoomId, assignment.SubjectId });
    }

    public async Task<ServiceResult> RemoveAssignment(int teacherId, int assignmentId, CancellationToken ct)
    {
        var assignment = await assignments.Query.SingleOrDefaultAsync(x => x.Id == assignmentId && x.TeacherUserId == teacherId, ct);
        if (assignment is null) return ApiReply.Create(404, "Teacher assignment not found", success: false);
        assignments.Remove(assignment); await assignments.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Teacher assignment removed");
    }
}

public sealed class ClassManagementService(IRepository<ClassRoom> classes, IRepository<AppUser> users, IRepository<Student> students)
{
    public async Task<ServiceResult> List(CancellationToken ct) => ApiReply.Create(200, "Classes loaded",
        await classes.Query.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Name, x.Section, x.AcademicYear, x.Capacity, x.ClassTeacherId, students = students.Query.Count(s => s.ClassRoomId == x.Id && s.Status == "Active") }).ToListAsync(ct));

    public async Task<ServiceResult> Create(ClassRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim(); var section = request.Section?.Trim(); var year = request.AcademicYear?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(year) || request.Capacity < 1 || request.Capacity > 500) return ApiReply.Create(400, "Enter a class, section, academic year, and capacity between 1 and 500", success: false);
        if (request.ClassTeacherId.HasValue && !await users.Query.AnyAsync(x => x.Id == request.ClassTeacherId && x.Role == "Teacher" && x.IsActive, ct)) return ApiReply.Create(400, "Select an active teacher", success: false);
        if (await classes.Query.AnyAsync(x => x.Name == name && x.Section == section && x.AcademicYear == year, ct)) return ApiReply.Create(409, "This class, section, and academic year already exist", success: false);
        var item = new ClassRoom { Name = name, Section = section, AcademicYear = year, Capacity = request.Capacity, ClassTeacherId = request.ClassTeacherId };
        classes.Add(item); await classes.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Class created", new { item.Id, item.Name, item.Section, item.AcademicYear, item.Capacity });
    }

    public async Task<ServiceResult> Update(int id, ClassRequest request, CancellationToken ct)
    {
        var item = await classes.Query.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (item is null) return ApiReply.Create(404, "Class not found", success: false);
        var name = request.Name?.Trim(); var section = request.Section?.Trim(); var year = request.AcademicYear?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(year) || request.Capacity < 1 || request.Capacity > 500) return ApiReply.Create(400, "Enter a class, section, academic year, and capacity between 1 and 500", success: false);
        if (request.ClassTeacherId.HasValue && !await users.Query.AnyAsync(x => x.Id == request.ClassTeacherId && x.Role == "Teacher" && x.IsActive, ct)) return ApiReply.Create(400, "Select an active teacher", success: false);
        if (await classes.Query.AnyAsync(x => x.Id != id && x.Name == name && x.Section == section && x.AcademicYear == year, ct)) return ApiReply.Create(409, "This class, section, and academic year already exist", success: false);
        item.Name = name; item.Section = section; item.AcademicYear = year; item.Capacity = request.Capacity; item.ClassTeacherId = request.ClassTeacherId; item.UpdatedDate = DateTime.UtcNow;
        await classes.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Class updated", new { item.Id, item.Name, item.Section, item.AcademicYear, item.Capacity });
    }

    public async Task<ServiceResult> Deactivate(int id, CancellationToken ct)
    {
        var item = await classes.Query.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (item is null) return ApiReply.Create(404, "Class not found", success: false);
        if (await students.Query.AnyAsync(x => x.ClassRoomId == id && x.Status == "Active", ct)) return ApiReply.Create(409, "A class with enrolled students cannot be deactivated", success: false);
        item.IsActive = false; item.UpdatedDate = DateTime.UtcNow; await classes.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Class deactivated", new { item.Id, item.IsActive });
    }
}

public sealed class SubjectManagementService(IRepository<Subject> subjects, IRepository<ClassSubject> classSubjects, IRepository<TeacherAssignment> assignments)
{
    public async Task<ServiceResult> List(CancellationToken ct) => ApiReply.Create(200, "Subjects loaded",
        await subjects.Query.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToListAsync(ct));

    public async Task<ServiceResult> Create(SubjectRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return ApiReply.Create(400, "Enter a subject name up to 100 characters", success: false);
        if (await subjects.Query.AnyAsync(x => x.Name.ToLower() == name.ToLower() && x.IsActive, ct)) return ApiReply.Create(409, "This subject already exists", success: false);
        var subject = new Subject { Name = name }; subjects.Add(subject); await subjects.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Subject created", new { subject.Id, subject.Name });
    }

    public async Task<ServiceResult> Update(int id, SubjectRequest request, CancellationToken ct)
    {
        var subject = await subjects.Query.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (subject is null) return ApiReply.Create(404, "Subject not found", success: false);
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return ApiReply.Create(400, "Enter a subject name up to 100 characters", success: false);
        if (await subjects.Query.AnyAsync(x => x.Id != id && x.Name.ToLower() == name.ToLower() && x.IsActive, ct)) return ApiReply.Create(409, "This subject already exists", success: false);
        subject.Name = name; await subjects.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Subject updated", new { subject.Id, subject.Name });
    }

    public async Task<ServiceResult> Deactivate(int id, CancellationToken ct)
    {
        var subject = await subjects.Query.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (subject is null) return ApiReply.Create(404, "Subject not found", success: false);
        if (await classSubjects.Query.AnyAsync(x => x.SubjectId == id, ct) || await assignments.Query.AnyAsync(x => x.SubjectId == id, ct)) return ApiReply.Create(409, "Remove this subject from its classes and teacher assignments before deactivating it", success: false);
        subject.IsActive = false; await subjects.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Subject deactivated", new { subject.Id, subject.IsActive });
    }
}

public sealed class TimetableManagementService(
    IRepository<TimetableEntry> timetable,
    IRepository<ClassRoom> classes,
    IRepository<Subject> subjects,
    IRepository<TeacherAssignment> assignments)
{
    public async Task<ServiceResult> List(int? classId, CancellationToken ct)
    {
        var query = timetable.Query.AsNoTracking();
        if (classId.HasValue) query = query.Where(x => x.ClassRoomId == classId.Value);
        var data = await query.Join(classes.Query, t => t.ClassRoomId, c => c.Id, (t, c) => new { t.Id, t.ClassRoomId, ClassName = c.Name, c.Section, t.SubjectId, t.TeacherUserId, t.DayOfWeek, t.StartTime, t.EndTime, t.Room, t.PeriodNumber })
            .Join(subjects.Query, x => x.SubjectId, s => s.Id, (x, s) => new { x.Id, x.ClassRoomId, x.ClassName, x.Section, x.TeacherUserId, SubjectId = s.Id, Subject = s.Name, x.DayOfWeek, x.StartTime, x.EndTime, x.Room, x.PeriodNumber })
            .OrderBy(x => x.DayOfWeek).ThenBy(x => x.StartTime).ToListAsync(ct);
        return ApiReply.Create(200, "Timetable loaded", data);
    }

    public async Task<ServiceResult> Create(TimetableRequest request, CancellationToken ct)
    {
        if (request.DayOfWeek is < 0 or > 6 || request.StartTime >= request.EndTime || request.PeriodNumber < 1) return ApiReply.Create(400, "Enter a valid day, time range, and period", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct) || !await subjects.Query.AnyAsync(s => s.Id == request.SubjectId && s.IsActive, ct)) return ApiReply.Create(400, "Select an active class and subject", success: false);
        if (!await assignments.Query.AnyAsync(a => a.ClassRoomId == request.ClassRoomId && a.SubjectId == request.SubjectId && a.TeacherUserId == request.TeacherUserId, ct)) return ApiReply.Create(400, "Assign this teacher to the class and subject first", success: false);
        var conflict = await timetable.Query.AnyAsync(t => t.DayOfWeek == request.DayOfWeek && (t.ClassRoomId == request.ClassRoomId || t.TeacherUserId == request.TeacherUserId) && request.StartTime < t.EndTime && request.EndTime > t.StartTime, ct);
        if (conflict) return ApiReply.Create(409, "This class or teacher already has a timetable entry at that time", success: false);
        var item = new TimetableEntry { ClassRoomId = request.ClassRoomId, SubjectId = request.SubjectId, TeacherUserId = request.TeacherUserId, DayOfWeek = request.DayOfWeek, StartTime = request.StartTime, EndTime = request.EndTime, Room = request.Room?.Trim(), PeriodNumber = request.PeriodNumber };
        timetable.Add(item); await timetable.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Timetable entry created", new { item.Id, item.ClassRoomId, item.SubjectId, item.TeacherUserId, item.DayOfWeek, item.StartTime, item.EndTime, item.Room, item.PeriodNumber });
    }

    public async Task<ServiceResult> Delete(int id, CancellationToken ct)
    {
        var item = await timetable.Query.SingleOrDefaultAsync(t => t.Id == id, ct);
        if (item is null) return ApiReply.Create(404, "Timetable entry not found", success: false);
        timetable.Remove(item); await timetable.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Timetable entry removed");
    }
}

public sealed class ExaminationService(
    IRepository<Exam> exams,
    IRepository<ExamSubject> examSubjects,
    IRepository<StudentMark> marks,
    IRepository<Student> students,
    IRepository<ClassRoom> classes,
    IRepository<ClassSubject> classSubjects,
    IRepository<TeacherAssignment> assignments,
    IRepository<Notification> notifications)
{
    public async Task<ServiceResult> List(int userId, string role, CancellationToken ct)
    {
        var query = exams.Query.AsNoTracking();
        if (role == "Student")
        {
            var classId = await students.Query.Where(s => s.UserId == userId).Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);
            if (classId is null) return ApiReply.Create(404, "Student record not found", success: false);
            query = query.Where(e => e.ClassRoomId == classId && e.IsPublished);
        }
        else if (role == "Teacher")
        {
            var classIds = assignments.Query.Where(a => a.TeacherUserId == userId).Select(a => a.ClassRoomId).Distinct();
            query = query.Where(e => classIds.Contains(e.ClassRoomId));
        }
        var data = await query.Join(classes.Query, e => e.ClassRoomId, c => c.Id, (e, c) => new { e.Id, e.ClassRoomId, ClassName = c.Name, c.Section, e.Name, e.ExamDate, e.IsPublished, e.CreatedDate }).OrderBy(e => e.ExamDate).ToListAsync(ct);
        return ApiReply.Create(200, "Examinations loaded", data);
    }

    public async Task<ServiceResult> Create(int userId, ExamRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120) return ApiReply.Create(400, "Enter an exam name up to 120 characters", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        var item = new Exam { ClassRoomId = request.ClassRoomId, Name = name, ExamDate = request.ExamDate, CreatedByUserId = userId };
        exams.Add(item); await exams.SaveChangesAsync(ct);
        var studentsInClass = await students.Query.Where(s => s.ClassRoomId == item.ClassRoomId && s.Status == "Active").Select(s => s.UserId).ToListAsync(ct);
        foreach (var studentUserId in studentsInClass) notifications.Add(new Notification { RecipientUserId = studentUserId, Type = "UpcomingExam", Title = "Upcoming examination", Message = $"{item.Name} is scheduled for {item.ExamDate:dd MMM yyyy}.", Link = "/student/results" });
        if (studentsInClass.Count > 0) await notifications.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Examination created", new { item.Id, item.Name, item.ClassRoomId, item.ExamDate, item.IsPublished });
    }

    public async Task<ServiceResult> AddSubject(int examId, ExamSubjectRequest request, CancellationToken ct)
    {
        var exam = await exams.Query.SingleOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) return ApiReply.Create(404, "Examination not found", success: false);
        if (exam.IsPublished) return ApiReply.Create(409, "Published examinations cannot be changed", success: false);
        if (request.MaximumMarks <= 0 || request.MaximumMarks > 10000) return ApiReply.Create(400, "Maximum marks must be between 1 and 10000", success: false);
        if (!await classSubjects.Query.AnyAsync(x => x.ClassRoomId == exam.ClassRoomId && x.SubjectId == request.SubjectId, ct)) return ApiReply.Create(400, "Subject is not assigned to this class", success: false);
        if (await examSubjects.Query.AnyAsync(x => x.ExamId == examId && x.SubjectId == request.SubjectId, ct)) return ApiReply.Create(409, "Subject is already included in this examination", success: false);
        var item = new ExamSubject { ExamId = examId, SubjectId = request.SubjectId, MaximumMarks = request.MaximumMarks };
        examSubjects.Add(item); await examSubjects.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Subject added to examination", new { item.Id, item.ExamId, item.SubjectId, item.MaximumMarks });
    }

    public async Task<ServiceResult> Publish(int examId, CancellationToken ct)
    {
        var exam = await exams.Query.SingleOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) return ApiReply.Create(404, "Examination not found", success: false);
        if (!await examSubjects.Query.AnyAsync(x => x.ExamId == examId, ct)) return ApiReply.Create(409, "Add at least one subject before publishing", success: false);
        exam.IsPublished = true; await exams.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Examination published", new { exam.Id, exam.IsPublished });
    }

    public async Task<ServiceResult> RecordMark(int userId, string role, MarkRequest request, CancellationToken ct)
    {
        if (request.Marks < 0) return ApiReply.Create(400, "Marks cannot be negative", success: false);
        var examSubject = await examSubjects.Query.Join(exams.Query, es => es.ExamId, e => e.Id, (es, e) => new { es, e })
            .SingleOrDefaultAsync(x => x.es.ExamId == request.ExamId && x.es.SubjectId == request.SubjectId, ct);
        if (examSubject is null) return ApiReply.Create(404, "Examination subject not found", success: false);
        if (request.Marks > examSubject.es.MaximumMarks) return ApiReply.Create(400, "Marks exceed the maximum for this subject", success: false);
        var student = await students.Query.SingleOrDefaultAsync(s => s.Id == request.StudentId && s.ClassRoomId == examSubject.e.ClassRoomId && s.Status == "Active", ct);
        if (student is null) return ApiReply.Create(400, "Student is not enrolled in this examination's class", success: false);
        if (role == "Teacher" && !await assignments.Query.AnyAsync(a => a.TeacherUserId == userId && a.ClassRoomId == examSubject.e.ClassRoomId && a.SubjectId == request.SubjectId, ct)) return ApiReply.Create(403, "You are not assigned to this class and subject", success: false);
        var mark = await marks.Query.SingleOrDefaultAsync(m => m.ExamId == request.ExamId && m.StudentId == request.StudentId && m.SubjectId == request.SubjectId, ct);
        if (mark is null) { mark = new StudentMark { ExamId = request.ExamId, StudentId = request.StudentId, SubjectId = request.SubjectId }; marks.Add(mark); }
        mark.Marks = request.Marks; mark.Remarks = request.Remarks?.Trim(); await marks.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Marks saved", new { mark.Id, mark.ExamId, mark.StudentId, mark.SubjectId, mark.Marks, mark.Remarks });
    }
}

public sealed class FeeManagementService(IRepository<FeeStructure> structures, IRepository<ClassRoom> classes, IRepository<FeePayment> payments, IRepository<Student> students, IRepository<Notification> notifications, IRepository<StudentFee> invoices)
{
    private static bool ValidFrequency(string? value) => value is "Monthly" or "Term" or "Annual" or "One-time";

    public async Task<ServiceResult> ListStructures(CancellationToken ct)
    {
        var data = await structures.Query.AsNoTracking().Where(f => f.IsActive)
            .Join(classes.Query, f => f.ClassRoomId, c => c.Id, (f, c) => new { f.Id, f.ClassRoomId, ClassName = c.Name, c.Section, f.Name, f.Amount, f.Frequency, f.DueDate, f.IsActive })
            .OrderBy(x => x.ClassName).ThenBy(x => x.Name).ToListAsync(ct);
        return ApiReply.Create(200, "Fee structures loaded", data);
    }

    public async Task<ServiceResult> CreateStructure(FeeStructureRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || request.Amount <= 0 || request.Amount > 10000000 || !ValidFrequency(request.Frequency)) return ApiReply.Create(400, "Enter a fee name, positive amount, and valid frequency", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        var item = new FeeStructure { ClassRoomId = request.ClassRoomId, Name = name, Amount = request.Amount, Frequency = request.Frequency, DueDate = request.DueDate };
        structures.Add(item); await structures.SaveChangesAsync(ct);
        var recipients = await students.Query.Where(s => s.ClassRoomId == item.ClassRoomId && s.Status == "Active").Select(s => s.UserId).ToListAsync(ct);
        foreach (var userId in recipients) notifications.Add(new Notification { RecipientUserId = userId, Type = "FeeReminder", Title = "Fee information updated", Message = $"{item.Name}: {item.Amount:0.00} ({item.Frequency}){(item.DueDate.HasValue ? $" due {item.DueDate:dd MMM yyyy}" : string.Empty)}.", Link = "/student/fees" });
        if (recipients.Count > 0) await notifications.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Fee structure created", new { item.Id, item.ClassRoomId, item.Name, item.Amount, item.Frequency, item.DueDate });
    }

    public async Task<ServiceResult> UpdateStructure(int id, FeeStructureRequest request, CancellationToken ct)
    {
        var item = await structures.Query.SingleOrDefaultAsync(f => f.Id == id && f.IsActive, ct);
        if (item is null) return ApiReply.Create(404, "Fee structure not found", success: false);
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || request.Amount <= 0 || request.Amount > 10000000 || !ValidFrequency(request.Frequency)) return ApiReply.Create(400, "Enter a fee name, positive amount, and valid frequency", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        item.ClassRoomId = request.ClassRoomId; item.Name = name; item.Amount = request.Amount; item.Frequency = request.Frequency; item.DueDate = request.DueDate;
        await structures.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Fee structure updated", new { item.Id, item.ClassRoomId, item.Name, item.Amount, item.Frequency, item.DueDate });
    }

    public async Task<ServiceResult> DeactivateStructure(int id, CancellationToken ct)
    {
        var item = await structures.Query.SingleOrDefaultAsync(f => f.Id == id && f.IsActive, ct);
        if (item is null) return ApiReply.Create(404, "Fee structure not found", success: false);
        item.IsActive = false; await structures.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Fee structure deactivated", new { item.Id, item.IsActive });
    }

    public async Task<ServiceResult> GenerateInvoices(InvoiceGenerationRequest request, CancellationToken ct)
    {
        var structure = await structures.Query.SingleOrDefaultAsync(f => f.Id == request.FeeStructureId && f.IsActive, ct);
        if (structure is null) return ApiReply.Create(404, "Active fee structure not found", success: false);
        var period = request.BillingPeriod?.Trim();
        var validPeriod = structure.Frequency switch
        {
            "Monthly" => period is { Length: 7 } && DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd", out _),
            "Term" => period is { Length: 7 } && System.Text.RegularExpressions.Regex.IsMatch(period, @"^\d{4}-T[1-4]$"),
            "Annual" or "One-time" => period is { Length: 4 } && int.TryParse(period, out _),
            _ => false
        };
        if (!validPeriod) return ApiReply.Create(400, "Use YYYY-MM for monthly, YYYY-T1 through YYYY-T4 for terms, or YYYY for annual and one-time fees", success: false);
        var classroomStudents = await students.Query.Where(s => s.ClassRoomId == structure.ClassRoomId && s.Status == "Active").Select(s => new { s.Id }).ToListAsync(ct);
        var existing = await invoices.Query.Where(i => i.FeeStructureId == structure.Id && i.BillingPeriod == period).Select(i => i.StudentId).ToListAsync(ct);
        var missing = classroomStudents.Where(s => !existing.Contains(s.Id)).ToList();
        if (missing.Count == 0) return ApiReply.Create(409, "Invoices already exist for every active student in this period", success: false);
        var dueDate = request.DueDate ?? structure.DueDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        foreach (var student in missing)
        {
            invoices.Add(new StudentFee
            {
                StudentId = student.Id, FeeStructureId = structure.Id, BillingPeriod = period!, AmountDue = structure.Amount,
                DueDate = dueDate, InvoiceNumber = $"INV-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid():N}"[..31].ToUpperInvariant(), Status = "Pending"
            });
        }
        await invoices.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Student fee invoices generated", new { structure.Id, billingPeriod = period, dueDate, count = missing.Count });
    }

    public async Task<ServiceResult> PaymentHistory(int? studentId, CancellationToken ct)
    {
        var query = payments.Query.AsNoTracking();
        if (studentId.HasValue) query = query.Where(p => p.StudentId == studentId.Value);
        var data = await query.OrderByDescending(p => p.PaidAt).Select(p => new { p.Id, p.StudentId, Student = p.Student.User.FirstName + " " + p.Student.User.LastName, p.Amount, p.Month, p.Method, p.ReceiptNumber, p.PaidAt }).ToListAsync(ct);
        return ApiReply.Create(200, "Payments loaded", new { items = data, total = data.Sum(x => x.Amount) });
    }

    public async Task<ServiceResult> ListInvoices(int? studentId, CancellationToken ct)
    {
        var query = invoices.Query.AsNoTracking();
        if (studentId.HasValue) query = query.Where(i => i.StudentId == studentId.Value);
        var rows = await query.Join(students.Query, i => i.StudentId, s => s.Id, (i, s) => new { i, s })
            .Join(structures.Query, x => x.i.FeeStructureId, f => f.Id, (x, f) => new { x.i.Id, x.i.StudentId, x.s.AdmissionNumber, Student = x.s.User.FirstName + " " + x.s.User.LastName, x.i.InvoiceNumber, x.i.BillingPeriod, Fee = f.Name, x.i.AmountDue, x.i.DueDate, x.i.Status })
            .OrderBy(x => x.DueDate).ThenBy(x => x.AdmissionNumber).ToListAsync(ct);
        var paidByInvoice = await payments.Query.Where(p => p.StudentFeeId != null).GroupBy(p => p.StudentFeeId).Select(g => new { InvoiceId = g.Key, Paid = g.Sum(p => p.Amount) }).ToListAsync(ct);
        var paid = paidByInvoice.ToDictionary(x => x.InvoiceId!.Value, x => x.Paid);
        var result = rows.Select(x => new { x.Id, x.StudentId, x.AdmissionNumber, x.Student, x.InvoiceNumber, x.BillingPeriod, x.Fee, x.AmountDue, x.DueDate, x.Status, Paid = paid.GetValueOrDefault(x.Id), Balance = Math.Max(0m, x.AmountDue - paid.GetValueOrDefault(x.Id)) }).ToList();
        return ApiReply.Create(200, "Student fee invoices loaded", result);
    }
}

public sealed class EnquiryService(IRepository<Enquiry> enquiries, IRepository<ClassRoom> classes, IRepository<AppUser> users, IRepository<Student> students, IRepository<Admission> admissions)
{
    public async Task<ServiceResult> Create(EnquiryRequest request, CancellationToken ct)
    {
        var parent = request.ParentName?.Trim(); var phone = request.Phone?.Trim(); var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(parent) || parent.Length > 120 || string.IsNullOrWhiteSpace(phone) || phone.Length > 40 || (email is not null && (email.Length > 255 || !email.Contains('@')))) return ApiReply.Create(400, "Enter a parent name, phone number, and a valid email", success: false);
        if (request.ClassRoomId.HasValue && !await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        var item = new Enquiry { ParentName = parent, Phone = phone, Email = email, ClassRoomId = request.ClassRoomId, Message = request.Message?.Trim() };
        enquiries.Add(item); await enquiries.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Thank you. Your admission enquiry has been received.", new { item.Id, item.Status, item.CreatedDate });
    }

    public async Task<ServiceResult> List(CancellationToken ct) => ApiReply.Create(200, "Admission enquiries loaded", await enquiries.Query.AsNoTracking().OrderByDescending(e => e.CreatedDate).Select(e => new { e.Id, e.ParentName, e.Phone, e.Email, e.ClassRoomId, e.Message, e.CreatedDate, e.Status }).ToListAsync(ct));

    public async Task<ServiceResult> SetStatus(int id, string status, CancellationToken ct)
    {
        if (status is not ("Contacted" or "Rejected" or "Closed")) return ApiReply.Create(400, "Use the admission approval action to approve an enquiry", success: false);
        var item = await enquiries.Query.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (item is null) return ApiReply.Create(404, "Enquiry not found", success: false);
        if (item.Status == "Approved") return ApiReply.Create(409, "An approved admission cannot be changed from the enquiry screen", success: false);
        item.Status = status; await enquiries.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Enquiry status updated", new { item.Id, item.Status });
    }

    public async Task<ServiceResult> Approve(int adminUserId, int enquiryId, ApproveAdmissionRequest request, CancellationToken ct)
    {
        var enquiry = await enquiries.Query.SingleOrDefaultAsync(e => e.Id == enquiryId, ct);
        if (enquiry is null) return ApiReply.Create(404, "Enquiry not found", success: false);
        if (enquiry.Status == "Approved" || await admissions.Query.AnyAsync(a => a.EnquiryId == enquiryId, ct))
            return ApiReply.Create(409, "This enquiry has already been approved", success: false);
        var firstName = request.StudentFirstName?.Trim(); var lastName = request.StudentLastName?.Trim(); var email = request.StudentEmail?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(firstName) || firstName.Length > 100 || string.IsNullOrWhiteSpace(lastName) || lastName.Length > 100 || string.IsNullOrWhiteSpace(email) || email.Length > 255 || !email.Contains('@'))
            return ApiReply.Create(400, "Enter the student's first name, last name, and a valid email", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct)) return ApiReply.Create(400, "Select an active class", success: false);
        if (await users.Query.AnyAsync(u => u.Email == email, ct)) return ApiReply.Create(409, "An account already uses this email address", success: false);

        var random = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18)).Replace('+', 'A').Replace('/', 'z').TrimEnd('=');
        var temporaryPassword = $"A9!a{random}";
        var admissionNumber = $"ADM-{DateTime.UtcNow:yy}-{Guid.NewGuid():N}"[..15].ToUpperInvariant();
        var user = new AppUser { Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(temporaryPassword), FirstName = firstName, LastName = lastName, Role = "Student", DateOfBirth = request.DateOfBirth, Gender = request.Gender?.Trim(), Address = request.Address?.Trim() };
        var student = new Student { AdmissionNumber = admissionNumber, User = user, ClassRoomId = request.ClassRoomId, ParentName = enquiry.ParentName, ParentPhone = enquiry.Phone, ParentEmail = enquiry.Email };
        students.Add(student);
        var admission = new Admission { Enquiry = enquiry, Student = student, ApprovedByUserId = adminUserId, AdmissionNumber = admissionNumber, ApprovedAtUtc = DateTime.UtcNow };
        admissions.Add(admission);
        enquiry.Status = "Approved";
        await admissions.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Admission approved and student account created", new { admission.Id, admission.AdmissionNumber, studentId = student.Id, studentEmail = user.Email, temporaryPassword });
    }

    public async Task<ServiceResult> Admissions(CancellationToken ct)
    {
        var rows = await admissions.Query.AsNoTracking().Join(students.Query, a => a.StudentId, s => s.Id, (a, s) => new { a, s })
            .Join(users.Query, x => x.s.UserId, u => u.Id, (x, u) => new { x.a.Id, x.a.AdmissionNumber, x.a.Status, x.a.ApprovedAtUtc, StudentId = x.s.Id, u.FirstName, u.LastName, u.Email, x.s.ClassRoomId })
            .OrderByDescending(x => x.ApprovedAtUtc).ToListAsync(ct);
        return ApiReply.Create(200, "Admissions loaded", rows);
    }
}

