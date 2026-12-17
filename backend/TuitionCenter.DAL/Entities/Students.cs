namespace TuitionCenter.DAL.Entities;

// Students and the admission pipeline (enquiry -> approved admission -> student account).

/// <summary>A student record. Login details live on the linked <see cref="AppUser"/>.</summary>
public sealed class Student
{
    public int Id { get; set; }
    public string AdmissionNumber { get; set; } = "";
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int ClassRoomId { get; set; }
    public ClassRoom ClassRoom { get; set; } = null!;
    public DateOnly AdmissionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string? ParentName { get; set; }
    public string? ParentPhone { get; set; }
    public string? ParentEmail { get; set; }
    public string? ProfileImage { get; set; }
    /// <summary>"Active" or "Inactive". Students are never deleted.</summary>
    public string Status { get; set; } = "Active";
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }
}

/// <summary>An admission enquiry sent from the public website.</summary>
public sealed class Enquiry
{
    public int Id { get; set; }
    public string ParentName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public int? ClassRoomId { get; set; }
    public string? Message { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    /// <summary>New, Contacted, Rejected, Closed or Approved.</summary>
    public string Status { get; set; } = "New";
}

/// <summary>Records that an admin approved an enquiry and which student account it created.</summary>
public sealed class Admission
{
    public int Id { get; set; }
    public int EnquiryId { get; set; }
    public Enquiry Enquiry { get; set; } = null!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int ApprovedByUserId { get; set; }
    public string AdmissionNumber { get; set; } = "";
    public string Status { get; set; } = "Approved";
    public DateTime ApprovedAtUtc { get; set; } = DateTime.UtcNow;
}
