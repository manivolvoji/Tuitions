using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>The signed-in student's fee summary (same data as /api/student/fees).</summary>
[Route("api/fees")]
[Authorize(Policy = "Student")]
public sealed class StudentFeeController(StudentPortalBAL portal) : ApiControllerBase
{
    /// <summary>
    /// GET /api/fees/me — handled by <see cref="StudentPortalBAL.Fees"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("me")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Respond(await portal.Fees(UserId, ct));
}
