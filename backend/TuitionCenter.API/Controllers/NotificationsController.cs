using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController(NotificationService notifications) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool? unreadOnly, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Respond(await notifications.List(UserId, unreadOnly, page, pageSize, ct));

    [HttpPut("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct) => Respond(await notifications.MarkRead(UserId, id, ct));

    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct) => Respond(await notifications.MarkAllRead(UserId, ct));
}
