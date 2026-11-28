using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class TeacherPortalService(
    IRepository<Student> students,
    IRepository<ClassRoom> classes,
    IRepository<Subject> subjects,
    IRepository<TeacherAssignment> assignments,
    IRepository<TimetableEntry> timetable,
    IRepository<AttendanceRecord> attendance,
    IRepository<Homework> homework,
    IRepository<HomeworkSubmission> submissions,
    IRepository<Notification> notifications)
{
    public async Task<ServiceResult> Classes(int teacherId, CancellationToken ct)
    {
        var data = await assignments.Query.AsNoTracking().Where(a => a.TeacherUserId == teacherId)
            .Join(classes.Query.Where(c => c.IsActive), a => a.ClassRoomId, c => c.Id, (a, c) => new { a.Id, a.ClassRoomId, a.SubjectId, c.Name, c.Section, c.AcademicYear })
            .Join(subjects.Query.Where(s => s.IsActive), x => x.SubjectId, s => (int?)s.Id, (x, s) => new { x.Id, x.ClassRoomId, ClassName = x.Name, x.Section, x.AcademicYear, SubjectId = s.Id, Subject = s.Name })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Assigned classes loaded", data);
    }

    public async Task<ServiceResult> Students(int teacherId, int classId, CancellationToken ct)
    {
        if (!await assignments.Query.AnyAsync(a => a.TeacherUserId == teacherId && a.ClassRoomId == classId, ct)) return ApiReply.Create(403, "You are not assigned to this class", success: false);
        var data = await students.Query.AsNoTracking().Where(s => s.ClassRoomId == classId && s.Status == "Active")
            .OrderBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
            .Select(s => new { s.Id, s.AdmissionNumber, s.User.FirstName, s.User.LastName, s.User.Email, s.ClassRoomId })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Class students loaded", data);
    }

    public async Task<ServiceResult> Timetable(int teacherId, CancellationToken ct)
    {
        var classIds = assignments.Query.Where(a => a.TeacherUserId == teacherId).Select(a => a.ClassRoomId).Distinct();
        var data = await timetable.Query.AsNoTracking().Where(t => t.TeacherUserId == teacherId && classIds.Contains(t.ClassRoomId))
            .Join(classes.Query, t => t.ClassRoomId, c => c.Id, (t, c) => new { t.Id, t.ClassRoomId, ClassName = c.Name, c.Section, t.SubjectId, t.DayOfWeek, t.StartTime, t.EndTime, t.Room, t.PeriodNumber })
            .Join(subjects.Query, x => x.SubjectId, s => s.Id, (x, s) => new { x.Id, x.ClassRoomId, x.ClassName, x.Section, Subject = s.Name, x.DayOfWeek, x.StartTime, x.EndTime, x.Room, x.PeriodNumber })
            .OrderBy(x => x.DayOfWeek).ThenBy(x => x.StartTime).ToListAsync(ct);
        return ApiReply.Create(200, "Timetable loaded", data);
    }

    public async Task<ServiceResult> AttendanceRoster(int teacherId, int classId, DateOnly date, CancellationToken ct)
    {
        if (!await assignments.Query.AnyAsync(a => a.TeacherUserId == teacherId && a.ClassRoomId == classId, ct)) return ApiReply.Create(403, "You are not assigned to this class", success: false);
        var data = await students.Query.AsNoTracking().Where(s => s.ClassRoomId == classId && s.Status == "Active")
            .OrderBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
            .Select(s => new { s.Id, s.AdmissionNumber, s.User.FirstName, s.User.LastName,
                attendance = attendance.Query.Where(a => a.StudentId == s.Id && a.Date == date).Select(a => new { a.Id, a.Status }).FirstOrDefault() })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Attendance roster loaded", data);
    }

    public async Task<ServiceResult> HomeworkList(int teacherId, CancellationToken ct)
    {
        var classIds = assignments.Query.Where(a => a.TeacherUserId == teacherId).Select(a => a.ClassRoomId).Distinct();
        var data = await homework.Query.AsNoTracking().Where(h => classIds.Contains(h.ClassRoomId))
            .Join(classes.Query, h => h.ClassRoomId, c => c.Id, (h, c) => new { h, c })
            .Join(subjects.Query, x => x.h.SubjectId, s => s.Id, (x, s) => new { x.h.Id, x.h.ClassRoomId, ClassName = x.c.Name, x.h.SubjectId, Subject = s.Name, x.h.Title, x.h.Description, x.h.DueDate, x.h.AttachmentUrl, x.h.CreatedDate })
            .OrderByDescending(h => h.CreatedDate)
            .ToListAsync(ct);
        return ApiReply.Create(200, "Assignments loaded", data);
    }

    public async Task<ServiceResult> CreateHomework(int teacherId, HomeworkRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 160 || string.IsNullOrWhiteSpace(request.Description) || request.DueDate < DateOnly.FromDateTime(DateTime.UtcNow)) return ApiReply.Create(400, "Enter a title, instructions, and a due date today or later", success: false);
        var assigned = await assignments.Query.AnyAsync(a => a.TeacherUserId == teacherId && a.ClassRoomId == request.ClassRoomId && a.SubjectId == request.SubjectId, ct);
        if (!assigned) return ApiReply.Create(403, "You are not assigned to this class and subject", success: false);
        var item = new Homework { ClassRoomId = request.ClassRoomId, SubjectId = request.SubjectId, Title = request.Title.Trim(), Description = request.Description.Trim(), DueDate = request.DueDate, AttachmentUrl = request.AttachmentUrl?.Trim(), CreatedByUserId = teacherId };
        homework.Add(item); await homework.SaveChangesAsync(ct);
        var studentUsers = await students.Query.Where(s => s.ClassRoomId == item.ClassRoomId && s.Status == "Active").Select(s => s.UserId).ToListAsync(ct);
        foreach (var studentUserId in studentUsers) notifications.Add(new Notification { RecipientUserId = studentUserId, Type = "Homework", Title = "New homework assigned", Message = $"{item.Title} is due {item.DueDate:dd MMM yyyy}.", Link = "/student/homework" });
        if (studentUsers.Count > 0) await notifications.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Assignment created", new { item.Id, item.Title, item.ClassRoomId, item.SubjectId, item.DueDate });
    }

    public async Task<ServiceResult> Submissions(int teacherId, int homeworkId, CancellationToken ct)
    {
        var task = await homework.Query.AsNoTracking().SingleOrDefaultAsync(h => h.Id == homeworkId, ct);
        if (task is null) return ApiReply.Create(404, "Assignment not found", success: false);
        if (!await assignments.Query.AnyAsync(a => a.TeacherUserId == teacherId && a.ClassRoomId == task.ClassRoomId && a.SubjectId == task.SubjectId, ct)) return ApiReply.Create(403, "You are not assigned to this class and subject", success: false);
        var data = await submissions.Query.AsNoTracking().Where(s => s.HomeworkId == homeworkId)
            .Join(students.Query, s => s.StudentId, st => st.Id, (s, st) => new { s.Id, s.StudentId, st.AdmissionNumber, st.User.FirstName, st.User.LastName, s.SubmittedAt, s.AttachmentUrl, s.Remarks, s.Marks, s.Feedback, s.Status })
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName).ToListAsync(ct);
        return ApiReply.Create(200, "Submissions loaded", data);
    }

    public async Task<ServiceResult> Evaluate(int teacherId, int submissionId, HomeworkEvaluationRequest request, CancellationToken ct)
    {
        var submission = await submissions.Query.SingleOrDefaultAsync(s => s.Id == submissionId, ct);
        if (submission is null) return ApiReply.Create(404, "Submission not found", success: false);
        var task = await homework.Query.SingleOrDefaultAsync(h => h.Id == submission.HomeworkId, ct);
        if (task is null || !await assignments.Query.AnyAsync(a => a.TeacherUserId == teacherId && a.ClassRoomId == task.ClassRoomId && a.SubjectId == task.SubjectId, ct)) return ApiReply.Create(403, "You are not assigned to this class and subject", success: false);
        if (request.Marks < 0 || request.Marks > 100) return ApiReply.Create(400, "Marks must be between 0 and 100", success: false);
        submission.Marks = request.Marks; submission.Feedback = request.Feedback?.Trim(); submission.Status = "Evaluated";
        await submissions.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Submission evaluated", new { submission.Id, submission.Marks, submission.Feedback, submission.Status });
    }
}
