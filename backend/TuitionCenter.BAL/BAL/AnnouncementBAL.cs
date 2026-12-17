using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>Business rules for announcements and the notifications they send.</summary>
public sealed class AnnouncementBAL(
    AnnouncementDAL announcementDal,
    ClassDAL classDal,
    StudentDAL studentDal,
    TeacherDAL teacherDal,
    UserDAL userDal,
    NotificationDAL notificationDal)
{
    /// <summary>
    /// Lists current (not expired) announcements the user may see: all for admins; centre-wide plus their
    /// own class for students; centre-wide plus their assigned classes for teachers.
    /// DAL: StudentDAL.GetStudentByUserId, AnnouncementDAL.ListCurrentAnnouncements* (USP_Tuition_ListCurrentAnnouncements).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(int userId, string role, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var rows = role switch
        {
            "Student" => await announcementDal.ListCurrentAnnouncementsForClass(
                (await studentDal.GetStudentByUserId(userId, activeOnly: false, ct))?.ClassRoomId,
                now,
                ct),
            "Teacher" => await announcementDal.ListCurrentAnnouncementsForTeacher(userId, now, ct),
            _ => await announcementDal.ListCurrentAnnouncements(now, ct)
        };
        return ApiReply.Create(200, "Announcements loaded", rows);
    }

    /// <summary>
    /// Publishes an announcement and notifies its audience: the class's students and teachers, or every active
    /// student and teacher when it is centre-wide.
    /// Validations: title 1-160 characters; message 1-5000 characters; expiry not in the past; an optional class
    /// must be active; a teacher must pick a class they are assigned to (403).
    /// DAL: ClassDAL.IsClassActive, TeacherDAL.IsAssignedToClass, AnnouncementDAL.InsertAnnouncement
    /// (USP_Tuition_InsertAnnouncement), StudentDAL.ListActiveStudentUserIdsInClass, TeacherDAL.ListTeacherIdsForClass,
    /// UserDAL.ListActiveStudentAndTeacherIds, UserDAL.ListUserRoles, NotificationDAL.InsertNotifications.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, title, message, class, created time and expiry.</returns>
    public async Task<ServiceResult> Publish(int userId, string role, AnnouncementRequest request, CancellationToken ct)
    {
        var title = request.Title?.Trim();
        var message = request.Message?.Trim();
        if (string.IsNullOrWhiteSpace(title)
            || title.Length > 160
            || string.IsNullOrWhiteSpace(message)
            || message.Length > 5000
            || request.ExpiryDate < DateTime.UtcNow)
            return ApiReply.Fail(400, "Enter a title, message, and valid expiry date");
        if (request.ClassRoomId.HasValue && !await classDal.IsClassActive(request.ClassRoomId.Value, ct))
            return ApiReply.Fail(400, "Select an active class");
        if (role == "Teacher"
            && (!request.ClassRoomId.HasValue || !await teacherDal.IsAssignedToClass(userId, request.ClassRoomId.Value, ct)))
            return ApiReply.Fail(403, "Teachers can only announce to their assigned classes");

        var item = new Announcement
        {
            Title = title,
            Message = message,
            ClassRoomId = request.ClassRoomId,
            ExpiryDate = request.ExpiryDate,
            CreatedByUserId = userId,
        };
        await announcementDal.InsertAnnouncement(item, ct);

        var recipientIds = request.ClassRoomId is int classId
            ? (await studentDal.ListActiveStudentUserIdsInClass(
                classId,
                ct)).Concat(await teacherDal.ListTeacherIdsForClass(classId, ct)).Distinct().ToList()
            : await userDal.ListActiveStudentAndTeacherIds(ct);
        List<Notification> notifications = recipientIds.Count == 0 ? [] : (await userDal.ListUserRoles(recipientIds, ct))
            .Select(r => new Notification
            {
                RecipientUserId = r.Id,
                Type = "Announcement",
                Title = item.Title,
                Message = item.Message,
                Link = "/" + r.Role.ToLowerInvariant() + "/announcements",
            })
            .ToList();
        await notificationDal.InsertNotifications(notifications, ct);

        return ApiReply.Create(201, "Announcement published", new
        {
            item.Id,
            item.Title,
            item.Message,
            item.ClassRoomId,
            item.CreatedDate,
            item.ExpiryDate,
        });
    }
}
