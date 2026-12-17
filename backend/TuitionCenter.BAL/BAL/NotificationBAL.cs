using TuitionCenter.BAL.Common;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>Business rules for the signed-in user's notification bell.</summary>
public sealed class NotificationBAL(NotificationDAL notificationDal)
{
    /// <summary>
    /// Lists the user's notifications, newest first, with the unread count.
    /// DAL: NotificationDAL.ListNotifications (USP_Tuition_ListNotifications),
    /// NotificationDAL.CountUnreadNotifications (USP_Tuition_CountUnreadNotifications).
    /// </summary>
    /// <param name="unreadOnly">True to list unread notifications only.</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with items, total, unread, page and pageSize.</returns>
    public async Task<ServiceResult> List(int userId, bool? unreadOnly, int? page, int? pageSize, CancellationToken ct)
    {
        var paging = Paging.From(page, pageSize);
        var result = await notificationDal.ListNotifications(userId, unreadOnly == true, paging.Skip, paging.PageSize, ct);
        var unread = await notificationDal.CountUnreadNotifications(userId, ct);
        return ApiReply.Create(200, "Notifications loaded", new
        {
            items = result.Items,
            total = result.Total,
            unread,
            page = paging.Page,
            pageSize = paging.PageSize,
        });
    }

    /// <summary>
    /// Marks one notification read (an already-read one keeps its first read time).
    /// Validation: the notification must belong to the user (404).
    /// DAL: NotificationDAL.GetNotification, NotificationDAL.MarkNotificationRead (USP_Tuition_MarkNotificationRead).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with id and read time.</returns>
    public async Task<ServiceResult> MarkRead(int userId, long id, CancellationToken ct)
    {
        var notification = await notificationDal.GetNotification(id, userId, ct);
        if (notification is null) return ApiReply.Fail(404, "Notification not found");
        if (notification.ReadAtUtc is null)
        {
            notification.ReadAtUtc = DateTime.UtcNow;
            await notificationDal.MarkNotificationRead(id, userId, notification.ReadAtUtc.Value, ct);
        }
        return ApiReply.Create(200, "Notification marked as read", new { notification.Id, notification.ReadAtUtc });
    }

    /// <summary>
    /// Marks all of the user's unread notifications read.
    /// DAL: NotificationDAL.MarkAllNotificationsRead (USP_Tuition_MarkAllNotificationsRead).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the number updated.</returns>
    public async Task<ServiceResult> MarkAllRead(int userId, CancellationToken ct)
    {
        var updated = await notificationDal.MarkAllNotificationsRead(userId, DateTime.UtcNow, ct);
        return ApiReply.Create(200, "Notifications marked as read", new { updated });
    }
}
