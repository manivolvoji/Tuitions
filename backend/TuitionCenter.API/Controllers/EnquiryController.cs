using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admission enquiries: anyone can send one; admins review and approve them.</summary>
[Route("api/enquiries")]
public sealed class EnquiryController(EnquiryBAL enquiries) : ApiControllerBase
{
    /// <summary>
    /// POST /api/enquiries — handled by <see cref="EnquiryBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Create([FromBody] EnquiryRequest request, CancellationToken ct)
        => Respond(await enquiries.Create(request, ct));

    /// <summary>
    /// GET /api/enquiries — handled by <see cref="EnquiryBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await enquiries.List(ct));

    /// <summary>
    /// PATCH /api/enquiries/{id:int}/status — handled by <see cref="EnquiryBAL.SetStatus"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="status">The status value.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> SetStatus(int id, [FromQuery] string status, CancellationToken ct)
        => Respond(await enquiries.SetStatus(id, status, ct));

    /// <summary>
    /// POST /api/enquiries/{id:int}/approve — handled by <see cref="EnquiryBAL.Approve"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("{id:int}/approve")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Approve(int id, [FromBody] ApproveAdmissionRequest request, CancellationToken ct)
        => Respond(await enquiries.Approve(UserId, id, request, ct));
}
