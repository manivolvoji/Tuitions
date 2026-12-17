using System.Text.RegularExpressions;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for fees: fee structures per class, invoices per student and billing period, and payments.
/// </summary>
public sealed class FeeBAL(FeeDAL feeDal, ClassDAL classDal, StudentDAL studentDal, NotificationDAL notificationDal)
{
    private static readonly string[] Frequencies = ["Monthly", "Term", "Annual", "One-time"];
    private static readonly string[] PaymentMethods = ["Cash", "Bank transfer", "UPI", "Online Payment", "Card"];

    // ---- Fee structures ----

    /// <summary>
    /// Lists active fee structures.
    /// DAL: FeeDAL.ListActiveFeeStructures (USP_Tuition_ListActiveFeeStructures).
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> ListStructures(CancellationToken ct) =>
        ApiReply.Create(200, "Fee structures loaded", await feeDal.ListActiveFeeStructures(ct));

    /// <summary>
    /// Creates a fee for a class and notifies the class's active students.
    /// Validations (see <see cref="ValidateStructure"/>): name 1-100 characters; amount above 0 and up to 10,000,000;
    /// frequency Monthly, Term, Annual or One-time; the class must be active.
    /// DAL: FeeDAL.InsertFeeStructure (USP_Tuition_InsertFeeStructure), StudentDAL.ListActiveStudentUserIdsInClass,
    /// NotificationDAL.InsertNotifications (USP_Tuition_InsertNotifications).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, class, name, amount, frequency and due date.</returns>
    public async Task<ServiceResult> CreateStructure(FeeStructureRequest request, CancellationToken ct)
    {
        var (error, name) = await ValidateStructure(request, ct);
        if (error is not null) return error;

        var item = new FeeStructure
        {
            ClassRoomId = request.ClassRoomId,
            Name = name,
            Amount = request.Amount,
            Frequency = request.Frequency,
            DueDate = request.DueDate,
        };
        await feeDal.InsertFeeStructure(item, ct);

        var recipients = await studentDal.ListActiveStudentUserIdsInClass(item.ClassRoomId, ct);
        var due = item.DueDate.HasValue ? $" due {item.DueDate:dd MMM yyyy}" : string.Empty;
        await notificationDal.InsertNotifications(
            recipients,
            "FeeReminder",
            "Fee information updated",
            $"{item.Name}: {item.Amount:0.00} ({item.Frequency}){due}.",
            "/student/fees",
            ct);
        return ApiReply.Create(201, "Fee structure created", new
        {
            item.Id,
            item.ClassRoomId,
            item.Name,
            item.Amount,
            item.Frequency,
            item.DueDate,
        });
    }

    /// <summary>
    /// Edits an active fee structure.
    /// Validations: the fee must be active (404), then the same rules as <see cref="CreateStructure"/>.
    /// DAL: FeeDAL.GetActiveFeeStructureById, FeeDAL.UpdateFeeStructure (USP_Tuition_UpdateFeeStructure).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> UpdateStructure(int id, FeeStructureRequest request, CancellationToken ct)
    {
        var item = await feeDal.GetActiveFeeStructureById(id, ct);
        if (item is null) return ApiReply.Fail(404, "Fee structure not found");
        var (error, name) = await ValidateStructure(request, ct);
        if (error is not null) return error;

        item.ClassRoomId = request.ClassRoomId;
        item.Name = name;
        item.Amount = request.Amount;
        item.Frequency = request.Frequency;
        item.DueDate = request.DueDate;
        await feeDal.UpdateFeeStructure(item, ct);
        return ApiReply.Create(200, "Fee structure updated", new
        {
            item.Id,
            item.ClassRoomId,
            item.Name,
            item.Amount,
            item.Frequency,
            item.DueDate,
        });
    }

    /// <summary>
    /// Deactivates a fee structure.
    /// Validation: the fee must be active (404).
    /// DAL: FeeDAL.GetActiveFeeStructureById, FeeDAL.DeactivateFeeStructure (USP_Tuition_DeactivateFeeStructure).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> DeactivateStructure(int id, CancellationToken ct)
    {
        var item = await feeDal.GetActiveFeeStructureById(id, ct);
        if (item is null) return ApiReply.Fail(404, "Fee structure not found");
        await feeDal.DeactivateFeeStructure(id, ct);
        return ApiReply.Create(200, "Fee structure deactivated", new { item.Id, IsActive = false });
    }

    /// <summary>Shared validation for create and update; returns the trimmed name or an error.</summary>
    private async Task<(ServiceResult? Error, string Name)> ValidateStructure(FeeStructureRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name)
            || name.Length > 100
            || request.Amount <= 0
            || request.Amount > 10000000
            || !Frequencies.Contains(request.Frequency))
            return (ApiReply.Fail(400, "Enter a fee name, positive amount, and valid frequency"), "");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct)) return (ApiReply.Fail(400, "Select an active class"), "");
        return (null, name);
    }

    // ---- Invoices ----

    /// <summary>
    /// Raises an invoice for every active student in the fee's class who has none yet for the billing period.
    /// Validations: the fee must be active (404); the period must match the fee's frequency (YYYY-MM monthly,
    /// YYYY-T1..T4 term, YYYY annual / one-time); at least one student must still need an invoice (409).
    /// Due date: the request's, else the fee's, else 7 days from today.
    /// DAL: FeeDAL.GetActiveFeeStructureById, StudentDAL.ListActiveStudentsInClass, FeeDAL.ListInvoicedStudentIds,
    /// FeeDAL.InsertInvoices (USP_Tuition_InsertInvoice, in one transaction).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the fee id, billing period, due date and number of invoices raised.</returns>
    public async Task<ServiceResult> GenerateInvoices(InvoiceGenerationRequest request, CancellationToken ct)
    {
        var structure = await feeDal.GetActiveFeeStructureById(request.FeeStructureId, ct);
        if (structure is null) return ApiReply.Fail(404, "Active fee structure not found");
        var period = request.BillingPeriod?.Trim();
        if (!BillingPeriodIsValid(structure.Frequency, period))
            return ApiReply.Fail(400, "Use YYYY-MM for monthly, YYYY-T1 through YYYY-T4 for terms, or YYYY for annual and one-time fees");

        var classStudentIds = (await studentDal.ListActiveStudentsInClass(
            structure.ClassRoomId,
            orderByLastName: false,
            ct)).Select(s => s.Id);
        var alreadyInvoiced = await feeDal.ListInvoicedStudentIds(structure.Id, period!, ct);
        var missing = classStudentIds.Where(id => !alreadyInvoiced.Contains(id)).ToList();
        if (missing.Count == 0) return ApiReply.Fail(409, "Invoices already exist for every active student in this period");

        var dueDate = request.DueDate ?? structure.DueDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        var invoices = missing.Select(studentId => new StudentFee
        {
            StudentId = studentId,
            FeeStructureId = structure.Id,
            BillingPeriod = period!,
            AmountDue = structure.Amount,
            DueDate = dueDate,
            InvoiceNumber = $"INV-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid():N}"[..31].ToUpperInvariant(),
            Status = "Pending"
        }).ToList();
        await feeDal.InsertInvoices(invoices, ct);
        return ApiReply.Create(201, "Student fee invoices generated", new
        {
            structure.Id,
            billingPeriod = period,
            dueDate,
            count = missing.Count,
        });
    }

    /// <summary>Monthly: 2026-12. Term: 2026-T1 to 2026-T4. Annual or one-time: 2026.</summary>
    private static bool BillingPeriodIsValid(string frequency, string? period) => frequency switch
    {
        "Monthly" => period is { Length: 7 } && DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd", out _),
        "Term" => period is { Length: 7 } && Regex.IsMatch(period, @"^\d{4}-T[1-4]$"),
        "Annual" or "One-time" => period is { Length: 4 } && int.TryParse(period, out _),
        _ => false
    };

    /// <summary>
    /// Lists invoices with the amount paid and the balance left.
    /// DAL: FeeDAL.ListInvoices (USP_Tuition_ListInvoices), FeeDAL.ListPaidTotalsByInvoice (USP_Tuition_ListPaidTotalsByInvoice).
    /// </summary>
    /// <param name="studentId">One student's invoices, or null for all.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> ListInvoices(int? studentId, CancellationToken ct)
    {
        var rows = await feeDal.ListInvoices(studentId, ct);
        var paid = await feeDal.ListPaidTotalsByInvoice(ct);
        var result = rows.Select(x => new
        {
            x.Id,
            x.StudentId,
            x.AdmissionNumber,
            x.Student,
            x.InvoiceNumber,
            x.BillingPeriod,
            x.Fee,
            x.AmountDue,
            x.DueDate,
            x.Status,
            Paid = paid.GetValueOrDefault(x.Id),
            Balance = Math.Max(0m, x.AmountDue - paid.GetValueOrDefault(x.Id))
        }).ToList();
        return ApiReply.Create(200, "Student fee invoices loaded", result);
    }

    // ---- Payments ----

    /// <summary>
    /// Lists payments, newest first, with their total.
    /// DAL: FeeDAL.ListPayments (USP_Tuition_ListPayments).
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> PaymentHistory(int? studentId, CancellationToken ct)
    {
        var data = await feeDal.ListPayments(studentId, ct);
        return ApiReply.Create(200, "Payments loaded", new { items = data, total = data.Sum(x => x.Amount) });
    }

    /// <summary>
    /// Records money received, optionally against an invoice.
    /// Validations: amount above 0 and up to 1,000,000; month 1-40 characters; method Cash, Bank transfer, UPI,
    /// Online Payment or Card; the student must be active (404). With an invoice: it must exist (404), belong to
    /// the student, and the amount may not exceed its remaining balance. The invoice becomes Paid or Partial.
    /// If another payment changes the invoice at the same moment, nothing is saved and 409 is returned.
    /// DAL: StudentDAL.GetActiveStudentById, FeeDAL.GetInvoiceById, FeeDAL.SumPaidForInvoice,
    /// FeeDAL.InsertPayment (USP_Tuition_UpdateInvoiceStatus + USP_Tuition_InsertPayment, in one transaction).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with id, amount, month, method, receipt number and payment time.</returns>
    public async Task<ServiceResult> RecordPayment(PaymentRequest request, CancellationToken ct)
    {
        if (request.Amount <= 0
            || request.Amount > 1_000_000
            || string.IsNullOrWhiteSpace(request.Month)
            || request.Month.Length > 40
            || !PaymentMethods.Contains(request.Method))
            return ApiReply.Fail(400, "Enter a valid amount, month, and payment method");
        if (await studentDal.GetActiveStudentById(request.StudentId, ct) is null) return ApiReply.Fail(404, "Active student not found");

        StudentFee? invoice = null;
        if (request.StudentFeeId.HasValue)
        {
            invoice = await feeDal.GetInvoiceById(request.StudentFeeId.Value, ct);
            if (invoice is null) return ApiReply.Fail(404, "Fee invoice not found");
            if (invoice.StudentId != request.StudentId) return ApiReply.Fail(400, "This invoice does not belong to the selected student");
            var alreadyPaid = await feeDal.SumPaidForInvoice(invoice.Id, ct);
            if (request.Amount > invoice.AmountDue - alreadyPaid) return ApiReply.Fail(400, "Payment exceeds the invoice balance");
            invoice.Status = alreadyPaid + request.Amount >= invoice.AmountDue ? "Paid" : "Partial";
        }

        var payment = new FeePayment
        {
            StudentId = request.StudentId,
            StudentFeeId = invoice?.Id,
            Amount = request.Amount,
            Month = request.Month.Trim(),
            Method = request.Method,
        };
        if (!await feeDal.InsertPayment(payment, invoice, ct))
            return ApiReply.Fail(409, "This invoice was just updated by another payment. Reload it and try again.");
        return ApiReply.Create(201, "Payment recorded", new
        {
            payment.Id,
            payment.Amount,
            payment.Month,
            payment.Method,
            payment.ReceiptNumber,
            payment.PaidAt,
        });
    }
}
