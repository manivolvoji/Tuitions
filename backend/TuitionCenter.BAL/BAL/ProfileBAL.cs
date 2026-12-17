using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Interfaces;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL.Models.Responses;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>
/// The signed-in user's own profile card (name, role, email) and profile photo, for every role.
/// Photos are PNG or JPG up to 2 MB, stored with the other uploads and readable only by their owner.
/// DAL: UserDAL.GetUserProfile (USP_Tuition_GetUserProfile), UserDAL.UpdateUserProfileImage (USP_Tuition_UpdateUserProfileImage).
/// </summary>
public sealed class ProfileBAL(UserDAL userDal, UploadBAL uploads, IUploadStorage storage)
{
    /// <summary>The largest profile photo accepted, in bytes (2 MB).</summary>
    public const long MaxPhotoSize = 2 * 1024 * 1024;

    private static readonly string[] PhotoExtensions = [".png", ".jpg", ".jpeg"];

    /// <summary>The signed-in user's profile card.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the profile, or 404 when the account is missing or inactive.</returns>
    public async Task<ServiceResult> Me(int userId, CancellationToken ct)
    {
        var profile = await userDal.GetUserProfile(userId, ct);
        if (profile is null) return ApiReply.Fail(404, "Account not found");
        return ApiReply.Create(200, "Profile loaded", ToCard(profile));
    }

    /// <summary>Saves a new profile photo for the signed-in user and removes the previous one.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="file">The uploaded PNG or JPG.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the updated profile, or 400 when the file is not a PNG/JPG up to 2 MB.</returns>
    public async Task<ServiceResult> UploadPhoto(int userId, UploadFileRequest? file, CancellationToken ct)
    {
        var profile = await userDal.GetUserProfile(userId, ct);
        if (profile is null) return ApiReply.Fail(404, "Account not found");
        if (file is null || file.Length is <= 0 or > MaxPhotoSize) return ApiReply.Fail(400, "Choose a PNG or JPG photo up to 2 MB.");
        if (!PhotoExtensions.Contains(Path.GetExtension(file.FileName ?? ""), StringComparer.OrdinalIgnoreCase))
            return ApiReply.Fail(400, "Profile photos must be PNG or JPG.");

        // UploadBAL checks the content type and the file signature, then stores it under a new GUID name.
        var (stored, error) = await uploads.Store(file, ct);
        if (stored is null) return ApiReply.Fail(400, error!);

        await userDal.UpdateUserProfileImage(userId, stored.Name, ct);
        DeleteQuietly(profile.ProfileImage);
        return ApiReply.Create(200, "Profile photo updated", ToCard(profile with { ProfileImage = stored.Name }));
    }

    /// <summary>Removes the signed-in user's profile photo.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>200 with the updated profile.</returns>
    public async Task<ServiceResult> RemovePhoto(int userId, CancellationToken ct)
    {
        var profile = await userDal.GetUserProfile(userId, ct);
        if (profile is null) return ApiReply.Fail(404, "Account not found");
        await userDal.UpdateUserProfileImage(userId, null, ct);
        DeleteQuietly(profile.ProfileImage);
        return ApiReply.Create(200, "Profile photo removed", ToCard(profile with { ProfileImage = null }));
    }

    /// <summary>The file path and content type of the signed-in user's photo, or null when there is none.</summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The path and content type, or null.</returns>
    public async Task<(string Path, string ContentType)?> Photo(int userId, CancellationToken ct)
    {
        var name = (await userDal.GetUserProfile(userId, ct))?.ProfileImage;
        if (string.IsNullOrEmpty(name) || !storage.Exists(name)) return null;
        var contentType = Path.GetExtension(name).Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        return (storage.GetPath(name), contentType);
    }

    private static object ToCard(DAL.Models.UserProfileResponse p) => new
    {
        p.Id,
        p.FirstName,
        p.LastName,
        fullName = $"{p.FirstName} {p.LastName}".Trim(),
        p.Email,
        p.Role,
        hasPhoto = !string.IsNullOrEmpty(p.ProfileImage),
        // Changes whenever the photo changes, so the web app can refresh a cached image.
        photoVersion = p.ProfileImage is { Length: >= 8 } name ? name[..8] : null
    };

    private void DeleteQuietly(string? storedName)
    {
        if (string.IsNullOrEmpty(storedName) || !storage.Exists(storedName)) return;
        try { File.Delete(storage.GetPath(storedName)); }
        catch (IOException) { /* An old photo left on disk is harmless. */ }
        catch (UnauthorizedAccessException) { }
    }
}
