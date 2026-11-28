using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/enquiries")]
public sealed class EnquiriesController(EnquiryService enquiries) : ApiControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Create([FromBody] EnquiryRequest request, CancellationToken ct) => Respond(await enquiries.Create(request, ct));

    [HttpGet]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await enquiries.List(ct));

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> SetStatus(int id, [FromQuery] string status, CancellationToken ct) => Respond(await enquiries.SetStatus(id, status, ct));

    [HttpPost("{id:int}/approve")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Approve(int id, [FromBody] ApproveAdmissionRequest request, CancellationToken ct) =>
        Respond(await enquiries.Approve(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id, request, ct));
}
