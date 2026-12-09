using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/online-classes")]
[Authorize]
public sealed class OnlineClassesController(OnlineClassService onlineClasses) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? scope, [FromQuery] int? classId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Respond(await onlineClasses.List(UserId, Role, scope, classId, page, pageSize, ct));

    [HttpPost]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Create([FromBody] OnlineClassRequest request, CancellationToken ct) => Respond(await onlineClasses.Create(UserId, Role, request, ct));

    [HttpPut("{id:long}")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Update(long id, [FromBody] OnlineClassRequest request, CancellationToken ct) => Respond(await onlineClasses.Update(UserId, Role, id, request, ct));

    [HttpPost("{id:long}/cancel")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct) => Respond(await onlineClasses.Cancel(UserId, Role, id, ct));

    [HttpPost("{id:long}/join")]
    [Authorize(Policy = "Student")]
    public async Task<IActionResult> Join(long id, CancellationToken ct) => Respond(await onlineClasses.Join(UserId, id, ct));

    [HttpGet("{id:long}/attendees")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Attendees(long id, CancellationToken ct) => Respond(await onlineClasses.Attendees(UserId, Role, id, ct));
}
