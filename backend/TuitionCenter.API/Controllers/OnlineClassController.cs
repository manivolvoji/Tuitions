using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Live online classes: staff schedule and manage them, students join them.</summary>
[Route("api/online-classes")]
[Authorize]
public sealed class OnlineClassController(OnlineClassBAL onlineClasses) : ApiControllerBase
{
    /// <summary>
    /// GET /api/online-classes — handled by <see cref="OnlineClassBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="scope">"past" for finished classes; otherwise upcoming.</param>
    /// <param name="classId">The class id.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? scope,
        [FromQuery] int? classId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct)
        => Respond(await onlineClasses.List(UserId, Role, scope, classId, page, pageSize, ct));

    /// <summary>
    /// POST /api/online-classes — handled by <see cref="OnlineClassBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Create([FromBody] OnlineClassRequest request, CancellationToken ct)
        => Respond(await onlineClasses.Create(UserId, Role, request, ct));

    /// <summary>
    /// PUT /api/online-classes/{id:long} — handled by <see cref="OnlineClassBAL.Update"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("{id:long}")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Update(long id, [FromBody] OnlineClassRequest request, CancellationToken ct)
        => Respond(await onlineClasses.Update(UserId, Role, id, request, ct));

    /// <summary>
    /// POST /api/online-classes/{id:long}/cancel — handled by <see cref="OnlineClassBAL.Cancel"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("{id:long}/cancel")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct) => Respond(await onlineClasses.Cancel(UserId, Role, id, ct));

    /// <summary>
    /// POST /api/online-classes/{id:long}/join — handled by <see cref="OnlineClassBAL.Join"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("{id:long}/join")]
    [Authorize(Policy = "Student")]
    public async Task<IActionResult> Join(long id, CancellationToken ct) => Respond(await onlineClasses.Join(UserId, id, ct));

    /// <summary>
    /// GET /api/online-classes/{id:long}/attendees — handled by <see cref="OnlineClassBAL.Attendees"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("{id:long}/attendees")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Attendees(long id, CancellationToken ct)
        => Respond(await onlineClasses.Attendees(UserId, Role, id, ct));
}
