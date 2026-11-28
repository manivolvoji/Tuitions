using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/teachers")]
[Authorize(Policy = "Admin")]
public sealed class TeachersController(TeacherManagementService teachers) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await teachers.List(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TeacherRequest request, CancellationToken ct) => Respond(await teachers.Create(request, ct));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] TeacherUpdateRequest request, CancellationToken ct) => Respond(await teachers.Update(id, request, ct));

    [HttpPatch("{id:int}/active")]
    public async Task<IActionResult> SetActive(int id, [FromQuery] bool active, CancellationToken ct) => Respond(await teachers.SetActive(id, active, ct));

    [HttpGet("{id:int}/assignments")]
    public async Task<IActionResult> GetAssignments(int id, CancellationToken ct) => Respond(await teachers.GetAssignments(id, ct));

    [HttpPost("{id:int}/assignments")]
    public async Task<IActionResult> AddAssignment(int id, [FromBody] TeacherAssignmentRequest request, CancellationToken ct) => Respond(await teachers.AddAssignment(id, request, ct));

    [HttpDelete("{id:int}/assignments/{assignmentId:int}")]
    public async Task<IActionResult> RemoveAssignment(int id, int assignmentId, CancellationToken ct) => Respond(await teachers.RemoveAssignment(id, assignmentId, ct));
}
