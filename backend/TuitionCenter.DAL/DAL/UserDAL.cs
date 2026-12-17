using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for login accounts shared by every role. Procedures: StoredProcedures/02_People.sql.
/// </summary>
public sealed class UserDAL(DbHelper db)
{
    /// <summary>
    /// Checks whether an e-mail address is already used by another account.
    /// Procedure: USP_Tuition_UserEmailExists.
    /// </summary>
    /// <param name="email">E-mail, already trimmed and lower-cased.</param>
    /// <param name="exceptUserId">The account being edited (it may keep its own address), or null when creating.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the address is taken.</returns>
    public async Task<bool> EmailExists(string email, int? exceptUserId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync(
            "USP_Tuition_UserEmailExists",
            ct,
            Db.In("p_Email", email),
            Db.In("p_ExceptUserId", exceptUserId)));

    /// <summary>
    /// Returns the role of each account in a list (used to build per-role notification links).
    /// Procedure: USP_Tuition_ListUserRoles.
    /// </summary>
    /// <param name="userIds">The users to notify.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<UserRoleResponse>> ListUserRoles(IReadOnlyCollection<int> userIds, CancellationToken ct) =>
        db.QueryAsync(
            "USP_Tuition_ListUserRoles",
            r => new UserRoleResponse(r.Int("Id"), r.Str("Role")),
            ct,
            Db.In("p_UserIds", Db.IdList(userIds)));

    /// <summary>
    /// Ids of every active student and teacher account (recipients of a centre-wide announcement).
    /// Procedure: USP_Tuition_ListActiveStudentAndTeacherIds.
    /// </summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    /// <summary>The active user's profile card, or null. SP: USP_Tuition_GetUserProfile.</summary>
    /// <param name="userId">The user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The profile, or null when the user is missing or inactive.</returns>
    public Task<UserProfileResponse?> GetUserProfile(int userId, CancellationToken ct) =>
        db.QuerySingleAsync(
            "USP_Tuition_GetUserProfile",
            r => new UserProfileResponse(r.Int("Id"), r.Str("Email"), r.Str("FirstName"), r.Str("LastName"), r.Str("Role"),
                r.NullableStr("ProfileImage")),
            ct,
            Db.In("p_UserId", userId));

    /// <summary>Sets or clears (null) the user's profile photo file name. SP: USP_Tuition_UpdateUserProfileImage.</summary>
    /// <param name="userId">The user's id.</param>
    /// <param name="profileImage">The stored file name, or null to clear it.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the row is saved.</returns>
    public Task UpdateUserProfileImage(int userId, string? profileImage, CancellationToken ct) =>
        db.ExecuteAsync(
            "USP_Tuition_UpdateUserProfileImage",
            ct,
            Db.In("p_UserId", userId),
            Db.In("p_ProfileImage", profileImage),
            Db.In("p_UpdatedDate", DateTime.UtcNow));

    public Task<List<int>> ListActiveStudentAndTeacherIds(CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListActiveStudentAndTeacherIds", r => r.Int("Id"), ct);

    /// <summary>
    /// Inserts a login account through an open transaction. IsActive is set to true.
    /// Procedure: USP_Tuition_InsertUser.
    /// </summary>
    /// <param name="tx">The transaction the insert belongs to (accounts are always created together with another record).</param>
    /// <param name="user">The account to insert; its Id is filled in afterwards.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    internal static async Task InsertUser(DbTransactionContext tx, AppUser user, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await tx.ExecuteAsync("USP_Tuition_InsertUser", ct, UserParameters(user, newId));
        user.Id = Convert.ToInt32(newId.Value);
    }

    /// <summary>Inserts a login account on its own (teachers have no other record).</summary>
    /// <param name="user">The user account row.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    internal async Task InsertUser(AppUser user, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync("USP_Tuition_InsertUser", ct, UserParameters(user, newId));
        user.Id = Convert.ToInt32(newId.Value);
    }

    private static MySqlParameter[] UserParameters(AppUser u, MySqlParameter newId) =>
    [
        Db.In(
            "p_Email",
            u.Email), Db.In("p_PasswordHash", u.PasswordHash), Db.In("p_FirstName", u.FirstName), Db.In("p_LastName", u.LastName),
        Db.In("p_Role", u.Role), Db.In("p_Phone", u.Phone), Db.In("p_Gender", u.Gender), Db.In("p_DateOfBirth", u.DateOfBirth),
        Db.In("p_Address", u.Address), Db.In("p_Qualification", u.Qualification), Db.In("p_Specialization", u.Specialization),
        Db.In("p_JoiningDate", u.JoiningDate), Db.In("p_CreatedDate", u.CreatedDate), newId
    ];
}
