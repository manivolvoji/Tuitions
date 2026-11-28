using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/study-materials")]
[Authorize]
public sealed class StudyMaterialsController(StudyMaterialService materials) : ApiControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? classId, [FromQuery] int? subjectId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Respond(await materials.List(UserId, Role, classId, subjectId, page, pageSize, ct));

    [HttpPost]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Create([FromBody] StudyMaterialRequest request, CancellationToken ct) => Respond(await materials.Create(UserId, Role, request, ct));

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct) => Respond(await materials.Deactivate(UserId, Role, id, ct));
}
