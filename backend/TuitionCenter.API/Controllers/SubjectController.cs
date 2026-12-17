using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Subjects. The list is public; changes are admin only.</summary>
[Route("api/subjects")]
public sealed class SubjectController(SubjectBAL subjects) : ApiControllerBase
{
    /// <summary>
    /// GET /api/subjects — handled by <see cref="SubjectBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await subjects.List(ct));

    /// <summary>
    /// POST /api/subjects — handled by <see cref="SubjectBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] SubjectRequest request, CancellationToken ct)
        => Respond(await subjects.Create(request, ct));

    /// <summary>
    /// PUT /api/subjects/{id:int} — handled by <see cref="SubjectBAL.Update"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] SubjectRequest request, CancellationToken ct)
        => Respond(await subjects.Update(id, request, ct));

    /// <summary>
    /// DELETE /api/subjects/{id:int} — handled by <see cref="SubjectBAL.Deactivate"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct) => Respond(await subjects.Deactivate(id, ct));
}
