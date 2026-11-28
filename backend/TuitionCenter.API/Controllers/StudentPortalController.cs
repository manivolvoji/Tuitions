using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.Infrastructure;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/student")]
[Authorize(Policy = "Student")]
public sealed class StudentPortalController(StudentPortalService portal, SafeUploadStore uploadStore) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken ct) => Respond(await portal.Profile(UserId, ct));

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] StudentProfileUpdateRequest request, CancellationToken ct) => Respond(await portal.UpdateProfile(UserId, request, ct));

    [HttpGet("subjects")]
    public async Task<IActionResult> Subjects(CancellationToken ct) => Respond(await portal.Subjects(UserId, ct));

    [HttpGet("timetable")]
    public async Task<IActionResult> Timetable(CancellationToken ct) => Respond(await portal.Timetable(UserId, ct));

    [HttpGet("homework")]
    public async Task<IActionResult> Homework(CancellationToken ct) => Respond(await portal.HomeworkList(UserId, ct));

    [HttpPost("homework/{id:int}/submit")]
    public async Task<IActionResult> SubmitHomework(int id, [FromBody] HomeworkSubmissionRequest request, CancellationToken ct) => Respond(await portal.SubmitHomework(UserId, id, request, ct));

    [HttpPost("homework/{id:int}/attachment")]
    [RequestSizeLimit(SafeUploadStore.MaxFileSize)]
    public async Task<IActionResult> UploadHomeworkAttachment(int id, IFormFile file, CancellationToken ct)
    {
        var validation = await portal.ValidateHomeworkForSubmission(UserId, id, ct);
        if (validation.StatusCode >= 400) return Respond(validation);
        var (uploaded, error) = await uploadStore.SaveAsync(file, ct);
        if (uploaded is null) return BadRequest(new { success = false, message = error, data = (object?)null, errors = Array.Empty<string>() });
        var url = $"{Request.Scheme}://{Request.Host}/api/uploads/{uploaded.Name}";
        return Respond(await portal.SubmitHomework(UserId, id, new HomeworkSubmissionRequest(url, uploaded.OriginalName), ct));
    }

    [HttpGet("results")]
    public async Task<IActionResult> Results(CancellationToken ct) => Respond(await portal.Results(UserId, ct));

    [HttpGet("fees")]
    public async Task<IActionResult> Fees(CancellationToken ct) => Respond(await portal.Fees(UserId, ct));
}
