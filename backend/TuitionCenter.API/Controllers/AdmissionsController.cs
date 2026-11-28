using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/admissions")]
[Authorize(Policy = "Admin")]
public sealed class AdmissionsController(EnquiryService enquiries) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await enquiries.Admissions(ct));
}
