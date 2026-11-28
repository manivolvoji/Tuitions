using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/results")]
[Authorize(Policy = "AdminOrTeacher")]
public sealed class ResultsController(ExaminationService examinations) : ApiControllerBase
{
    [HttpPost("marks")]
    public async Task<IActionResult> RecordMarks([FromBody] MarkRequest request, CancellationToken ct) => Respond(await examinations.RecordMark(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), User.FindFirstValue(ClaimTypes.Role)!, request, ct));
}
