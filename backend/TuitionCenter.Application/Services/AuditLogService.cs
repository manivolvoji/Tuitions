using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class AuditLogService(IRepository<AuditLog> logs, IRepository<AppUser> users)
{
    public async Task<ServiceResult> List(int? page, int? pageSize, int? userId, string? action, CancellationToken ct)
    {
        var query = logs.Query.AsNoTracking();
        if (userId.HasValue) query = query.Where(x => x.UserId == userId);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(x => x.Action == action.Trim().ToUpperInvariant());
        var total = await query.CountAsync(ct);
        var currentPage = Math.Max(1, page ?? 1); var size = Math.Clamp(pageSize ?? 50, 1, 200);
        var rows = await query.OrderByDescending(x => x.CreatedDate).Skip((currentPage - 1) * size).Take(size)
            .Select(x => new { x.Id, x.UserId, Actor = users.Query.Where(u => u.Id == x.UserId).Select(u => u.Email).FirstOrDefault(), x.Action, x.Entity, x.EntityId, x.Details, x.CreatedDate })
            .ToListAsync(ct);
        return ApiReply.Create(200, "Audit events loaded", new { items = rows, total, page = currentPage, pageSize = size });
    }
}
