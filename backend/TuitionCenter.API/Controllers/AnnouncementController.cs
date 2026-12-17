using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Notice board. Everyone reads; admins and teachers publish.</summary>
[Route("api/announcements")]
[Authorize]
public sealed class AnnouncementController(AnnouncementBAL announcements) : ApiControllerBase
{
    /// <summary>
    /// GET /api/announcements — handled by <see cref="AnnouncementBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await announcements.List(UserId, Role, ct));

    /// <summary>
    /// POST /api/announcements — handled by <see cref="AnnouncementBAL.Publish"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Publish([FromBody] AnnouncementRequest request, CancellationToken ct)
        => Respond(await announcements.Publish(UserId, Role, request, ct));
}
