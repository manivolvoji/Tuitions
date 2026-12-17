namespace TuitionCenter.DAL.Entities;

/// <summary>A live class held on Google Meet, Zoom, Teams, Jitsi or another https link.</summary>
public sealed class OnlineClass
{
    public long Id { get; set; }
    public int ClassRoomId { get; set; }
    public int SubjectId { get; set; }
    public int TeacherUserId { get; set; }
    public int CreatedByUserId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Platform { get; set; } = "Google Meet";
    public string MeetingUrl { get; set; } = "";
    public string? MeetingId { get; set; }
    public string? Passcode { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public int DurationMinutes { get; set; } = 60;
    /// <summary>"Scheduled" or "Cancelled". Live/Completed is worked out from the time.</summary>
    public string Status { get; set; } = "Scheduled";
    public string? RecordingUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Recorded when a student presses Join on an online class.</summary>
public sealed class OnlineClassAttendance
{
    public long Id { get; set; }
    public long OnlineClassId { get; set; }
    public int StudentId { get; set; }
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
}
