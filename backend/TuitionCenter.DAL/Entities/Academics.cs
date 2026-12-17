namespace TuitionCenter.DAL.Entities;

// Classes, subjects, which teacher teaches what, and the weekly timetable.

public sealed class ClassRoom
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Section { get; set; } = "A";
    public string AcademicYear { get; set; } = "2026-27";
    public int Capacity { get; set; } = 30;
    public int? ClassTeacherId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }
}

public sealed class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

/// <summary>Links a subject to a class ("Class 9 studies Physics").</summary>
public sealed class ClassSubject
{
    public int Id { get; set; }
    public int ClassRoomId { get; set; }
    public int SubjectId { get; set; }
}

/// <summary>
/// A teacher assigned to a class. <see cref="SubjectId"/> is null for a class-level assignment
/// (the teacher looks after the whole class) and set for a subject-level one.
/// </summary>
public sealed class TeacherAssignment
{
    public int Id { get; set; }
    public int TeacherUserId { get; set; }
    public int ClassRoomId { get; set; }
    public int? SubjectId { get; set; }
}

/// <summary>One period in the weekly timetable. DayOfWeek is 0 (Sunday) to 6 (Saturday).</summary>
public sealed class TimetableEntry
{
    public int Id { get; set; }
    public int ClassRoomId { get; set; }
    public int SubjectId { get; set; }
    public int TeacherUserId { get; set; }
    public int DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? Room { get; set; }
    public int PeriodNumber { get; set; }
}
