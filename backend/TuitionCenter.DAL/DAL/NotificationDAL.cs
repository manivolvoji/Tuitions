using System.Text.Json;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for in-app notifications (tuition_notifications).
/// Procedures: StoredProcedures/05_Notifications.sql.
/// </summary>
public sealed class NotificationDAL(DbHelper db)
{
    /// <summary>
    /// Sends the same notification to each user in the list (one row each; nothing happens for an empty list).
    /// Procedure: USP_Tuition_InsertNotifications.
    /// </summary>
    /// <param name="userIds">Recipients' user ids.</param>
    /// <param name="type">Category shown in the bell, e.g. UpcomingExam, FeeReminder, Homework.</param>
    /// <param name="link">Page the notification opens, or null.</param>
    /// <param name="title">The notification title.</param>
    /// <param name="message">The message text.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertNotifications(
        IReadOnlyCollection<int> userIds,
        string type,
        string title,
        string message,
        string? link,
        CancellationToken ct)
    {
        if (userIds.Count == 0) return;
        await db.ExecuteAsync(
            "USP_Tuition_InsertNotifications",
            ct,
            Db.In("p_UserIds", JsonSerializer.Serialize(userIds)),
            Db.In("p_Type", type),
            Db.In("p_Title", title),
            Db.In("p_Message", message),
            Db.In("p_Link", link),
            Db.In("p_CreatedAtUtc", DateTime.UtcNow));
    }

    /// <summary>
    /// Sends the same notification to each user, inside another module's transaction, so the change and its
    /// notifications are saved together (nothing happens for an empty list).
    /// Procedure: USP_Tuition_InsertNotifications.
    /// </summary>
    /// <param name="tx">The open transaction to run in.</param>
    /// <param name="userIds">The users to notify.</param>
    /// <param name="type">The notification type (for example Homework).</param>
    /// <param name="title">The notification title.</param>
    /// <param name="message">The message text.</param>
    /// <param name="link">The page the notification opens (optional).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    internal static async Task InsertNotifications(
        DbTransactionContext tx,
        IReadOnlyCollection<int> userIds,
        string type,
        string title,
        string message,
        string? link,
        CancellationToken ct)
    {
        if (userIds.Count == 0) return;
        await tx.ExecuteAsync(
            "USP_Tuition_InsertNotifications",
            ct,
            Db.In("p_UserIds", JsonSerializer.Serialize(userIds)),
            Db.In("p_Type", type),
            Db.In("p_Title", title),
            Db.In("p_Message", message),
            Db.In("p_Link", link),
            Db.In("p_CreatedAtUtc", DateTime.UtcNow));
    }

    /// <summary>
    /// Inserts notifications that differ per recipient (for example a different link per role), in one transaction.
    /// Procedure: USP_Tuition_InsertNotifications (once per notification).
    /// </summary>
    /// <param name="notifications">The notifications to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertNotifications(IReadOnlyCollection<Notification> notifications, CancellationToken ct)
    {
        if (notifications.Count == 0) return;
        await db.InTransactionAsync(
            async tx =>
            {
                foreach (var n in notifications)
                    await tx.ExecuteAsync(
                        "USP_Tuition_InsertNotifications",
                        ct,
                        Db.In("p_UserIds", $"[{n.RecipientUserId}]"),
                        Db.In("p_Type", n.Type),
                        Db.In("p_Title", n.Title),
                        Db.In("p_Message", n.Message),
                        Db.In("p_Link", n.Link),
                        Db.In("p_CreatedAtUtc", n.CreatedAtUtc));
                return true;
            },
            ct);
    }

    /// <summary>
    /// One page of a user's notifications, newest first.
    /// Procedure: USP_Tuition_ListNotifications (returns the total, then the page).
    /// </summary>
    /// <param name="unreadOnly">True to list unread notifications only.</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="skip">Rows to skip (from paging).</param>
    /// <param name="take">Rows to return at most.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total number of matching rows and the rows of the requested page.</returns>
    public async Task<PagedResponse<NotificationResponse>> ListNotifications(
        int userId,
        bool unreadOnly,
        int skip,
        int take,
        CancellationToken ct)
    {
        var (total, items) = await db.QueryPageAsync(
            "USP_Tuition_ListNotifications",
            r => new NotificationResponse(
                r.Long("Id"),
                r.Str("Type"),
                r.Str("Title"),
                r.Str("Message"),
                r.NullableStr("Link"),
                r.DateTime("CreatedAtUtc"),
                r.NullableDateTime("ReadAtUtc"),
                r.Bool("IsRead")),
            ct,
            Db.In("p_UserId", userId),
            Db.In("p_UnreadOnly", unreadOnly),
            Db.In("p_Skip", skip),
            Db.In("p_Take", take));
        return new PagedResponse<NotificationResponse>(total, items);
    }

    /// <summary>Number of a user's unread notifications. Procedure: USP_Tuition_CountUnreadNotifications.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of matching rows.</returns>
    public async Task<int> CountUnreadNotifications(int userId, CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync("USP_Tuition_CountUnreadNotifications", ct, Db.In("p_UserId", userId)));

    /// <summary>
    /// One notification, only when it belongs to the user.
    /// Procedure: USP_Tuition_GetNotification.
    /// </summary>
    /// <param name="notificationId">The notification id.</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The notification, or null.</returns>
    public Task<Notification?> GetNotification(long notificationId, int userId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetNotification", r => new Notification
        {
            Id = r.Long("Id"),
            RecipientUserId = r.Int("RecipientUserId"),
            Type = r.Str("Type"),
            Title = r.Str("Title"),
            Message = r.Str("Message"),
            Link = r.NullableStr("Link"),
            CreatedAtUtc = r.DateTime("CreatedAtUtc"),
            ReadAtUtc = r.NullableDateTime("ReadAtUtc"),
        }, ct, Db.In("p_NotificationId", notificationId), Db.In("p_UserId", userId));

    /// <summary>
    /// Marks one notification read; an already-read notification keeps its first read time.
    /// Procedure: USP_Tuition_MarkNotificationRead.
    /// </summary>
    /// <param name="notificationId">The notification id.</param>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="readAtUtc">The time to record as read (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task MarkNotificationRead(long notificationId, int userId, DateTime readAtUtc, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_MarkNotificationRead",
            ct,
            Db.In("p_NotificationId", notificationId),
            Db.In("p_UserId", userId),
            Db.In("p_ReadAtUtc", readAtUtc));

    /// <summary>
    /// Marks every unread notification of a user read.
    /// Procedure: USP_Tuition_MarkAllNotificationsRead.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="readAtUtc">The time to record as read (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The number of notifications marked.</returns>
    public async Task<int> MarkAllNotificationsRead(int userId, DateTime readAtUtc, CancellationToken ct) =>
        Convert.ToInt32(await db.ScalarAsync(
            "USP_Tuition_MarkAllNotificationsRead",
            ct,
            Db.In("p_UserId", userId),
            Db.In("p_ReadAtUtc", readAtUtc)));
}
