using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Study material: everyone reads what they may see; admins and teachers publish.</summary>
[Route("api/study-materials")]
[Authorize]
public sealed class StudyMaterialController(StudyMaterialBAL materials) : ApiControllerBase
{
    /// <summary>
    /// GET /api/study-materials — handled by <see cref="StudyMaterialBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="subjectId">Optional subject filter.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? classId,
        [FromQuery] int? subjectId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct)
        => Respond(await materials.List(UserId, Role, classId, subjectId, page, pageSize, ct));

    /// <summary>
    /// POST /api/study-materials — handled by <see cref="StudyMaterialBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Create([FromBody] StudyMaterialRequest request, CancellationToken ct)
        => Respond(await materials.Create(UserId, Role, request, ct));

    /// <summary>
    /// DELETE /api/study-materials/{id:long} — handled by <see cref="StudyMaterialBAL.Deactivate"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpDelete("{id:long}")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct) => Respond(await materials.Deactivate(UserId, Role, id, ct));
}
