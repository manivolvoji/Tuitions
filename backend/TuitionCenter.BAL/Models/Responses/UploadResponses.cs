namespace TuitionCenter.BAL.Models.Responses;

/// <summary>A file accepted and stored by <see cref="UploadBAL"/>.</summary>
/// <param name="Name">The stored name: a new GUID plus the lower-case extension.</param>
/// <param name="OriginalName">The name the user uploaded (path removed).</param>
/// <param name="Size">The size in bytes.</param>
public sealed record UploadedFileResponse(string Name, string OriginalName, long Size);

/// <summary>The outcome of a download request.</summary>
/// <param name="StatusCode">200 when the file may be sent; 403 when the user may not read it; 404 when the name is invalid or the file is missing.</param>
/// <param name="Path">The file's path when <paramref name="StatusCode"/> is 200.</param>
public sealed record UploadDownloadResponse(int StatusCode, string? Path);
