using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class StudyMaterialService(
    IRepository<StudyMaterial> materials,
    IRepository<Student> students,
    IRepository<ClassRoom> classes,
    IRepository<Subject> subjects,
    IRepository<ClassSubject> classSubjects,
    IRepository<TeacherAssignment> assignments)
{
    private static readonly string[] ResourceTypes = ["PDF Notes", "Document", "Image", "Video Link"];

    public async Task<ServiceResult> List(int userId, string role, int? classId, int? subjectId, int? page, int? pageSize, CancellationToken ct)
    {
        var query = materials.Query.AsNoTracking().Where(m => m.IsActive);
        if (role == "Student")
        {
            var studentClass = await students.Query.Where(s => s.UserId == userId && s.Status == "Active").Select(s => (int?)s.ClassRoomId).SingleOrDefaultAsync(ct);
            if (studentClass is null) return ApiReply.Create(404, "Student record not found", success: false);
            query = query.Where(m => m.ClassRoomId == studentClass);
        }
        else if (role == "Teacher")
        {
            var assigned = assignments.Query.Where(a => a.TeacherUserId == userId).Select(a => new { a.ClassRoomId, a.SubjectId });
            query = query.Where(m => assigned.Any(a => a.ClassRoomId == m.ClassRoomId && a.SubjectId == m.SubjectId));
        }
        if (classId.HasValue) query = query.Where(m => m.ClassRoomId == classId.Value);
        if (subjectId.HasValue) query = query.Where(m => m.SubjectId == subjectId.Value);
        var total = await query.CountAsync(ct); var currentPage = Math.Max(page ?? 1, 1); var size = Math.Clamp(pageSize ?? 20, 1, 100);
        var rows = await query.Join(classes.Query, m => m.ClassRoomId, c => c.Id, (m, c) => new { m, c })
            .Join(subjects.Query, x => x.m.SubjectId, s => s.Id, (x, s) => new { x.m.Id, x.m.ClassRoomId, x.c.Name, x.c.Section, x.m.SubjectId, Subject = s.Name, x.m.Title, x.m.Description, x.m.ResourceType, x.m.ResourceUrl, x.m.CreatedAtUtc, x.m.UploadedByUserId })
            .OrderByDescending(x => x.CreatedAtUtc).Skip((currentPage - 1) * size).Take(size).ToListAsync(ct);
        return ApiReply.Create(200, "Study materials loaded", new { items = rows, total, page = currentPage, pageSize = size });
    }

    public async Task<ServiceResult> Create(int userId, string role, StudyMaterialRequest request, CancellationToken ct)
    {
        var title = request.Title?.Trim(); var url = request.ResourceUrl?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 160 || string.IsNullOrWhiteSpace(url) || url.Length > 1000 || string.IsNullOrWhiteSpace(request.Description) || request.Description.Length > 4000 || !ResourceTypes.Contains(request.ResourceType)) return ApiReply.Create(400, "Enter a title, description, supported material type, and resource link", success: false);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")) return ApiReply.Create(400, "Use a valid HTTP or HTTPS resource link", success: false);
        if (!await classes.Query.AnyAsync(c => c.Id == request.ClassRoomId && c.IsActive, ct) || !await subjects.Query.AnyAsync(s => s.Id == request.SubjectId && s.IsActive, ct)) return ApiReply.Create(400, "Select an active class and subject", success: false);
        if (!await classSubjects.Query.AnyAsync(x => x.ClassRoomId == request.ClassRoomId && x.SubjectId == request.SubjectId, ct)) return ApiReply.Create(400, "This subject is not assigned to the selected class", success: false);
        if (role == "Teacher" && !await assignments.Query.AnyAsync(a => a.TeacherUserId == userId && a.ClassRoomId == request.ClassRoomId && a.SubjectId == request.SubjectId, ct)) return ApiReply.Create(403, "You are not assigned to this class and subject", success: false);
        var material = new StudyMaterial { ClassRoomId = request.ClassRoomId, SubjectId = request.SubjectId, UploadedByUserId = userId, Title = title, Description = request.Description.Trim(), ResourceType = request.ResourceType, ResourceUrl = url };
        materials.Add(material); await materials.SaveChangesAsync(ct);
        return ApiReply.Create(201, "Study material published", new { material.Id, material.Title, material.ClassRoomId, material.SubjectId, material.ResourceType, material.ResourceUrl });
    }

    public async Task<ServiceResult> Deactivate(int userId, string role, long id, CancellationToken ct)
    {
        var material = await materials.Query.SingleOrDefaultAsync(m => m.Id == id && m.IsActive, ct);
        if (material is null) return ApiReply.Create(404, "Study material not found", success: false);
        if (role == "Teacher" && (material.UploadedByUserId != userId || !await assignments.Query.AnyAsync(a => a.TeacherUserId == userId && a.ClassRoomId == material.ClassRoomId && a.SubjectId == material.SubjectId, ct))) return ApiReply.Create(403, "You cannot remove this study material", success: false);
        material.IsActive = false; await materials.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Study material removed");
    }
}
