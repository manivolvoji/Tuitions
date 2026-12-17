using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Entering exam marks (admins, or teachers for subjects they teach).</summary>
[Route("api/results")]
[Authorize(Policy = "AdminOrTeacher")]
public sealed class ResultController(ExamBAL exams) : ApiControllerBase
{
    /// <summary>
    /// POST /api/results/marks — handled by <see cref="ExamBAL.RecordMark"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("marks")]
    public async Task<IActionResult> RecordMarks([FromBody] MarkRequest request, CancellationToken ct)
        => Respond(await exams.RecordMark(UserId, Role, request, ct));
}
