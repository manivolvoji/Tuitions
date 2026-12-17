using TuitionCenter.BAL.Common;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>The audit trail: who changed what. Every POST/PUT/PATCH/DELETE is recorded by the API's audit middleware.</summary>
public sealed class AuditLogBAL(AuditLogDAL auditLogDal)
{
    /// <summary>
    /// One page of audit events (default 50, at most 200), newest first.
    /// Validation: the action filter is trimmed and upper-cased (an HTTP method).
    /// DAL: AuditLogDAL.ListAuditLogs (USP_Tuition_ListAuditLogs).
    /// </summary>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="action">Optional HTTP method filter.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(int? page, int? pageSize, int? userId, string? action, CancellationToken ct)
    {
        var paging = Paging.From(page, pageSize, defaultSize: 50, maxSize: 200);
        var normalisedAction = string.IsNullOrWhiteSpace(action) ? null : action.Trim().ToUpperInvariant();
        var result = await auditLogDal.ListAuditLogs(userId, normalisedAction, paging.Skip, paging.PageSize, ct);
        return ApiReply.Create(200, "Audit events loaded", new
        {
            items = result.Items,
            total = result.Total,
            page = paging.Page,
            pageSize = paging.PageSize,
        });
    }

    /// <summary>
    /// Saves one audit event for an HTTP write request. Paths are cut to 255 characters and ids to 100.
    /// DAL: AuditLogDAL.InsertAuditLog (USP_Tuition_InsertAuditLog).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The request path.</param>
    /// <param name="entityId">The id in the path, if any.</param>
    /// <param name="statusCode">The HTTP status code of the response.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task RecordRequestAsync(int? userId, string method, string? path, string? entityId, int statusCode, CancellationToken ct) =>
        auditLogDal.InsertAuditLog(new AuditLog
        {
            UserId = userId,
            Action = method,
            Entity = path is { Length: > 0 } ? path[..Math.Min(path.Length, 255)] : "unknown",
            EntityId = entityId is { Length: > 100 } ? entityId[..100] : entityId,
            Details = $"HTTP {statusCode}",
            CreatedDate = DateTime.UtcNow
        }, ct);
}
