using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/announcements")]
[Authorize]
public sealed class AnnouncementsController(CoreWorkflowService workflows) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await workflows.ListAnnouncements(UserId, User.FindFirstValue(ClaimTypes.Role)!, ct));

    [HttpPost]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Publish([FromBody] AnnouncementInput request, CancellationToken ct) => Respond(await workflows.PublishAnnouncement(UserId, User.FindFirstValue(ClaimTypes.Role)!, request, ct));

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
