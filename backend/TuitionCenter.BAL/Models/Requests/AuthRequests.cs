namespace TuitionCenter.BAL.Models.Requests;

// Request bodies for /api/auth. "Email" on login also accepts a student's admission number.
/// <summary>Body of POST /api/auth/login: e-mail, username or admission number, and password.</summary>
public record LoginRequest(string Email, string Password);
/// <summary>Body of POST /api/auth/refresh-token.</summary>
public record RefreshTokenRequest(string RefreshToken);
/// <summary>Body of POST /api/auth/logout.</summary>
public record LogoutRequest(string RefreshToken);
/// <summary>Body of POST /api/auth/forgot-password.</summary>
public record ForgotPasswordRequest(string Email);
/// <summary>Body of POST /api/auth/reset-password: the e-mailed token and the new password.</summary>
public record ResetPasswordRequest(string Token, string NewPassword);
/// <summary>Body of POST /api/auth/change-password.</summary>
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
