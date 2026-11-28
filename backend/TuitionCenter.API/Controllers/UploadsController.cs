using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;
using TuitionManagement.API.Infrastructure;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/uploads")]
[Authorize]
public sealed class UploadsController(
    SafeUploadStore store,
    IRepository<Student> students,
    IRepository<StudyMaterial> materials,
    IRepository<Homework> homework,
    IRepository<HomeworkSubmission> submissions,
    IRepository<TeacherAssignment> assignments) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;

    [HttpPost]
    [RequestSizeLimit(SafeUploadStore.MaxFileSize)]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        var (uploaded, error) = await store.SaveAsync(file, ct);
        if (uploaded is null) return BadRequest(new { success = false, message = error, data = (object?)null, errors = Array.Empty<string>() });
        return Ok(new { success = true, message = "File uploaded.", data = new { url = $"{Request.Scheme}://{Request.Host}/api/uploads/{uploaded.Name}", fileName = uploaded.OriginalName, size = uploaded.Size }, errors = Array.Empty<string>() });
    }

    [HttpGet("{name}")]
    public async Task<IActionResult> Download(string name, CancellationToken ct)
    {
        if (!SafeUploadStore.IsSupportedName(name)) return NotFound();
        if (!await CanRead(UserId, Role, name, ct)) return Forbid();
        var path = store.GetPath(name);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", enableRangeProcessing: true);
    }

    private async Task<bool> CanRead(int userId, string role, string name, CancellationToken ct)
    {
        if (role == "Admin") return true;
        var suffix = $"/api/uploads/{name}";
        if (role == "Student")
        {
            var student = await students.Query.Where(s => s.UserId == userId && s.Status == "Active").Select(s => new { s.Id, s.ClassRoomId }).SingleOrDefaultAsync(ct);
            if (student is null) return false;
            return await materials.Query.AnyAsync(m => m.IsActive && m.ClassRoomId == student.ClassRoomId && m.ResourceUrl.EndsWith(suffix), ct)
                || await homework.Query.AnyAsync(h => h.ClassRoomId == student.ClassRoomId && h.AttachmentUrl != null && h.AttachmentUrl.EndsWith(suffix), ct)
                || await submissions.Query.AnyAsync(s => s.StudentId == student.Id && s.AttachmentUrl != null && s.AttachmentUrl.EndsWith(suffix), ct);
        }
        if (role != "Teacher") return false;
        var assigned = assignments.Query.Where(a => a.TeacherUserId == userId);
        return await materials.Query.AnyAsync(m => m.IsActive && m.ResourceUrl.EndsWith(suffix) && assigned.Any(a => a.ClassRoomId == m.ClassRoomId && a.SubjectId == m.SubjectId), ct)
            || await homework.Query.AnyAsync(h => h.AttachmentUrl != null && h.AttachmentUrl.EndsWith(suffix) && assigned.Any(a => a.ClassRoomId == h.ClassRoomId && a.SubjectId == h.SubjectId), ct)
            || await submissions.Query.AnyAsync(s => s.AttachmentUrl != null && s.AttachmentUrl.EndsWith(suffix) && homework.Query.Any(h => h.Id == s.HomeworkId && assigned.Any(a => a.ClassRoomId == h.ClassRoomId && a.SubjectId == h.SubjectId)), ct);
    }
}
