using System.Data.Common;
using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for sign-in: user lookups, refresh tokens, password reset tokens and password
/// changes. Procedures: StoredProcedures/01_Auth.sql.
/// </summary>
public sealed class AuthDAL(DbHelper db)
{
    /// <summary>
    /// Finds the active account with this e-mail.
    /// Procedure: USP_Tuition_GetActiveUserByEmail.
    /// </summary>
    /// <param name="email">E-mail address, already trimmed and lower-cased by the BAL.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The account, or null when no active account uses the address.</returns>
    public Task<AppUser?> GetActiveUserByEmail(string email, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveUserByEmail", MapUser, ct, Db.In("p_Email", email));

    /// <summary>
    /// Finds the active account with this id.
    /// Procedure: USP_Tuition_GetActiveUserById.
    /// </summary>
    /// <param name="userId">User id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The account, or null when it does not exist or is inactive.</returns>
    public Task<AppUser?> GetActiveUserById(int userId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveUserById", MapUser, ct, Db.In("p_UserId", userId));

    /// <summary>
    /// Finds the active student account that owns an admission number.
    /// Procedure: USP_Tuition_GetActiveStudentUserByAdmissionNumber.
    /// </summary>
    /// <param name="admissionNumber">Admission number as typed on the sign-in screen.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The student's account, or null.</returns>
    public Task<AppUser?> GetActiveStudentUserByAdmissionNumber(string admissionNumber, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveStudentUserByAdmissionNumber", MapUser, ct, Db.In("p_AdmissionNumber", admissionNumber));

    /// <summary>
    /// Stores a new refresh token.
    /// Procedure: USP_Tuition_InsertRefreshToken.
    /// </summary>
    /// <param name="token">The token to insert; only its hash is stored.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertRefreshToken(RefreshToken token, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_InsertRefreshToken", ct, RefreshTokenParameters(token));

    /// <summary>
    /// Finds a refresh token by the SHA-256 hash of its raw value.
    /// Procedure: USP_Tuition_GetRefreshTokenByHash.
    /// </summary>
    /// <param name="tokenHash">The SHA-256 hash of the token.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The token (revoked or not), or null.</returns>
    public Task<RefreshToken?> GetRefreshTokenByHash(string tokenHash, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetRefreshTokenByHash", MapRefreshToken, ct, Db.In("p_TokenHash", tokenHash));

    /// <summary>
    /// Revokes one token. Used when a token is expired or its account is gone.
    /// Procedure: USP_Tuition_RevokeRefreshToken.
    /// </summary>
    /// <param name="token">The token as it was read (its Version is checked).</param>
    /// <param name="revokedAtUtc">Time of revocation.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task RevokeRefreshToken(RefreshToken token, DateTime revokedAtUtc, CancellationToken ct) =>
        db.ScalarAsync(
            "USP_Tuition_RevokeRefreshToken",
            ct,
            Db.In("p_Id", token.Id),
            Db.In("p_Version", token.Version),
            Db.In("p_RevokedAtUtc", revokedAtUtc),
            Db.In("p_ReplacedByTokenHash", null));

    /// <summary>
    /// Rotates a refresh token in one transaction: revokes the old token (only if no other request
    /// has changed it since it was read) and stores its replacement.
    /// Procedures: USP_Tuition_RevokeRefreshToken, USP_Tuition_InsertRefreshToken.
    /// </summary>
    /// <param name="current">The token being used, as it was read.</param>
    /// <param name="next">The replacement token.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>False when another request rotated the same token first; nothing is saved then.</returns>
    public Task<bool> RotateRefreshToken(RefreshToken current, RefreshToken next, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                var affected = Convert.ToInt32(await tx.ScalarAsync(
                    "USP_Tuition_RevokeRefreshToken",
                    ct,
                    Db.In("p_Id", current.Id),
                    Db.In("p_Version", current.Version),
                    Db.In("p_RevokedAtUtc", next.CreatedAtUtc),
                    Db.In("p_ReplacedByTokenHash", next.TokenHash)));
                if (affected == 0) return false;
                await tx.ExecuteAsync("USP_Tuition_InsertRefreshToken", ct, RefreshTokenParameters(next));
                return true;
            },
            ct);

    /// <summary>
    /// Revokes every active token from one sign-in (an old token was reused, so it may be stolen).
    /// Procedure: USP_Tuition_RevokeRefreshTokenFamily.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="familyId">The sign-in family the token belongs to.</param>
    /// <param name="revokedAtUtc">The time to record as revoked (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task RevokeRefreshTokenFamily(int userId, Guid familyId, DateTime revokedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_RevokeRefreshTokenFamily", ct,
            Db.In("p_UserId", userId), Db.In("p_FamilyId", familyId.ToString()), Db.In("p_RevokedAtUtc", revokedAtUtc));

    /// <summary>
    /// Revokes the user's active token with this hash (sign out on one device). Does nothing
    /// when the token is unknown or already revoked.
    /// Procedure: USP_Tuition_RevokeActiveRefreshToken.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="tokenHash">The SHA-256 hash of the token.</param>
    /// <param name="revokedAtUtc">The time to record as revoked (UTC).</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task RevokeActiveRefreshToken(int userId, string tokenHash, DateTime revokedAtUtc, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_RevokeActiveRefreshToken", ct,
            Db.In("p_UserId", userId), Db.In("p_TokenHash", tokenHash), Db.In("p_RevokedAtUtc", revokedAtUtc));

    /// <summary>
    /// Stores a new password reset token and invalidates the user's older unused ones, in one transaction.
    /// Procedures: USP_Tuition_ExpireUnusedResetTokens, USP_Tuition_InsertPasswordResetToken.
    /// </summary>
    /// <param name="token">The token row.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task InsertPasswordResetToken(PasswordResetToken token, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                await tx.ExecuteAsync(
                    "USP_Tuition_ExpireUnusedResetTokens",
                    ct,
                    Db.In("p_UserId", token.UserId),
                    Db.In("p_UsedAtUtc", token.CreatedAtUtc));
                await tx.ExecuteAsync(
                    "USP_Tuition_InsertPasswordResetToken",
                    ct,
                    Db.In("p_UserId", token.UserId),
                    Db.In("p_TokenHash", token.TokenHash),
                    Db.In("p_CreatedAtUtc", token.CreatedAtUtc),
                    Db.In("p_ExpiresAtUtc", token.ExpiresAtUtc));
                return true;
            },
            ct);

    /// <summary>
    /// Finds a password reset token by its hash.
    /// Procedure: USP_Tuition_GetPasswordResetTokenByHash.
    /// </summary>
    /// <param name="tokenHash">The SHA-256 hash of the token.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The token, or null.</returns>
    public Task<PasswordResetToken?> GetPasswordResetTokenByHash(string tokenHash, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetPasswordResetTokenByHash", r => new PasswordResetToken
        {
            Id = r.Long("Id"),
            UserId = r.Int("UserId"),
            TokenHash = r.Str("TokenHash"),
            CreatedAtUtc = r.DateTime("CreatedAtUtc"),
            ExpiresAtUtc = r.DateTime("ExpiresAtUtc"),
            UsedAtUtc = r.NullableDateTime("UsedAtUtc"),
        }, ct, Db.In("p_TokenHash", tokenHash));

    /// <summary>
    /// Saves a new password and signs the user out of every device, in one transaction. When a
    /// reset token was used, it is marked as used in the same transaction.
    /// Procedures: USP_Tuition_UpdateUserPassword, USP_Tuition_MarkPasswordResetTokenUsed, USP_Tuition_RevokeUserRefreshTokens.
    /// </summary>
    /// <param name="userId">Account whose password changes.</param>
    /// <param name="passwordHash">BCrypt hash of the new password.</param>
    /// <param name="resetTokenId">The reset token used, or null for a normal password change.</param>
    /// <param name="nowUtc">Time stamp for UpdatedDate, UsedAtUtc and RevokedAtUtc.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdatePassword(int userId, string passwordHash, long? resetTokenId, DateTime nowUtc, CancellationToken ct) =>
        db.InTransactionAsync(
            async tx =>
            {
                await tx.ExecuteAsync(
                    "USP_Tuition_UpdateUserPassword",
                    ct,
                    Db.In("p_UserId", userId),
                    Db.In("p_PasswordHash", passwordHash),
                    Db.In("p_UpdatedDate", nowUtc));
                if (resetTokenId.HasValue)
                    await tx.ExecuteAsync(
                        "USP_Tuition_MarkPasswordResetTokenUsed",
                        ct,
                        Db.In("p_Id", resetTokenId.Value),
                        Db.In("p_UsedAtUtc", nowUtc));
                await tx.ExecuteAsync(
                    "USP_Tuition_RevokeUserRefreshTokens",
                    ct,
                    Db.In("p_UserId", userId),
                    Db.In("p_RevokedAtUtc", nowUtc));
                return true;
            },
            ct);

    // ---- mapping ----

    /// <summary>Maps a tuition_users row (all columns) to <see cref="AppUser"/>. Shared by other DAL classes.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <returns>The mapped user.</returns>
    internal static AppUser MapUser(DbDataReader r) => new()
    {
        Id = r.Int("Id"),
        Email = r.Str("Email"),
        PasswordHash = r.Str("PasswordHash"),
        FirstName = r.Str("FirstName"),
        LastName = r.Str("LastName"),
        Role = r.Str("Role"),
        IsActive = r.Bool("IsActive"),
        CreatedDate = r.DateTime("CreatedDate"),
        EmployeeNumber = r.NullableStr("EmployeeNumber"),
        Phone = r.NullableStr("Phone"),
        Gender = r.NullableStr("Gender"),
        DateOfBirth = r.NullableDate("DateOfBirth"),
        Address = r.NullableStr("Address"),
        Qualification = r.NullableStr("Qualification"),
        Specialization = r.NullableStr("Specialization"),
        JoiningDate = r.NullableDate("JoiningDate"),
        UpdatedDate = r.NullableDateTime("UpdatedDate"),
    };

    private static RefreshToken MapRefreshToken(DbDataReader r) => new()
    {
        Id = r.Long("Id"),
        UserId = r.Int("UserId"),
        TokenHash = r.Str("TokenHash"),
        FamilyId = r.Guid("FamilyId"),
        CreatedAtUtc = r.DateTime("CreatedAtUtc"),
        ExpiresAtUtc = r.DateTime("ExpiresAtUtc"),
        RevokedAtUtc = r.NullableDateTime("RevokedAtUtc"),
        ReplacedByTokenHash = r.NullableStr("ReplacedByTokenHash"),
        CreatedByIp = r.NullableStr("CreatedByIp"),
        Version = r.Int("Version"),
    };

    private static MySqlParameter[] RefreshTokenParameters(RefreshToken t) =>
    [
        Db.In("p_UserId", t.UserId), Db.In("p_TokenHash", t.TokenHash), Db.In("p_FamilyId", t.FamilyId.ToString()),
        Db.In("p_CreatedAtUtc", t.CreatedAtUtc), Db.In("p_ExpiresAtUtc", t.ExpiresAtUtc), Db.In("p_CreatedByIp", t.CreatedByIp)
    ];
}
