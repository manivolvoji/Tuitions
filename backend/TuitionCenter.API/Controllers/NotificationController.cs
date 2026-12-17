using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>The signed-in user's notifications.</summary>
[Route("api/notifications")]
[Authorize]
public sealed class NotificationController(NotificationBAL notifications) : ApiControllerBase
{
    /// <summary>
    /// GET /api/notifications — handled by <see cref="NotificationBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="unreadOnly">True to return unread notifications only.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool? unreadOnly,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct)
        => Respond(await notifications.List(UserId, unreadOnly, page, pageSize, ct));

    /// <summary>
    /// PUT /api/notifications/{id:long}/read — handled by <see cref="NotificationBAL.MarkRead"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct) => Respond(await notifications.MarkRead(UserId, id, ct));

    /// <summary>
    /// PUT /api/notifications/read-all — handled by <see cref="NotificationBAL.MarkAllRead"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct) => Respond(await notifications.MarkAllRead(UserId, ct));
}
