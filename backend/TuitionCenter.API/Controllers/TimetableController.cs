using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admin: the weekly class timetable.</summary>
[Route("api/timetable")]
[Authorize(Policy = "Admin")]
public sealed class TimetableController(TimetableBAL timetable) : ApiControllerBase
{
    /// <summary>
    /// GET /api/timetable — handled by <see cref="TimetableBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? classId, CancellationToken ct) => Respond(await timetable.List(classId, ct));

    /// <summary>
    /// POST /api/timetable — handled by <see cref="TimetableBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TimetableRequest request, CancellationToken ct)
        => Respond(await timetable.Create(request, ct));

    /// <summary>
    /// DELETE /api/timetable/{id:int} — handled by <see cref="TimetableBAL.Delete"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) => Respond(await timetable.Delete(id, ct));
}
