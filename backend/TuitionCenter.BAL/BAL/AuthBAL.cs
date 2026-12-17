using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL.Interfaces;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for sign-in, token refresh, sign-out and passwords.
///  - Access tokens are JWTs that last 15 minutes.
///  - Refresh tokens are random strings that last 30 days. Only their SHA-256 hash is stored,
///    and every use replaces the token with a new one ("rotation").
///  - Using an already-replaced refresh token again revokes every token from that sign-in.
///  - Passwords need 10-128 characters with upper case, lower case, a digit and a symbol.
/// </summary>
public sealed class AuthBAL(AuthDAL authDal, IConfiguration configuration, IPasswordResetNotifier resetNotifier, ILogger<AuthBAL> logger)
{
    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);

    /// <summary>
    /// Signs a user in with an e-mail (or, for students, an admission number) and a password.
    /// </summary>
    /// <param name="request">The e-mail or admission number, and the password.</param>
    /// <param name="ipAddress">Caller's IP address, stored with the refresh token.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>
    /// 200 with an access token, a refresh token and the user's id, e-mail, name and role;
    /// 400 when a field is missing; 401 when the details are wrong or the account is inactive.
    /// </returns>
    public async Task<ServiceResult> Login(LoginRequest request, string? ipAddress, CancellationToken ct)
    {
        // Validation: both fields are mandatory.
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return ApiReply.Create(
                400,
                "Student ID, username, or email and password are required",
                success: false,
                errors: ["Invalid credentials"]);

        // Try the identifier as an e-mail first, then as a student admission number.
        var identifier = request.Email.Trim();
        var user = await authDal.GetActiveUserByEmail(identifier.ToLowerInvariant(), ct)
                   ?? await authDal.GetActiveStudentUserByAdmissionNumber(identifier, ct);
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return ApiReply.Fail(401, "Invalid sign-in details");

        var now = DateTime.UtcNow;
        var rawRefresh = CreateOpaqueToken();
        await authDal.InsertRefreshToken(NewRefreshToken(user.Id, Hash(rawRefresh), Guid.NewGuid(), now, ipAddress), ct);

        var (accessToken, expiresAt) = CreateAccessToken(user);
        return ApiReply.Create(200, "Signed in", new
        {
            token = accessToken,
            expiresAt,
            refreshToken = rawRefresh,
            refreshTokenExpiresAt = now.Add(RefreshTokenLifetime),
            user = PublicUser(user),
        });
    }

    /// <summary>
    /// Exchanges a valid refresh token for a new access token and a new refresh token.
    /// </summary>
    /// <param name="rawToken">The refresh token the client holds.</param>
    /// <param name="ipAddress">Caller's IP address, stored with the new refresh token.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>
    /// 200 with new tokens; 401 when the token is unknown, expired, already used (which also
    /// revokes the whole sign-in), or the account is no longer active.
    /// </returns>
    public async Task<ServiceResult> Refresh(string rawToken, string? ipAddress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || rawToken.Length > 256) return ApiReply.Fail(401, "Refresh token is invalid or expired");
        var stored = await authDal.GetRefreshTokenByHash(Hash(rawToken), ct);
        if (stored is null) return ApiReply.Fail(401, "Refresh token is invalid or expired");

        if (stored.RevokedAtUtc.HasValue)
        {
            // An already-used token came back: treat the whole sign-in as stolen and revoke it.
            await authDal.RevokeRefreshTokenFamily(stored.UserId, stored.FamilyId, DateTime.UtcNow, ct);
            return ApiReply.Fail(401, "Refresh token reuse detected. Sign in again.");
        }

        var now = DateTime.UtcNow;
        if (stored.ExpiresAtUtc <= now)
        {
            await authDal.RevokeRefreshToken(stored, now, ct);
            return ApiReply.Fail(401, "Refresh token is invalid or expired");
        }
        var user = await authDal.GetActiveUserById(stored.UserId, ct);
        if (user is null)
        {
            await authDal.RevokeRefreshToken(stored, now, ct);
            return ApiReply.Fail(401, "Account is unavailable. Sign in again.");
        }

        var rawNext = CreateOpaqueToken();
        var next = NewRefreshToken(user.Id, Hash(rawNext), stored.FamilyId, now, ipAddress);
        // Two tabs refreshing with the same token at once: the second one loses on the Version check.
        if (!await authDal.RotateRefreshToken(stored, next, ct))
            return ApiReply.Fail(401, "Refresh token was already used. Sign in again.");

        var (accessToken, expiresAt) = CreateAccessToken(user);
        return ApiReply.Create(200, "Session refreshed", new
        {
            token = accessToken,
            expiresAt,
            refreshToken = rawNext,
            refreshTokenExpiresAt = now.Add(RefreshTokenLifetime),
            user = PublicUser(user),
        });
    }

    /// <summary>
    /// Signs out on this device by revoking the given refresh token.
    /// </summary>
    /// <param name="userId">The signed-in user.</param>
    /// <param name="rawToken">The refresh token to revoke; unknown or empty tokens are ignored.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>Always 200 "Signed out".</returns>
    public async Task<ServiceResult> Logout(int userId, string rawToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(rawToken) && rawToken.Length <= 256)
            await authDal.RevokeActiveRefreshToken(userId, Hash(rawToken), DateTime.UtcNow, ct);
        return ApiReply.Create(200, "Signed out");
    }

    /// <summary>
    /// Creates a password reset link (valid 30 minutes) and e-mails it. The answer is the same
    /// whether or not the account exists, so the endpoint cannot be used to discover accounts.
    /// </summary>
    /// <param name="email">The account's e-mail address.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>Always 200 with the same generic message.</returns>
    public async Task<ServiceResult> ForgotPassword(string email, CancellationToken ct)
    {
        const string generic = "If an active account uses that email, password reset instructions will be sent.";
        if (string.IsNullOrWhiteSpace(email) || email.Length > 255 || !email.Contains('@')) return ApiReply.Create(200, generic);
        var user = await authDal.GetActiveUserByEmail(email.Trim().ToLowerInvariant(), ct);
        if (user is null) return ApiReply.Create(200, generic);

        var now = DateTime.UtcNow;
        var raw = CreateOpaqueToken();
        // Older unused links stop working; only the newest one is valid.
        await authDal.InsertPasswordResetToken(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = Hash(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(30),
        }, ct);

        try { await resetNotifier.SendAsync(user.Email, raw, ct); }
        catch (Exception ex) { logger.LogError(ex, "Unable to deliver a password reset email to user {UserId}", user.Id); }
        return ApiReply.Create(200, generic);
    }

    /// <summary>
    /// Sets a new password using a reset link token, then signs the user out everywhere.
    /// </summary>
    /// <param name="request">The token from the e-mail and the new password.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 on success; 400 when the token is invalid, used or expired, or the password is weak.</returns>
    public async Task<ServiceResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Token) || request.Token.Length > 256 || !IsStrongPassword(request.NewPassword))
            return ApiReply.Fail(400, "The reset token or new password is invalid");
        var token = await authDal.GetPasswordResetTokenByHash(Hash(request.Token), ct);
        var now = DateTime.UtcNow;
        if (token is null || token.UsedAtUtc.HasValue || token.ExpiresAtUtc <= now)
            return ApiReply.Fail(400, "The reset token is invalid or expired");
        var user = await authDal.GetActiveUserById(token.UserId, ct);
        if (user is null) return ApiReply.Fail(400, "The reset token is invalid or expired");

        await authDal.UpdatePassword(user.Id, BCrypt.Net.BCrypt.HashPassword(request.NewPassword), token.Id, now, ct);
        return ApiReply.Create(200, "Password reset successfully. Sign in with your new password.");
    }

    /// <summary>
    /// Changes the signed-in user's password after checking the current one, then signs out
    /// every other session.
    /// </summary>
    /// <param name="userId">The signed-in user.</param>
    /// <param name="request">Current password and new password.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 on success; 400 when the current password is wrong or the new one is weak or unchanged; 404 when the account is gone.</returns>
    public async Task<ServiceResult> ChangePassword(int userId, ChangePasswordRequest request, CancellationToken ct)
    {
        if (!IsStrongPassword(request.NewPassword) || string.IsNullOrWhiteSpace(request.CurrentPassword))
            return ApiReply.Fail(400, "Enter your current password and a strong new password of at least 10 characters");
        var user = await authDal.GetActiveUserById(userId, ct);
        if (user is null) return ApiReply.Fail(404, "Account not found");
        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            return ApiReply.Fail(400, "Current password is incorrect");
        if (BCrypt.Net.BCrypt.Verify(request.NewPassword, user.PasswordHash))
            return ApiReply.Fail(400, "Choose a password you have not used before");

        await authDal.UpdatePassword(user.Id, BCrypt.Net.BCrypt.HashPassword(request.NewPassword), resetTokenId: null, DateTime.UtcNow, ct);
        return ApiReply.Create(200, "Password changed successfully. Other sessions have been signed out.");
    }

    // ---- helpers ----

    private static RefreshToken NewRefreshToken(int userId, string tokenHash, Guid familyId, DateTime now, string? ipAddress) => new()
    {
        UserId = userId,
        TokenHash = tokenHash,
        FamilyId = familyId,
        CreatedAtUtc = now,
        ExpiresAtUtc = now.Add(RefreshTokenLifetime),
        CreatedByIp = ipAddress,
    };

    /// <summary>Builds the signed JWT with the user's id, e-mail, role and name as claims.</summary>
    private (string Token, DateTime ExpiresAt) CreateAccessToken(AppUser user)
    {
        var now = DateTime.UtcNow;
        var expires = now.Add(AccessTokenLifetime);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        ];
        var token = new JwtSecurityToken(
            configuration["Jwt:Issuer"],
            configuration["Jwt:Audience"],
            claims,
            notBefore: now,
            expires: expires,
            signingCredentials: credentials);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    private static object PublicUser(AppUser user) => new { user.Id, user.Email, user.FirstName, user.LastName, user.Role };
    private static string CreateOpaqueToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    private static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    /// <summary>10-128 characters with an upper-case letter, a lower-case letter, a digit and a symbol.</summary>
    private static bool IsStrongPassword(string? value) => value is { Length: >= 10 and <= 128 }
        && value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit) && value.Any(c => !char.IsLetterOrDigit(c));
}
