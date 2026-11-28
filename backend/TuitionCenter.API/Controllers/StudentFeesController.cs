using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/fees")]
[Authorize(Policy = "Student")]
public sealed class StudentFeesController(StudentPortalService portal) : ApiControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Respond(await portal.Fees(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), ct));
}
