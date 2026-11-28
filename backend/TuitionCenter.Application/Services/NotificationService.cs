using Microsoft.EntityFrameworkCore;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class NotificationService(IRepository<Notification> notifications)
{
    public async Task<ServiceResult> List(int userId, bool? unreadOnly, int? page, int? pageSize, CancellationToken ct)
    {
        var query = notifications.Query.AsNoTracking().Where(n => n.RecipientUserId == userId);
        if (unreadOnly == true) query = query.Where(n => n.ReadAtUtc == null);
        var total = await query.CountAsync(ct); var currentPage = Math.Max(page ?? 1, 1); var size = Math.Clamp(pageSize ?? 20, 1, 100);
        var rows = await query.OrderByDescending(n => n.CreatedAtUtc).Skip((currentPage - 1) * size).Take(size)
            .Select(n => new { n.Id, n.Type, n.Title, n.Message, n.Link, n.CreatedAtUtc, n.ReadAtUtc, isRead = n.ReadAtUtc != null }).ToListAsync(ct);
        var unread = await notifications.Query.CountAsync(n => n.RecipientUserId == userId && n.ReadAtUtc == null, ct);
        return ApiReply.Create(200, "Notifications loaded", new { items = rows, total, unread, page = currentPage, pageSize = size });
    }

    public async Task<ServiceResult> MarkRead(int userId, long id, CancellationToken ct)
    {
        var notification = await notifications.Query.SingleOrDefaultAsync(n => n.Id == id && n.RecipientUserId == userId, ct);
        if (notification is null) return ApiReply.Create(404, "Notification not found", success: false);
        notification.ReadAtUtc ??= DateTime.UtcNow; await notifications.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Notification marked as read", new { notification.Id, notification.ReadAtUtc });
    }

    public async Task<ServiceResult> MarkAllRead(int userId, CancellationToken ct)
    {
        var rows = await notifications.Query.Where(n => n.RecipientUserId == userId && n.ReadAtUtc == null).ToListAsync(ct);
        foreach (var row in rows) row.ReadAtUtc = DateTime.UtcNow;
        if (rows.Count > 0) await notifications.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Notifications marked as read", new { updated = rows.Count });
    }
}
