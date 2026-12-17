using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;

namespace TuitionCenter.API.Controllers;

/// <summary>
/// Base class for every controller. Controllers stay thin: read the request, call one BAL
/// method, and send its <see cref="ServiceResult"/> back with <see cref="Respond"/>.
/// No business rules, validation or database code belong in a controller.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>The signed-in user's id (from the JWT "nameidentifier" claim).</summary>
    protected int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>The signed-in user's role: Admin, Teacher or Student.</summary>
    protected string Role => User.FindFirstValue(ClaimTypes.Role)!;

    /// <summary>This API's scheme and host (for example http://localhost:5080), used to build download links.</summary>
    protected string BaseUrl => $"{Request.Scheme}://{Request.Host}";

    /// <summary>Sends a BAL result with its status code and standard JSON envelope.</summary>
    /// <param name="result">The BAL result.</param>
    /// <returns>The HTTP response.</returns>
    protected IActionResult Respond(ServiceResult result) => StatusCode(result.StatusCode, result.Body);

    /// <summary>Hands an uploaded form file to the BAL without exposing ASP.NET types to it.</summary>
    /// <param name="file">The multipart form file, or null when none was sent.</param>
    /// <returns>The BAL's view of the file, or null.</returns>
    protected static UploadFileRequest? ToUploadRequest(IFormFile? file) =>
        file is null ? null : new UploadFileRequest(file.FileName, file.ContentType, file.Length, file.OpenReadStream);
}
