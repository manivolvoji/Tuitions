using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/classes")]
public sealed class ClassesController(ClassManagementService classes, CoreWorkflowService workflows) : ApiControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await classes.List(ct));

    [HttpGet("{classId:int}/subjects")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Subjects(int classId, CancellationToken ct) => Respond(await workflows.ClassSubjects(classId, ct));

    [HttpPost("{classId:int}/subjects")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> AddSubject(int classId, [FromBody] SubjectRequest request, CancellationToken ct) => Respond(await workflows.AddClassSubject(classId, request, ct));

    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] ClassRequest request, CancellationToken ct) => Respond(await classes.Create(request, ct));

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] ClassRequest request, CancellationToken ct) => Respond(await classes.Update(id, request, ct));

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct) => Respond(await classes.Deactivate(id, ct));
}
