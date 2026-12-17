namespace TuitionCenter.BAL.Models.Requests;

// ---- Classes, subjects, timetable ----
/// <summary>Body of POST/PUT /api/classes: a class (name, section, academic year, capacity, optional class teacher).</summary>
public record ClassRequest(string Name, string Section, string AcademicYear, int Capacity, int? ClassTeacherId);
/// <summary>Body of POST/PUT /api/subjects and of adding a subject to a class.</summary>
public record SubjectRequest(string Name);
/// <summary>DayOfWeek is 0 (Sunday) to 6 (Saturday).</summary>
public record TimetableRequest(
    int ClassRoomId,
    int SubjectId,
    int TeacherUserId,
    int DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? Room,
    int PeriodNumber);

// ---- Exams ----
/// <summary>Body of POST /api/exams: an exam for a class on a date.</summary>
public record ExamRequest(int ClassRoomId, string Name, DateOnly ExamDate);
/// <summary>Body of adding a paper (subject and maximum marks) to an exam.</summary>
public record ExamSubjectRequest(int SubjectId, decimal MaximumMarks);
/// <summary>Body of saving one student's marks for one exam paper.</summary>
public record MarkRequest(int ExamId, int StudentId, int SubjectId, decimal Marks, string? Remarks);

// ---- Homework and study material ----
/// <summary>Body of POST /api/teacher/homework: homework for a class + subject with a due date.</summary>
public record HomeworkRequest(int ClassRoomId, int SubjectId, string Title, string Description, DateOnly DueDate, string? AttachmentUrl);
/// <summary>Body of POST /api/student/homework/{id}/submit: the answer text and/or an attachment link.</summary>
public record HomeworkSubmissionRequest(string? AttachmentUrl, string? Remarks);
/// <summary>Body of PUT /api/teacher/submissions/{id}/evaluate: marks (0-100) and feedback.</summary>
public record HomeworkEvaluationRequest(decimal Marks, string? Feedback);
/// <summary>Body of POST /api/study-materials: material for a class + subject.</summary>
public record StudyMaterialRequest(
    int ClassRoomId,
    int SubjectId,
    string Title,
    string? Description,
    string ResourceType,
    string ResourceUrl);

// ---- Online classes ----
/// <summary>TeacherUserId is used only when an admin schedules; a teacher always hosts their own class.</summary>
public record OnlineClassRequest(
    int ClassRoomId,
    int SubjectId,
    int? TeacherUserId,
    string Title,
    string? Description,
    string Platform,
    string MeetingUrl,
    string? MeetingId,
    string? Passcode,
    DateTime StartsAtUtc,
    int DurationMinutes,
    string? RecordingUrl);
