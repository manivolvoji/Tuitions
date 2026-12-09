using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/teacher-attendance")]
[Authorize]
public sealed class TeacherAttendanceController(TeacherAttendanceService attendance) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("today")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> Today(CancellationToken ct) => Respond(await attendance.Today(UserId, ct));

    [HttpPost("check-in")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> CheckIn(CancellationToken ct) => Respond(await attendance.CheckIn(UserId, ct));

    [HttpPost("check-out")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> CheckOut(CancellationToken ct) => Respond(await attendance.CheckOut(UserId, ct));

    [HttpGet("me")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> Mine([FromQuery] string? month, CancellationToken ct) => Respond(await attendance.Mine(UserId, month, ct));

    [HttpGet]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Register([FromQuery] DateOnly? date, CancellationToken ct) => Respond(await attendance.Register(date, ct));

    [HttpPost("mark")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Mark([FromBody] TeacherAttendanceMarkRequest request, CancellationToken ct) => Respond(await attendance.Mark(UserId, request, ct));

    [HttpGet("summary")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Summary([FromQuery] string? month, CancellationToken ct) => Respond(await attendance.MonthlySummary(month, ct));
}
