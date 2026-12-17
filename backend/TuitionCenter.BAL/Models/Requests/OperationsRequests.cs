namespace TuitionCenter.BAL.Models.Requests;

// ---- Student attendance ----
/// <summary>Marks one student for one day. Status is Present, Late, Absent or Leave.</summary>
public record AttendanceRequest(int StudentId, DateOnly Date, string Status);
/// <summary>One student's status inside an <see cref="AttendanceRegisterRequest"/>.</summary>
public record AttendanceRegisterEntryRequest(int StudentId, string Status);
/// <summary>Saves a whole class register for one day in a single request.</summary>
public record AttendanceRegisterRequest(int ClassRoomId, DateOnly Date, List<AttendanceRegisterEntryRequest> Entries);

// ---- Teacher attendance ----
/// <summary>Admin override. Status is Present, Late, Half day, Absent or Leave.</summary>
public record TeacherAttendanceMarkRequest(int TeacherUserId, DateOnly Date, string Status, string? Remarks);

// ---- Fees ----
/// <summary>Body of POST/PUT /api/fees/structures: a fee for a class.</summary>
public record FeeStructureRequest(int ClassRoomId, string Name, decimal Amount, string Frequency, DateOnly? DueDate);
/// <summary>Body of POST /api/fees/invoices/generate: invoice every active student of the fee's class for a billing period.</summary>
public record InvoiceGenerationRequest(int FeeStructureId, string BillingPeriod, DateOnly? DueDate);
/// <summary>Body of POST /api/fees/payments: a payment, optionally against one invoice.</summary>
public record PaymentRequest(int StudentId, decimal Amount, string Month, string Method, int? StudentFeeId = null);

// ---- Announcements ----
/// <summary>ClassRoomId null means the whole centre (admins only).</summary>
public record AnnouncementRequest(string Title, string Message, int? ClassRoomId, DateTime? ExpiryDate);
