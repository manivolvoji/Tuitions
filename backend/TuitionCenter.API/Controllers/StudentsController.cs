using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[Route("api/students")]
public sealed class StudentsController(StudentService students, CoreWorkflowService workflows) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? search, [FromQuery] int? classId, CancellationToken ct) => Respond(await workflows.ListStudents(page, pageSize, search, classId, ct));

    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateStudentRequest request, CancellationToken cancellationToken) =>
        Respond(await students.Create(request, cancellationToken));

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken) => Respond(await students.Get(id, cancellationToken));

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateStudentRequest request, CancellationToken cancellationToken) => Respond(await students.Update(id, request, cancellationToken));

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken) => Respond(await students.Deactivate(id, cancellationToken));
}
