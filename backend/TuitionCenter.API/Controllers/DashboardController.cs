using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public sealed class DashboardController(CoreWorkflowService workflows) : ApiControllerBase
{
    [HttpGet("{role}")]
    public async Task<IActionResult> Get(string role, CancellationToken ct)
    {
        var actual = User.FindFirstValue(ClaimTypes.Role)!;
        if (!string.Equals(actual, role, StringComparison.OrdinalIgnoreCase)) return Forbid();
        return Respond(await workflows.Dashboard(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), actual, ct));
    }
}
