namespace TuitionCenter.DAL.Entities;

/// <summary>A student's attendance for one day. Status is Present, Late, Absent or Leave.</summary>
public sealed class AttendanceRecord
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "Present";
    public int? MarkedByUserId { get; set; }
}

/// <summary>
/// A teacher's attendance for one day: self check-in/check-out times, or a status set by an admin.
/// Status is Present, Late, Half day, Absent or Leave.
/// </summary>
public sealed class TeacherAttendance
{
    public long Id { get; set; }
    public int TeacherUserId { get; set; }
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "Present";
    public DateTime? CheckInAtUtc { get; set; }
    public DateTime? CheckOutAtUtc { get; set; }
    public string? Remarks { get; set; }
    public int? MarkedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
