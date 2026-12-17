namespace TuitionCenter.DAL.Entities;

// Fee setup (structures), bills raised per student (invoices) and money received (payments).

/// <summary>A fee charged to a class, e.g. "Monthly tuition 1500, Monthly".</summary>
public sealed class FeeStructure
{
    public int Id { get; set; }
    public int ClassRoomId { get; set; }
    public string Name { get; set; } = "Monthly tuition";
    public decimal Amount { get; set; }
    /// <summary>Monthly, Term, Annual or One-time.</summary>
    public string Frequency { get; set; } = "Monthly";
    public DateOnly? DueDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}

/// <summary>An invoice for one student, one fee structure and one billing period.</summary>
public sealed class StudentFee
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int FeeStructureId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    /// <summary>yyyy-MM (monthly), yyyy-T1..T4 (term) or yyyy (annual / one-time).</summary>
    public string BillingPeriod { get; set; } = "";
    public decimal AmountDue { get; set; }
    public DateOnly DueDate { get; set; }
    /// <summary>Pending, Partial or Paid.</summary>
    public string Status { get; set; } = "Pending";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    /// <summary>Concurrency token: stops two payments over-paying the same invoice.</summary>
    public int Version { get; set; }
}

/// <summary>Money received from a student, optionally against an invoice.</summary>
public sealed class FeePayment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int? StudentFeeId { get; set; }
    public decimal Amount { get; set; }
    public string Month { get; set; } = "";
    public string Method { get; set; } = "Cash";
    public string ReceiptNumber { get; set; } = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}
