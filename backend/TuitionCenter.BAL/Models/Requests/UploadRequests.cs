namespace TuitionCenter.BAL.Models.Requests;

/// <summary>
/// An uploaded file as the BAL sees it, built by the API from the multipart form field "file".
/// </summary>
/// <param name="FileName">The name the user's browser sent.</param>
/// <param name="ContentType">The content type the browser sent.</param>
/// <param name="Length">The size in bytes.</param>
/// <param name="OpenRead">Opens the file content; may be called more than once.</param>
public sealed record UploadFileRequest(string? FileName, string? ContentType, long Length, Func<Stream> OpenRead);
