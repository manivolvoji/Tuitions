namespace TuitionCenter.DAL.Entities;

// Announcements, per-user notifications and the audit trail.

/// <summary>A notice for everyone (ClassRoomId null) or for one class.</summary>
public sealed class Announcement
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public int? ClassRoomId { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiryDate { get; set; }
    public int CreatedByUserId { get; set; }
}

/// <summary>A message shown in one user's notification bell.</summary>
public sealed class Notification
{
    public long Id { get; set; }
    public int RecipientUserId { get; set; }
    public string Type { get; set; } = "Announcement";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
}

/// <summary>One write request (POST/PUT/PATCH/DELETE) recorded by the audit middleware.</summary>
public sealed class AuditLog
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public string? EntityId { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public string? Details { get; set; }
}
