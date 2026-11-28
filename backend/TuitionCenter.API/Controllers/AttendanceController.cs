using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public sealed class AttendanceController(CoreWorkflowService workflows) : ApiControllerBase
{
    [HttpGet("me")]
    [Authorize(Policy = "Student")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Respond(await workflows.AttendanceForStudent(UserId, ct));

    [HttpPost("mark")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Mark([FromBody] AttendanceInput request, CancellationToken ct) => Respond(await workflows.MarkAttendance(UserId, User.FindFirstValue(ClaimTypes.Role)!, request, ct));

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
