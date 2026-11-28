using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/teacher")]
[Authorize(Policy = "Teacher")]
public sealed class TeacherPortalController(TeacherPortalService portal, CoreWorkflowService workflows) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("students")]
    public async Task<IActionResult> AllStudents([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? search, CancellationToken ct) => Respond(await workflows.ListTeacherStudents(UserId, page, pageSize, search, ct));

    [HttpGet("classes")]
    public async Task<IActionResult> Classes(CancellationToken ct) => Respond(await portal.Classes(UserId, ct));

    [HttpGet("classes/{classId:int}/students")]
    public async Task<IActionResult> Students(int classId, CancellationToken ct) => Respond(await portal.Students(UserId, classId, ct));

    [HttpGet("attendance")]
    public async Task<IActionResult> AttendanceRoster([FromQuery] int classId, [FromQuery] DateOnly? date, CancellationToken ct) => Respond(await portal.AttendanceRoster(UserId, classId, date ?? DateOnly.FromDateTime(DateTime.UtcNow), ct));

    [HttpGet("timetable")]
    public async Task<IActionResult> Timetable(CancellationToken ct) => Respond(await portal.Timetable(UserId, ct));

    [HttpGet("homework")]
    public async Task<IActionResult> Homework(CancellationToken ct) => Respond(await portal.HomeworkList(UserId, ct));

    [HttpPost("homework")]
    public async Task<IActionResult> CreateHomework([FromBody] HomeworkRequest request, CancellationToken ct) => Respond(await portal.CreateHomework(UserId, request, ct));

    [HttpGet("homework/{id:int}/submissions")]
    public async Task<IActionResult> Submissions(int id, CancellationToken ct) => Respond(await portal.Submissions(UserId, id, ct));

    [HttpPut("submissions/{id:int}/evaluate")]
    public async Task<IActionResult> Evaluate(int id, [FromBody] HomeworkEvaluationRequest request, CancellationToken ct) => Respond(await portal.Evaluate(UserId, id, request, ct));
}
