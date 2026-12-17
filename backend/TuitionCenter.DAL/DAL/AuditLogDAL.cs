using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for the audit log of write requests.
/// Procedures: StoredProcedures/10_Reports.sql.
/// </summary>
public sealed class AuditLogDAL(DbHelper db)
{
    /// <summary>Saves one audit event. Procedure: USP_Tuition_InsertAuditLog.</summary>
    /// <param name="entry">The audit row to insert.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertAuditLog(AuditLog entry, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_InsertAuditLog",
            ct,
            Db.In("p_UserId", entry.UserId),
            Db.In("p_Action", entry.Action),
            Db.In("p_Entity", entry.Entity),
            Db.In("p_EntityId", entry.EntityId),
            Db.In("p_Details", entry.Details),
            Db.In("p_CreatedDate", entry.CreatedDate));

    /// <summary>
    /// One page of audit events, newest first, optionally for one user and one action.
    /// Procedure: USP_Tuition_ListAuditLogs (returns the total, then the page).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="action">Optional HTTP method filter.</param>
    /// <param name="skip">Rows to skip (from paging).</param>
    /// <param name="take">Rows to return at most.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total number of matching rows and the rows of the requested page.</returns>
    public async Task<PagedResponse<AuditLogResponse>> ListAuditLogs(int? userId, string? action, int skip, int take, CancellationToken ct)
    {
        var (total, rows) = await db.QueryPageAsync(
            "USP_Tuition_ListAuditLogs",
            r => new AuditLogResponse(
                r.Long("Id"),
                r.NullableInt("UserId"),
                r.NullableStr("Actor"),
                r.Str("Action"),
                r.Str("Entity"),
                r.NullableStr("EntityId"),
                r.NullableStr("Details"),
                r.DateTime("CreatedDate")),
            ct,
            Db.In("p_UserId", userId),
            Db.In("p_Action", action),
            Db.In("p_Skip", skip),
            Db.In("p_Take", take));
        return new PagedResponse<AuditLogResponse>(total, rows);
    }
}
