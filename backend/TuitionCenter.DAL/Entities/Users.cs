namespace TuitionCenter.DAL.Entities;

// Database tables for people and sign-in. Table and column names are mapped in TuitionDbContext.

/// <summary>A role name (Admin, Teacher, Student) kept in a lookup table.</summary>
public sealed class Role
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
}

/// <summary>Any person who can sign in. <see cref="Role"/> is "Admin", "Teacher" or "Student".</summary>
public sealed class AppUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Role { get; set; } = "Student";
    public string? EmployeeNumber { get; set; }
    public string? Phone { get; set; }
    public string? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? Qualification { get; set; }
    public string? Specialization { get; set; }
    public DateOnly? JoiningDate { get; set; }
    /// <summary>Stored file name of the user's profile photo (a GUID plus .png/.jpg), or null for none.</summary>
    public string? ProfileImage { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }
}

/// <summary>Long-lived token used to get a new access token. Only the SHA-256 hash is stored.</summary>
public sealed class RefreshToken
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string TokenHash { get; set; } = "";
    /// <summary>All tokens rotated from one sign-in share a family, so reuse revokes the whole chain.</summary>
    public Guid FamilyId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
    /// <summary>Concurrency token: stops two requests rotating the same refresh token.</summary>
    public int Version { get; set; }
}

/// <summary>One-time password reset link. Only the SHA-256 hash is stored.</summary>
public sealed class PasswordResetToken
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
}
