using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public sealed class AttendanceController(CoreWorkflowService workflows, AttendanceService attendance) : ApiControllerBase
{
    [HttpGet("me")]
    [Authorize(Policy = "Student")]
    public async Task<IActionResult> Mine([FromQuery] string? month, CancellationToken ct) => Respond(await workflows.AttendanceForStudent(UserId, month, ct));

    [HttpPost("mark")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Mark([FromBody] AttendanceInput request, CancellationToken ct) => Respond(await workflows.MarkAttendance(UserId, Role, request, ct));

    [HttpGet("classes")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Classes(CancellationToken ct) => Respond(await attendance.Classes(UserId, Role, ct));

    [HttpGet("register")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Register([FromQuery] int classId, [FromQuery] DateOnly? date, CancellationToken ct) => Respond(await attendance.Register(UserId, Role, classId, date, ct));

    [HttpPost("register")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> SaveRegister([FromBody] AttendanceRegisterRequest request, CancellationToken ct) => Respond(await attendance.SaveRegister(UserId, Role, request, ct));

    [HttpGet("summary")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Summary([FromQuery] int classId, [FromQuery] string? month, CancellationToken ct) => Respond(await attendance.MonthlySummary(UserId, Role, classId, month, ct));

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;
}
