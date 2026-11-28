using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = "Admin")]
public sealed class AuditLogsController(AuditLogService auditLogs) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] int? userId, [FromQuery] string? action, CancellationToken ct) =>
        Respond(await auditLogs.List(page, pageSize, userId, action, ct));
}
