namespace TuitionCenter.DAL.Entities;

// Homework, student submissions and shared study material.

public sealed class Homework
{
    public int Id { get; set; }
    public int ClassRoomId { get; set; }
    public int SubjectId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateOnly DueDate { get; set; }
    public string? AttachmentUrl { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}

/// <summary>A student's answer to a homework. Status is Submitted or Evaluated.</summary>
public sealed class HomeworkSubmission
{
    public int Id { get; set; }
    public int HomeworkId { get; set; }
    public int StudentId { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public string? AttachmentUrl { get; set; }
    public string? Remarks { get; set; }
    public decimal? Marks { get; set; }
    public string? Feedback { get; set; }
    public string Status { get; set; } = "Submitted";
}

/// <summary>Notes, documents or video links shared with a class for a subject.</summary>
public sealed class StudyMaterial
{
    public long Id { get; set; }
    public int ClassRoomId { get; set; }
    public int SubjectId { get; set; }
    public int UploadedByUserId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string ResourceType { get; set; } = "Document";
    public string ResourceUrl { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}
