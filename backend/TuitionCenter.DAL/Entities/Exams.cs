namespace TuitionCenter.DAL.Entities;

/// <summary>An examination for one class. Students see it only after it is published.</summary>
public sealed class Exam
{
    public int Id { get; set; }
    public int ClassRoomId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly ExamDate { get; set; }
    public bool IsPublished { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}

/// <summary>A subject paper inside an exam, with its maximum marks.</summary>
public sealed class ExamSubject
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public int SubjectId { get; set; }
    public decimal MaximumMarks { get; set; }
}

/// <summary>Marks a student scored in one subject of one exam.</summary>
public sealed class StudentMark
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public int StudentId { get; set; }
    public int SubjectId { get; set; }
    public decimal Marks { get; set; }
    public string? Remarks { get; set; }
}
