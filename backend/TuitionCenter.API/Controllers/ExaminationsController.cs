using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/exams")]
[Authorize]
public sealed class ExaminationsController(ExaminationService examinations) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await examinations.List(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), User.FindFirstValue(ClaimTypes.Role)!, ct));

    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] ExamRequest request, CancellationToken ct) => Respond(await examinations.Create(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), request, ct));

    [HttpPost("{id:int}/subjects")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> AddSubject(int id, [FromBody] ExamSubjectRequest request, CancellationToken ct) => Respond(await examinations.AddSubject(id, request, ct));

    [HttpPut("{id:int}/publish")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Publish(int id, CancellationToken ct) => Respond(await examinations.Publish(id, ct));
}
