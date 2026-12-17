using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admin: students admitted from approved enquiries.</summary>
[Route("api/admissions")]
[Authorize(Policy = "Admin")]
public sealed class AdmissionController(EnquiryBAL enquiries) : ApiControllerBase
{
    /// <summary>
    /// GET /api/admissions — handled by <see cref="EnquiryBAL.Admissions"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await enquiries.Admissions(ct));
}
