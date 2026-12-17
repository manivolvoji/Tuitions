namespace TuitionCenter.DAL.Models;

// ---- Classes ----
/// <summary>A class in the admin class list.</summary>
public sealed record ClassListResponse(
    int Id,
    string Name,
    string Section,
    string AcademicYear,
    int Capacity,
    int? ClassTeacherId,
    int Students);
/// <summary>A class's id, name, section and academic year.</summary>
public sealed record ClassSummaryResponse(int Id, string Name, string Section, string AcademicYear);

// ---- Teacher assignments ----
/// <summary>One of a teacher's class (and subject) assignments.</summary>
public sealed record TeacherAssignmentResponse(
    int Id,
    int TeacherUserId,
    int ClassRoomId,
    string ClassName,
    string Section,
    int? SubjectId,
    string SubjectName);
/// <summary>A class + subject a teacher teaches (teacher portal).</summary>
public sealed record TeacherClassResponse(
    int Id,
    int ClassRoomId,
    string ClassName,
    string Section,
    string AcademicYear,
    int SubjectId,
    string Subject);

// ---- Timetable ----
/// <summary>A timetable period with class, subject and teacher names (admin view).</summary>
public sealed record TimetableResponse(
    int Id,
    int ClassRoomId,
    string ClassName,
    string Section,
    int TeacherUserId,
    int SubjectId,
    string Subject,
    int DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? Room,
    int PeriodNumber);
/// <summary>A timetable period as a student sees it.</summary>
public sealed record StudentTimetableResponse(
    int Id,
    int ClassRoomId,
    string Subject,
    string Teacher,
    int DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? Room,
    int PeriodNumber);
/// <summary>A timetable period as a teacher sees it.</summary>
public sealed record TeacherTimetableResponse(
    int Id,
    int ClassRoomId,
    string ClassName,
    string Section,
    string Subject,
    int DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? Room,
    int PeriodNumber);

// ---- Exams and results ----
/// <summary>An exam with its class.</summary>
public sealed record ExamResponse(
    int Id,
    int ClassRoomId,
    string ClassName,
    string Section,
    string Name,
    DateOnly ExamDate,
    bool IsPublished,
    DateTime CreatedDate);
/// <summary>One subject paper of an exam: its maximum marks and the class the exam belongs to.</summary>
public sealed record ExamPaperResponse(decimal MaximumMarks, int ClassRoomId);
/// <summary>A student's marks for one paper of a published exam.</summary>
public sealed record StudentResultResponse(
    string Exam,
    DateOnly ExamDate,
    decimal Marks,
    string? Remarks,
    string Subject,
    decimal MaximumMarks);

// ---- Homework ----
/// <summary>A student's own submission for a homework.</summary>
public sealed record SubmissionSummaryResponse(
    int Id,
    DateTime SubmittedAt,
    string Status,
    string? Remarks,
    string? AttachmentUrl,
    decimal? Marks,
    string? Feedback);
/// <summary>A homework as the student sees it, with their own submission (if any) and a status of Submitted, Overdue or Pending.</summary>
public sealed record StudentHomeworkResponse(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    string? AttachmentUrl,
    string Subject,
    DateTime CreatedDate,
    SubmissionSummaryResponse? Submission,
    string Status);
/// <summary>A homework as its teacher sees it.</summary>
public sealed record TeacherHomeworkResponse(
    int Id,
    int ClassRoomId,
    string ClassName,
    int SubjectId,
    string Subject,
    string Title,
    string Description,
    DateOnly DueDate,
    string? AttachmentUrl,
    DateTime CreatedDate);
/// <summary>A student's submission as the teacher sees it.</summary>
public sealed record SubmissionResponse(
    int Id,
    int StudentId,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    DateTime SubmittedAt,
    string? AttachmentUrl,
    string? Remarks,
    decimal? Marks,
    string? Feedback,
    string Status);

// ---- Study material ----
/// <summary>Filters for the study material list. The two "VisibleTo" values limit rows to what a student or teacher may see.</summary>
public sealed record StudyMaterialFilter(int? VisibleToClassId, int? VisibleToTeacherId, int? ClassId, int? SubjectId);
/// <summary><see cref="Name"/> is the class name.</summary>
public sealed record StudyMaterialResponse(
    long Id,
    int ClassRoomId,
    string Name,
    string Section,
    int SubjectId,
    string Subject,
    string Title,
    string Description,
    string ResourceType,
    string ResourceUrl,
    DateTime CreatedAtUtc,
    int UploadedByUserId);

// ---- Online classes ----
/// <summary>
/// Which online classes to list. Set StudentClassId for a student (only their class) or TeacherId
/// for a teacher (classes they host or teach); leave both null for an admin.
/// </summary>
public sealed record OnlineClassFilter(int? StudentClassId, int? TeacherId, int? ClassId, bool Upcoming, DateTime NowUtc);
/// <summary>An online class with class, subject and teacher names.</summary>
public sealed record OnlineClassResponse(
    long Id,
    int ClassRoomId,
    string ClassName,
    string Section,
    int SubjectId,
    string Subject,
    int TeacherUserId,
    string TeacherName,
    string Title,
    string? Description,
    string Platform,
    string MeetingUrl,
    string? MeetingId,
    string? Passcode,
    DateTime StartsAtUtc,
    int DurationMinutes,
    string Status,
    string? RecordingUrl);
/// <summary>An existing class near a proposed time, used for clash checks.</summary>
public sealed record OnlineClassSlotResponse(int TeacherUserId, DateTime StartsAtUtc, int DurationMinutes, string Title);
