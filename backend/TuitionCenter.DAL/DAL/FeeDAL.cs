using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for fee structures, invoices and payments.
/// Procedures: StoredProcedures/04_Fees.sql.
/// </summary>
public sealed class FeeDAL(DbHelper db)
{
    // ---------------------------------------------------------------- fee structures

    /// <summary>Active fee structures with class names. Procedure: USP_Tuition_ListActiveFeeStructures.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<FeeStructureResponse>> ListActiveFeeStructures(CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListActiveFeeStructures",
            r => new FeeStructureResponse(
                r.Int("Id"),
                r.Int("ClassRoomId"),
                r.Str("ClassName"),
                r.Str("Section"),
                r.Str("Name"),
                r.Dec("Amount"),
                r.Str("Frequency"),
                r.NullableDate("DueDate"),
                r.Bool("IsActive")),
            ct);

    /// <summary>A class's active fees. Procedure: USP_Tuition_ListClassFeeStructures.</summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<ClassFeeResponse>> ListClassFeeStructures(int classId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListClassFeeStructures",
            r => new ClassFeeResponse(r.Str("Name"), r.Dec("Amount"), r.Str("Frequency"), r.NullableDate("DueDate")),
            ct,
            Db.In("p_ClassRoomId", classId));

    /// <summary>
    /// One active fee structure.
    /// Procedure: USP_Tuition_GetActiveFeeStructureById.
    /// </summary>
    /// <param name="feeStructureId">The fee structure id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The fee structure, or null when it does not exist or is inactive.</returns>
    public Task<FeeStructure?> GetActiveFeeStructureById(int feeStructureId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveFeeStructureById", r => new FeeStructure
        {
            Id = r.Int("Id"),
            ClassRoomId = r.Int("ClassRoomId"),
            Name = r.Str("Name"),
            Amount = r.Dec("Amount"),
            Frequency = r.Str("Frequency"),
            DueDate = r.NullableDate("DueDate"),
            IsActive = r.Bool("IsActive"),
            CreatedDate = r.DateTime("CreatedDate"),
        }, ct, Db.In("p_FeeStructureId", feeStructureId));

    /// <summary>Creates an active fee structure and fills in its Id. Procedure: USP_Tuition_InsertFeeStructure.</summary>
    /// <param name="f">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InsertFeeStructure(FeeStructure f, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync("USP_Tuition_InsertFeeStructure", ct,
            Db.In("p_ClassRoomId", f.ClassRoomId), Db.In("p_Name", f.Name), Db.In("p_Amount", f.Amount), Db.In("p_Frequency", f.Frequency),
            Db.In("p_DueDate", f.DueDate), Db.In("p_CreatedDate", f.CreatedDate), newId);
        f.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>Saves a fee structure's class, name, amount, frequency and due date. Procedure: USP_Tuition_UpdateFeeStructure.</summary>
    /// <param name="f">The row to save.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateFeeStructure(FeeStructure f, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_UpdateFeeStructure", ct,
            Db.In("p_FeeStructureId", f.Id), Db.In("p_ClassRoomId", f.ClassRoomId), Db.In("p_Name", f.Name), Db.In("p_Amount", f.Amount),
            Db.In("p_Frequency", f.Frequency), Db.In("p_DueDate", f.DueDate));

    /// <summary>Deactivates a fee structure. Procedure: USP_Tuition_DeactivateFeeStructure.</summary>
    /// <param name="feeStructureId">The fee structure id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task DeactivateFeeStructure(int feeStructureId, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_DeactivateFeeStructure", ct, Db.In("p_FeeStructureId", feeStructureId));

    // ---------------------------------------------------------------------- invoices

    /// <summary>
    /// Ids of the students already invoiced for this fee and billing period.
    /// Procedure: USP_Tuition_ListInvoicedStudentIds.
    /// </summary>
    /// <param name="feeStructureId">The fee structure id.</param>
    /// <param name="billingPeriod">The billing period, for example 2026-27.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<int>> ListInvoicedStudentIds(int feeStructureId, string billingPeriod, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListInvoicedStudentIds",
            r => r.Int("StudentId"),
            ct,
            Db.In("p_FeeStructureId", feeStructureId),
            Db.In("p_BillingPeriod", billingPeriod));

    /// <summary>
    /// Raises a batch of invoices in one transaction (all are saved or none).
    /// Procedure: USP_Tuition_InsertInvoice (once per invoice).
    /// </summary>
    /// <param name="invoices">The invoices to create.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertInvoices(IReadOnlyCollection<StudentFee> invoices, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                foreach (var i in invoices)
                    await tx.ExecuteAsync(
                        "USP_Tuition_InsertInvoice",
                        ct,
                        Db.In("p_StudentId", i.StudentId),
                        Db.In("p_FeeStructureId", i.FeeStructureId),
                        Db.In("p_InvoiceNumber", i.InvoiceNumber),
                        Db.In("p_BillingPeriod", i.BillingPeriod),
                        Db.In("p_AmountDue", i.AmountDue),
                        Db.In("p_DueDate", i.DueDate),
                        Db.In("p_Status", i.Status),
                        Db.In("p_CreatedAtUtc", i.CreatedAtUtc));
                return true;
            },
            ct);

    /// <summary>
    /// Invoices, all or one student's, by due date then admission number.
    /// Procedure: USP_Tuition_ListInvoices.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<InvoiceResponse>> ListInvoices(int? studentId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListInvoices",
            r => new InvoiceResponse(
                r.Int("Id"),
                r.Int("StudentId"),
                r.Str("AdmissionNumber"),
                r.Str("Student"),
                r.Str("InvoiceNumber"),
                r.Str("BillingPeriod"),
                r.Str("Fee"),
                r.Dec("AmountDue"),
                r.Date("DueDate"),
                r.Str("Status")),
            ct,
            Db.In("p_StudentId", studentId));

    /// <summary>
    /// One student's invoices with the amount paid on each.
    /// Procedure: USP_Tuition_ListStudentInvoices.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentInvoiceResponse>> ListStudentInvoices(int studentId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListStudentInvoices",
            r => new StudentInvoiceResponse(
                r.Int("Id"),
                r.Str("InvoiceNumber"),
                r.Str("BillingPeriod"),
                r.Str("FeeName"),
                r.Dec("AmountDue"),
                r.Date("DueDate"),
                r.Str("Status"),
                r.NullableDec("Paid") ?? 0m),
            ct,
            Db.In("p_StudentId", studentId));

    /// <summary>
    /// One invoice, with its Version (used to detect two payments at once).
    /// Procedure: USP_Tuition_GetInvoiceById.
    /// </summary>
    /// <param name="studentFeeId">The invoice id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The invoice, or null.</returns>
    public Task<StudentFee?> GetInvoiceById(int studentFeeId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetInvoiceById", r => new StudentFee
        {
            Id = r.Int("Id"),
            StudentId = r.Int("StudentId"),
            FeeStructureId = r.Int("FeeStructureId"),
            InvoiceNumber = r.Str("InvoiceNumber"),
            BillingPeriod = r.Str("BillingPeriod"),
            AmountDue = r.Dec("AmountDue"),
            DueDate = r.Date("DueDate"),
            Status = r.Str("Status"),
            CreatedAtUtc = r.DateTime("CreatedAtUtc"),
            Version = r.Int("Version"),
        }, ct, Db.In("p_StudentFeeId", studentFeeId));

    // ---------------------------------------------------------------------- payments

    /// <summary>Total paid against each invoice that has payments. Procedure: USP_Tuition_ListPaidTotalsByInvoice.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The rows found, keyed by id.</returns>
    public async Task<Dictionary<int, decimal>> ListPaidTotalsByInvoice(CancellationToken ct) =>
        (await db.QueryAsync(
            "USP_Tuition_ListPaidTotalsByInvoice",
            r => (Id: r.Int("StudentFeeId"), Paid: r.Dec("Paid")),
            ct)).ToDictionary(x => x.Id, x => x.Paid);

    /// <summary>Total paid against one invoice (0 when none). Procedure: USP_Tuition_SumPayments.</summary>
    /// <param name="studentFeeId">The invoice id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total amount; 0 when there are no rows.</returns>
    public Task<decimal> SumPaidForInvoice(int studentFeeId, CancellationToken ct) => SumPayments(studentFeeId, null, null, ct);

    /// <summary>Total paid by one student (0 when none). Procedure: USP_Tuition_SumPayments.</summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total amount; 0 when there are no rows.</returns>
    public Task<decimal> SumPaidByStudent(int studentId, CancellationToken ct) => SumPayments(null, studentId, null, ct);

    /// <summary>Total paid on or after a time (0 when none). Procedure: USP_Tuition_SumPayments.</summary>
    /// <param name="fromUtc">Include payments made at or after this time (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The total amount; 0 when there are no rows.</returns>
    public Task<decimal> SumPaidSince(DateTime fromUtc, CancellationToken ct) => SumPayments(null, null, fromUtc, ct);

    private async Task<decimal> SumPayments(int? studentFeeId, int? studentId, DateTime? fromUtc, CancellationToken ct) =>
        await db.ScalarAsync(
            "USP_Tuition_SumPayments",
            ct,
            Db.In("p_StudentFeeId", studentFeeId),
            Db.In("p_StudentId", studentId),
            Db.In("p_PaidFromUtc", fromUtc))
            is { } total ? Convert.ToDecimal(total) : 0m;

    /// <summary>
    /// Payments, all or one student's, with the student's name, newest first.
    /// Procedure: USP_Tuition_ListPayments.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<PaymentResponse>> ListPayments(int? studentId, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListPayments",
            r => new PaymentResponse(
                r.Int("Id"),
                r.Int("StudentId"),
                r.Str("Student"),
                r.Dec("Amount"),
                r.Str("Month"),
                r.Str("Method"),
                r.Str("ReceiptNumber"),
                r.DateTime("PaidAt")),
            ct,
            Db.In("p_StudentId", studentId));

    /// <summary>
    /// One student's payments, newest first (student portal).
    /// Procedure: USP_Tuition_ListPayments.
    /// </summary>
    /// <param name="studentId">The student's id (tuition_students.Id).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<StudentPaymentResponse>> ListStudentPayments(int studentId, CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListPayments", r => new StudentPaymentResponse(
            r.Dec("Amount"), r.Str("Month"), r.Str("Method"), r.Str("ReceiptNumber"), r.DateTime("PaidAt"), r.NullableInt("StudentFeeId")),
            ct, Db.In("p_StudentId", studentId));

    /// <summary>
    /// Records a payment and fills in its Id. With an invoice, the invoice's status is updated in the same
    /// transaction, and only if its Version is still the one that was read.
    /// Procedures: USP_Tuition_UpdateInvoiceStatus, USP_Tuition_InsertPayment.
    /// </summary>
    /// <param name="payment">The payment to save.</param>
    /// <param name="invoice">The invoice being paid (its Version as read, and its new Status), or null.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>False when another payment changed the invoice first; nothing is saved then.</returns>
    public Task<bool> InsertPayment(FeePayment payment, StudentFee? invoice, CancellationToken ct) =>
        db.InTransactionAsync(async tx =>
        {
            if (invoice is not null &&
                Convert.ToInt32(await tx.ScalarAsync("USP_Tuition_UpdateInvoiceStatus", ct,
                    Db.In("p_StudentFeeId", invoice.Id), Db.In("p_Version", invoice.Version), Db.In("p_Status", invoice.Status))) == 0)
                return false;

            var newId = Db.Out("p_NewId", MySqlDbType.Int32);
            await tx.ExecuteAsync("USP_Tuition_InsertPayment", ct,
                Db.In("p_StudentId", payment.StudentId), Db.In("p_StudentFeeId", payment.StudentFeeId), Db.In("p_Amount", payment.Amount),
                Db.In("p_Month", payment.Month), Db.In("p_Method", payment.Method), Db.In("p_ReceiptNumber", payment.ReceiptNumber),
                Db.In("p_PaidAt", payment.PaidAt), newId);
            payment.Id = Convert.ToInt32(newId.Value);
            return true;
        }, ct);
}
