using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Dashboard numbers. The role in the URL must match the signed-in user's role.</summary>
[Route("api/dashboard")]
[Authorize]
public sealed class DashboardController(DashboardBAL dashboard) : ApiControllerBase
{
    /// <summary>
    /// GET /api/dashboard/{role} — handled by <see cref="DashboardBAL.Get"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="role">The role value.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("{role}")]
    public async Task<IActionResult> Get(string role, CancellationToken ct)
    {
        if (!string.Equals(Role, role, StringComparison.OrdinalIgnoreCase)) return Forbid();
        return Respond(await dashboard.Get(UserId, Role, ct));
    }
}
