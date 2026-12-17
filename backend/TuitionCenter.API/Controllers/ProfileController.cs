using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>The signed-in user's own profile card and profile photo. Every role may use it, only for themselves.</summary>
[Route("api/profile")]
[Authorize]
public sealed class ProfileController(ProfileBAL profile) : ApiControllerBase
{
    /// <summary>GET /api/profile — name, role, email and whether a photo is set.</summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope with the profile card.</returns>
    [HttpGet]
    public async Task<IActionResult> Me(CancellationToken ct) => Respond(await profile.Me(UserId, ct));

    /// <summary>POST /api/profile/photo — upload a PNG or JPG (up to 2 MB) as the profile photo.</summary>
    /// <param name="file">The photo, sent as multipart form field "file".</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope with the updated profile card.</returns>
    [HttpPost("photo")]
    [RequestSizeLimit(ProfileBAL.MaxPhotoSize + 64 * 1024)]
    public async Task<IActionResult> UploadPhoto(IFormFile file, CancellationToken ct)
        => Respond(await profile.UploadPhoto(UserId, ToUploadRequest(file), ct));

    /// <summary>DELETE /api/profile/photo — remove the profile photo.</summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope with the updated profile card.</returns>
    [HttpDelete("photo")]
    public async Task<IActionResult> RemovePhoto(CancellationToken ct) => Respond(await profile.RemovePhoto(UserId, ct));

    /// <summary>GET /api/profile/photo — the signed-in user's photo as an image, or 404 when none is set.</summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The image file.</returns>
    [HttpGet("photo")]
    public async Task<IActionResult> Photo(CancellationToken ct)
    {
        var photo = await profile.Photo(UserId, ct);
        if (photo is null) return NotFound();
        Response.Headers.CacheControl = "private, no-cache";
        return PhysicalFile(photo.Value.Path, photo.Value.ContentType);
    }
}
