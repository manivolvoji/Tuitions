-- =====================================================================================
-- Auth module: sign-in lookups, refresh tokens, password reset tokens and passwords.
-- Tables: tuition_users, tuition_students, tuition_refresh_tokens, tuition_password_reset_tokens
-- =====================================================================================
DELIMITER $$

-- Returns the active account with this e-mail (compared case-insensitively by the column collation).
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveUserByEmail $$
CREATE PROCEDURE USP_Tuition_GetActiveUserByEmail(IN p_Email VARCHAR(255))
BEGIN
    SELECT Id, Email, PasswordHash, FirstName, LastName, Role, IsActive, CreatedDate, EmployeeNumber, Phone,
           Gender, DateOfBirth, Address, Qualification, Specialization, JoiningDate, UpdatedDate
    FROM tuition_users
    WHERE Email = p_Email AND IsActive = 1
    LIMIT 1;
END $$

-- Returns the active account with this id.
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveUserById $$
CREATE PROCEDURE USP_Tuition_GetActiveUserById(IN p_UserId INT)
BEGIN
    SELECT Id, Email, PasswordHash, FirstName, LastName, Role, IsActive, CreatedDate, EmployeeNumber, Phone,
           Gender, DateOfBirth, Address, Qualification, Specialization, JoiningDate, UpdatedDate
    FROM tuition_users
    WHERE Id = p_UserId AND IsActive = 1
    LIMIT 1;
END $$

-- Returns the active student account for an admission number (students may sign in with it).
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveStudentUserByAdmissionNumber $$
CREATE PROCEDURE USP_Tuition_GetActiveStudentUserByAdmissionNumber(IN p_AdmissionNumber VARCHAR(255))
BEGIN
    SELECT u.Id, u.Email, u.PasswordHash, u.FirstName, u.LastName, u.Role, u.IsActive, u.CreatedDate, u.EmployeeNumber, u.Phone,
           u.Gender, u.DateOfBirth, u.Address, u.Qualification, u.Specialization, u.JoiningDate, u.UpdatedDate
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    WHERE s.AdmissionNumber = p_AdmissionNumber AND s.Status = 'Active'
      AND u.IsActive = 1 AND u.Role = 'Student'
    LIMIT 1;
END $$

-- Stores a new refresh token (only its SHA-256 hash).
DROP PROCEDURE IF EXISTS USP_Tuition_InsertRefreshToken $$
CREATE PROCEDURE USP_Tuition_InsertRefreshToken(
    IN p_UserId INT, IN p_TokenHash VARCHAR(64), IN p_FamilyId CHAR(36),
    IN p_CreatedAtUtc DATETIME(6), IN p_ExpiresAtUtc DATETIME(6), IN p_CreatedByIp VARCHAR(45))
BEGIN
    INSERT INTO tuition_refresh_tokens (UserId, TokenHash, FamilyId, CreatedAtUtc, ExpiresAtUtc, CreatedByIp, Version)
    VALUES (p_UserId, p_TokenHash, p_FamilyId, p_CreatedAtUtc, p_ExpiresAtUtc, p_CreatedByIp, 0);
END $$

-- Returns a refresh token by its hash, revoked or not.
DROP PROCEDURE IF EXISTS USP_Tuition_GetRefreshTokenByHash $$
CREATE PROCEDURE USP_Tuition_GetRefreshTokenByHash(IN p_TokenHash VARCHAR(64))
BEGIN
    SELECT Id, UserId, TokenHash, FamilyId, CreatedAtUtc, ExpiresAtUtc, RevokedAtUtc, ReplacedByTokenHash, CreatedByIp, Version
    FROM tuition_refresh_tokens
    WHERE TokenHash = p_TokenHash
    LIMIT 1;
END $$

-- Revokes one refresh token if it still has the expected version (optimistic concurrency).
-- Returns Affected = 0 when another request changed the token first.
DROP PROCEDURE IF EXISTS USP_Tuition_RevokeRefreshToken $$
CREATE PROCEDURE USP_Tuition_RevokeRefreshToken(
    IN p_Id BIGINT, IN p_Version INT, IN p_RevokedAtUtc DATETIME(6), IN p_ReplacedByTokenHash VARCHAR(64))
BEGIN
    UPDATE tuition_refresh_tokens
    SET RevokedAtUtc = p_RevokedAtUtc,
        ReplacedByTokenHash = COALESCE(p_ReplacedByTokenHash, ReplacedByTokenHash),
        Version = Version + 1
    WHERE Id = p_Id AND Version = p_Version;
    SELECT ROW_COUNT() AS Affected;
END $$

-- Revokes every active token of one sign-in (used when an old token is reused).
DROP PROCEDURE IF EXISTS USP_Tuition_RevokeRefreshTokenFamily $$
CREATE PROCEDURE USP_Tuition_RevokeRefreshTokenFamily(IN p_UserId INT, IN p_FamilyId CHAR(36), IN p_RevokedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_refresh_tokens
    SET RevokedAtUtc = p_RevokedAtUtc, Version = Version + 1
    WHERE UserId = p_UserId AND FamilyId = p_FamilyId AND RevokedAtUtc IS NULL;
END $$

-- Revokes every active token of a user (sign out everywhere after a password change).
DROP PROCEDURE IF EXISTS USP_Tuition_RevokeUserRefreshTokens $$
CREATE PROCEDURE USP_Tuition_RevokeUserRefreshTokens(IN p_UserId INT, IN p_RevokedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_refresh_tokens
    SET RevokedAtUtc = p_RevokedAtUtc, Version = Version + 1
    WHERE UserId = p_UserId AND RevokedAtUtc IS NULL;
END $$

-- Revokes the user's active token with this hash (sign out on this device).
DROP PROCEDURE IF EXISTS USP_Tuition_RevokeActiveRefreshToken $$
CREATE PROCEDURE USP_Tuition_RevokeActiveRefreshToken(IN p_UserId INT, IN p_TokenHash VARCHAR(64), IN p_RevokedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_refresh_tokens
    SET RevokedAtUtc = p_RevokedAtUtc, Version = Version + 1
    WHERE UserId = p_UserId AND TokenHash = p_TokenHash AND RevokedAtUtc IS NULL;
END $$

-- Marks every unused reset link of a user as used, so only the newest link works.
DROP PROCEDURE IF EXISTS USP_Tuition_ExpireUnusedResetTokens $$
CREATE PROCEDURE USP_Tuition_ExpireUnusedResetTokens(IN p_UserId INT, IN p_UsedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_password_reset_tokens SET UsedAtUtc = p_UsedAtUtc
    WHERE UserId = p_UserId AND UsedAtUtc IS NULL;
END $$

-- Stores a new password reset token (only its hash).
DROP PROCEDURE IF EXISTS USP_Tuition_InsertPasswordResetToken $$
CREATE PROCEDURE USP_Tuition_InsertPasswordResetToken(
    IN p_UserId INT, IN p_TokenHash VARCHAR(64), IN p_CreatedAtUtc DATETIME(6), IN p_ExpiresAtUtc DATETIME(6))
BEGIN
    INSERT INTO tuition_password_reset_tokens (UserId, TokenHash, CreatedAtUtc, ExpiresAtUtc)
    VALUES (p_UserId, p_TokenHash, p_CreatedAtUtc, p_ExpiresAtUtc);
END $$

-- Returns a password reset token by its hash.
DROP PROCEDURE IF EXISTS USP_Tuition_GetPasswordResetTokenByHash $$
CREATE PROCEDURE USP_Tuition_GetPasswordResetTokenByHash(IN p_TokenHash VARCHAR(64))
BEGIN
    SELECT Id, UserId, TokenHash, CreatedAtUtc, ExpiresAtUtc, UsedAtUtc
    FROM tuition_password_reset_tokens
    WHERE TokenHash = p_TokenHash
    LIMIT 1;
END $$

-- Marks one reset token as used.
DROP PROCEDURE IF EXISTS USP_Tuition_MarkPasswordResetTokenUsed $$
CREATE PROCEDURE USP_Tuition_MarkPasswordResetTokenUsed(IN p_Id BIGINT, IN p_UsedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_password_reset_tokens SET UsedAtUtc = p_UsedAtUtc WHERE Id = p_Id;
END $$

-- Saves a new password hash for a user.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateUserPassword $$
CREATE PROCEDURE USP_Tuition_UpdateUserPassword(IN p_UserId INT, IN p_PasswordHash LONGTEXT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_users SET PasswordHash = p_PasswordHash, UpdatedDate = p_UpdatedDate WHERE Id = p_UserId;
END $$

-- Returns the signed-in user's profile card: name, role, email and profile photo file name.
DROP PROCEDURE IF EXISTS USP_Tuition_GetUserProfile $$
CREATE PROCEDURE USP_Tuition_GetUserProfile(IN p_UserId INT)
BEGIN
    SELECT Id, Email, FirstName, LastName, Role, ProfileImage
    FROM tuition_users
    WHERE Id = p_UserId AND IsActive = 1
    LIMIT 1;
END $$

-- Sets (or clears, with NULL) a user's profile photo file name.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateUserProfileImage $$
CREATE PROCEDURE USP_Tuition_UpdateUserProfileImage(IN p_UserId INT, IN p_ProfileImage VARCHAR(64), IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_users SET ProfileImage = p_ProfileImage, UpdatedDate = p_UpdatedDate WHERE Id = p_UserId;
END $$

DELIMITER ;
