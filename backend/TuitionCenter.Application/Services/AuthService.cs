using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using TuitionManagement.API.Contracts;
using TuitionManagement.API.DAL;
using TuitionManagement.API.Models;

namespace TuitionManagement.API.BAL;

public sealed class AuthService(
    IRepository<AppUser> users,
    IRepository<Student> students,
    IRepository<RefreshToken> refreshTokens,
    IRepository<PasswordResetToken> resetTokens,
    IConfiguration configuration,
    IPasswordResetNotifier resetNotifier,
    ILogger<AuthService> logger)
{
    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);

    public async Task<ServiceResult> Login(LoginRequest request, string? ipAddress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return ApiReply.Create(400, "Student ID, username, or email and password are required", success: false, errors: ["Invalid credentials"]);
        var identifier = request.Email.Trim();
        var user = await users.Query.SingleOrDefaultAsync(x => x.Email == identifier.ToLowerInvariant() && x.IsActive, ct);
        if (user is null)
        {
            var studentUserId = await students.Query.Where(s => s.AdmissionNumber == identifier && s.Status == "Active").Select(s => (int?)s.UserId).SingleOrDefaultAsync(ct);
            if (studentUserId.HasValue) user = await users.Query.SingleOrDefaultAsync(x => x.Id == studentUserId.Value && x.Role == "Student" && x.IsActive, ct);
        }
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash)) return ApiReply.Create(401, "Invalid sign-in details", success: false);

        var now = DateTime.UtcNow; var rawRefresh = CreateOpaqueToken(); var hash = Hash(rawRefresh); var family = Guid.NewGuid();
        refreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = hash, FamilyId = family, CreatedAtUtc = now, ExpiresAtUtc = now.Add(RefreshTokenLifetime), CreatedByIp = ipAddress });
        await refreshTokens.SaveChangesAsync(ct);
        var (accessToken, expiresAt) = CreateAccessToken(user);
        return ApiReply.Create(200, "Signed in", new { token = accessToken, expiresAt, refreshToken = rawRefresh, refreshTokenExpiresAt = now.Add(RefreshTokenLifetime), user = PublicUser(user) });
    }

    public async Task<ServiceResult> Refresh(string rawToken, string? ipAddress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || rawToken.Length > 256) return ApiReply.Create(401, "Refresh token is invalid or expired", success: false);
        var hash = Hash(rawToken); var stored = await refreshTokens.Query.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) return ApiReply.Create(401, "Refresh token is invalid or expired", success: false);
        if (stored.RevokedAtUtc.HasValue)
        {
            var familyTokens = await refreshTokens.Query.Where(t => t.UserId == stored.UserId && t.FamilyId == stored.FamilyId && t.RevokedAtUtc == null).ToListAsync(ct);
            foreach (var token in familyTokens) { token.RevokedAtUtc = DateTime.UtcNow; token.Version++; }
            if (familyTokens.Count > 0) await refreshTokens.SaveChangesAsync(ct);
            return ApiReply.Create(401, "Refresh token reuse detected. Sign in again.", success: false);
        }
        var now = DateTime.UtcNow;
        if (stored.ExpiresAtUtc <= now) { stored.RevokedAtUtc = now; stored.Version++; await refreshTokens.SaveChangesAsync(ct); return ApiReply.Create(401, "Refresh token is invalid or expired", success: false); }
        var user = await users.Query.SingleOrDefaultAsync(u => u.Id == stored.UserId && u.IsActive, ct);
        if (user is null) { stored.RevokedAtUtc = now; stored.Version++; await refreshTokens.SaveChangesAsync(ct); return ApiReply.Create(401, "Account is unavailable. Sign in again.", success: false); }

        var rawNext = CreateOpaqueToken(); var nextHash = Hash(rawNext);
        stored.RevokedAtUtc = now; stored.ReplacedByTokenHash = nextHash; stored.Version++;
        refreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = nextHash, FamilyId = stored.FamilyId, CreatedAtUtc = now, ExpiresAtUtc = now.Add(RefreshTokenLifetime), CreatedByIp = ipAddress });
        try { await refreshTokens.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return ApiReply.Create(401, "Refresh token was already used. Sign in again.", success: false); }
        var (accessToken, expiresAt) = CreateAccessToken(user);
        return ApiReply.Create(200, "Session refreshed", new { token = accessToken, expiresAt, refreshToken = rawNext, refreshTokenExpiresAt = now.Add(RefreshTokenLifetime), user = PublicUser(user) });
    }

    public async Task<ServiceResult> Logout(int userId, string rawToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(rawToken) && rawToken.Length <= 256)
        {
            var hash = Hash(rawToken); var token = await refreshTokens.Query.SingleOrDefaultAsync(t => t.UserId == userId && t.TokenHash == hash && t.RevokedAtUtc == null, ct);
            if (token is not null) { token.RevokedAtUtc = DateTime.UtcNow; token.Version++; await refreshTokens.SaveChangesAsync(ct); }
        }
        return ApiReply.Create(200, "Signed out");
    }

    public async Task<ServiceResult> ForgotPassword(string email, CancellationToken ct)
    {
        const string generic = "If an active account uses that email, password reset instructions will be sent.";
        if (string.IsNullOrWhiteSpace(email) || email.Length > 255 || !email.Contains('@')) return ApiReply.Create(200, generic);
        var user = await users.Query.SingleOrDefaultAsync(u => u.Email == email.Trim().ToLowerInvariant() && u.IsActive, ct);
        if (user is null) return ApiReply.Create(200, generic);
        var now = DateTime.UtcNow; var raw = CreateOpaqueToken();
        var outstanding = await resetTokens.Query.Where(t => t.UserId == user.Id && t.UsedAtUtc == null).ToListAsync(ct);
        foreach (var token in outstanding) token.UsedAtUtc = now;
        resetTokens.Add(new PasswordResetToken { UserId = user.Id, TokenHash = Hash(raw), CreatedAtUtc = now, ExpiresAtUtc = now.AddMinutes(30) });
        await resetTokens.SaveChangesAsync(ct);
        try { await resetNotifier.SendAsync(user.Email, raw, ct); }
        catch (Exception ex) { logger.LogError(ex, "Unable to deliver a password reset email to user {UserId}", user.Id); }
        return ApiReply.Create(200, generic);
    }

    public async Task<ServiceResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Token) || request.Token.Length > 256 || !IsStrongPassword(request.NewPassword)) return ApiReply.Create(400, "The reset token or new password is invalid", success: false);
        var token = await resetTokens.Query.SingleOrDefaultAsync(t => t.TokenHash == Hash(request.Token), ct);
        var now = DateTime.UtcNow;
        if (token is null || token.UsedAtUtc.HasValue || token.ExpiresAtUtc <= now) return ApiReply.Create(400, "The reset token is invalid or expired", success: false);
        var user = await users.Query.SingleOrDefaultAsync(u => u.Id == token.UserId && u.IsActive, ct);
        if (user is null) return ApiReply.Create(400, "The reset token is invalid or expired", success: false);
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword); user.UpdatedDate = now; token.UsedAtUtc = now;
        var active = await refreshTokens.Query.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var refresh in active) { refresh.RevokedAtUtc = now; refresh.Version++; }
        await resetTokens.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Password reset successfully. Sign in with your new password.");
    }

    public async Task<ServiceResult> ChangePassword(int userId, ChangePasswordRequest request, CancellationToken ct)
    {
        if (!IsStrongPassword(request.NewPassword) || string.IsNullOrWhiteSpace(request.CurrentPassword)) return ApiReply.Create(400, "Enter your current password and a strong new password of at least 10 characters", success: false);
        var user = await users.Query.SingleOrDefaultAsync(x => x.Id == userId && x.IsActive, ct);
        if (user is null) return ApiReply.Create(404, "Account not found", success: false);
        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash)) return ApiReply.Create(400, "Current password is incorrect", success: false);
        if (BCrypt.Net.BCrypt.Verify(request.NewPassword, user.PasswordHash)) return ApiReply.Create(400, "Choose a password you have not used before", success: false);
        var now = DateTime.UtcNow; user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword); user.UpdatedDate = now;
        var active = await refreshTokens.Query.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var refresh in active) { refresh.RevokedAtUtc = now; refresh.Version++; }
        await users.SaveChangesAsync(ct);
        return ApiReply.Create(200, "Password changed successfully. Other sessions have been signed out.");
    }

    private (string Token, DateTime ExpiresAt) CreateAccessToken(AppUser user)
    {
        var now = DateTime.UtcNow; var expires = now.Add(AccessTokenLifetime);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(configuration["Jwt:Issuer"], configuration["Jwt:Audience"],
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Email, user.Email), new Claim(ClaimTypes.Role, user.Role), new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))],
            notBefore: now, expires: expires, signingCredentials: credentials);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    private static object PublicUser(AppUser user) => new { user.Id, user.Email, user.FirstName, user.LastName, user.Role };
    private static string CreateOpaqueToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    private static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    private static bool IsStrongPassword(string? value) => value is { Length: >= 10 and <= 128 }
        && value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit) && value.Any(c => !char.IsLetterOrDigit(c));
}
