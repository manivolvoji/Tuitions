using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>
/// File uploads (PDF, Word, images up to 10 MB). Every rule (accepted files, naming, who may download)
/// is in <see cref="UploadBAL"/>; files are kept by the API's UploadFileStore.
/// </summary>
[Route("api/uploads")]
[Authorize]
public sealed class UploadController(UploadBAL uploads) : ApiControllerBase
{
    /// <summary>
    /// POST /api/uploads — handled by <see cref="UploadBAL.Upload"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="file">The uploaded file (multipart form field "file").</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [RequestSizeLimit(UploadBAL.MaxFileSize)]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
        => Respond(await uploads.Upload(ToUploadRequest(file), BaseUrl, ct));

    /// <summary>
    /// GET /api/uploads/{name} — handled by <see cref="UploadBAL.Download"/>, which decides 404 / 403 / allowed.
    /// </summary>
    /// <param name="name">The stored file name.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or an empty 403 / 404.</returns>
    [HttpGet("{name}")]
    public async Task<IActionResult> Download(string name, CancellationToken ct)
    {
        var result = await uploads.Download(UserId, Role, name, ct);
        return result.StatusCode switch
        {
            403 => Forbid(),
            404 => NotFound(),
            _ => PhysicalFile(result.Path!, "application/octet-stream", enableRangeProcessing: true)
        };
    }
}
