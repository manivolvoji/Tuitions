using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/subjects")]
public sealed class SubjectsController(SubjectManagementService subjects) : ApiControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await subjects.List(ct));

    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] SubjectRequest request, CancellationToken ct) => Respond(await subjects.Create(request, ct));

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] SubjectRequest request, CancellationToken ct) => Respond(await subjects.Update(id, request, ct));

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct) => Respond(await subjects.Deactivate(id, ct));
}
