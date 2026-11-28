using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/timetable")]
[Authorize(Policy = "Admin")]
public sealed class TimetableController(TimetableManagementService timetable) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? classId, CancellationToken ct) => Respond(await timetable.List(classId, ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TimetableRequest request, CancellationToken ct) => Respond(await timetable.Create(request, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) => Respond(await timetable.Delete(id, ct));
}
