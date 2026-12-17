namespace TuitionCenter.DAL.Models;

// ---- Attendance ----
/// <summary>One day of a student's attendance.</summary>
public sealed record AttendanceDayResponse(DateOnly Date, string Status);
/// <summary>One day of attendance for one of several students.</summary>
public sealed record StudentAttendanceDayResponse(int StudentId, DateOnly Date, string Status);
/// <summary>A saved attendance mark and the name of whoever marked it.</summary>
public sealed record AttendanceMarkResponse(int Id, int StudentId, string Status, string? MarkedBy);

// ---- Fees ----
/// <summary>A fee structure with its class.</summary>
public sealed record FeeStructureResponse(
    int Id,
    int ClassRoomId,
    string ClassName,
    string Section,
    string Name,
    decimal Amount,
    string Frequency,
    DateOnly? DueDate,
    bool IsActive);
/// <summary>A fee of the student's class (student portal).</summary>
public sealed record ClassFeeResponse(string Name, decimal Amount, string Frequency, DateOnly? DueDate);
/// <summary>An invoice in the admin list with the amount paid so far.</summary>
public sealed record InvoiceResponse(
    int Id,
    int StudentId,
    string AdmissionNumber,
    string Student,
    string InvoiceNumber,
    string BillingPeriod,
    string Fee,
    decimal AmountDue,
    DateOnly DueDate,
    string Status);
/// <summary>An invoice as the student sees it, with the amount paid.</summary>
public sealed record StudentInvoiceResponse(
    int Id,
    string InvoiceNumber,
    string BillingPeriod,
    string FeeName,
    decimal AmountDue,
    DateOnly DueDate,
    string Status,
    decimal Paid);
/// <summary>A payment in the admin list.</summary>
public sealed record PaymentResponse(
    int Id,
    int StudentId,
    string Student,
    decimal Amount,
    string Month,
    string Method,
    string ReceiptNumber,
    DateTime PaidAt);
/// <summary>A payment as the student sees it.</summary>
public sealed record StudentPaymentResponse(
    decimal Amount,
    string Month,
    string Method,
    string ReceiptNumber,
    DateTime PaidAt,
    int? StudentFeeId);

// ---- Communication ----
/// <summary>A current announcement.</summary>
public sealed record AnnouncementResponse(
    int Id,
    string Title,
    string Message,
    int? ClassRoomId,
    DateTime CreatedDate,
    DateTime? ExpiryDate);
/// <summary>A notification in the user's list.</summary>
public sealed record NotificationResponse(
    long Id,
    string Type,
    string Title,
    string Message,
    string? Link,
    DateTime CreatedAtUtc,
    DateTime? ReadAtUtc,
    bool IsRead);
/// <summary>An audit event with the acting user's e-mail.</summary>
public sealed record AuditLogResponse(
    long Id,
    int? UserId,
    string? Actor,
    string Action,
    string Entity,
    string? EntityId,
    string? Details,
    DateTime CreatedDate);

// ---- Reports ----
/// <summary>An active class and its number of active students.</summary>
public sealed record ClassEnrollmentResponse(string Name, string Section, int Enrolled);
/// <summary>A row of students.csv.</summary>
public sealed record StudentReportResponse(
    string AdmissionNumber,
    string FirstName,
    string LastName,
    string Email,
    string ClassName,
    string Section,
    string? ParentName,
    string? ParentPhone,
    string? ParentEmail);
/// <summary>A row of fee-payments.csv.</summary>
public sealed record PaymentReportResponse(
    string ReceiptNumber,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    decimal Amount,
    string Month,
    string Method,
    DateTime PaidAt);
/// <summary>A row of teachers.csv.</summary>
public sealed record TeacherReportResponse(
    string? EmployeeNumber,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? Specialization,
    bool IsActive);
/// <summary>A row of attendance-report.csv.</summary>
public sealed record AttendanceReportResponse(
    DateOnly Date,
    string Status,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    string ClassName,
    string Section);
/// <summary>A row of examination-report.csv.</summary>
public sealed record ExamReportResponse(
    string Exam,
    DateOnly ExamDate,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    string Subject,
    decimal Marks,
    decimal MaximumMarks,
    string? Remarks);
/// <summary>A published mark with its paper maximum, for the class performance report.</summary>
public sealed record PublishedMarkResponse(int ClassRoomId, int StudentId, decimal Marks, decimal MaximumMarks);
