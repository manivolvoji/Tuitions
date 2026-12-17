using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admin: the audit trail of every write request.</summary>
[Route("api/audit-logs")]
[Authorize(Policy = "Admin")]
public sealed class AuditLogController(AuditLogBAL auditLogs) : ApiControllerBase
{
    /// <summary>
    /// GET /api/audit-logs — handled by <see cref="AuditLogBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="userId">Optional user filter.</param>
    /// <param name="action">Optional HTTP method filter.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] int? userId,
        [FromQuery] string? action,
        CancellationToken ct)
        =>
            Respond(await auditLogs.List(page, pageSize, userId, action, ct));
}
