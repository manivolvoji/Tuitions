using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Interfaces;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL.Models.Responses;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>
/// Business rules for uploaded files (study material, homework and answers):
/// which files are accepted (PDF, DOC, DOCX, PNG, JPG up to 10 MB, content matching the extension),
/// how they are named (a new GUID, so names cannot be guessed or collide), and who may download them
/// (admins every file; students and teachers only files linked from material, homework or submissions
/// they can already see). Storage itself is <see cref="IUploadStorage"/>.
/// </summary>
public sealed class UploadBAL(IUploadStorage storage, StudentDAL studentDal, StudyMaterialDAL studyMaterialDal)
{
    /// <summary>The largest file accepted: 10 MB.</summary>
    public const long MaxFileSize = 10 * 1024 * 1024;

    private static readonly IReadOnlyDictionary<string, string[]> AllowedTypes
        = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ["application/pdf"],
            [".png"] = ["image/png"],
            [".jpg"] = ["image/jpeg"],
            [".jpeg"] = ["image/jpeg"],
            [".doc"] = ["application/msword", "application/octet-stream"],
            [".docx"] = ["application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/octet-stream"]
        };

    /// <summary>
    /// Accepts and stores a file (admins and teachers; the controller's policy checks the role).
    /// Validations: see <see cref="Store"/>.
    /// </summary>
    /// <param name="file">The uploaded file, or null when the form had none.</param>
    /// <param name="baseUrl">The API's scheme and host, used to build the download link.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>200 "File uploaded." with the download url, original file name and size; or 400 with the reason.</returns>
    public async Task<ServiceResult> Upload(UploadFileRequest? file, string baseUrl, CancellationToken ct)
    {
        var (stored, error) = await Store(file, ct);
        if (stored is null) return ApiReply.Fail(400, error!);
        return ApiReply.Create(200, "File uploaded.", new
        {
            url = FileUrl(baseUrl, stored.Name),
            fileName = stored.OriginalName,
            size = stored.Size,
        });
    }

    /// <summary>
    /// Validates a file and, if it passes, stores it under a new random name.
    /// Validations, in order: a file of 1 byte to 10 MB ("Choose a file smaller than 10 MB."); a supported
    /// extension with a matching content type ("Supported files are PDF, DOC, DOCX, PNG and JPG."); the first
    /// bytes match the extension ("The file content does not match its extension.").
    /// </summary>
    /// <param name="file">The uploaded file, or null.</param>
    /// <param name="ct">Cancels the read and write.</param>
    /// <returns>The stored file, or null and the error message to show.</returns>
    public async Task<(UploadedFileResponse? Upload, string? Error)> Store(UploadFileRequest? file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > MaxFileSize) return (null, "Choose a file smaller than 10 MB.");
        var originalName = Path.GetFileName(file.FileName ?? "");
        var extension = Path.GetExtension(originalName);
        if (!AllowedTypes.TryGetValue(extension, out var types) || !types.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            return (null, "Supported files are PDF, DOC, DOCX, PNG and JPG.");

        var header = new byte[8];
        int read;
        await using (var input = file.OpenRead()) read = await input.ReadAsync(header, ct);
        if (!HasExpectedSignature(extension, header.AsSpan(0, read))) return (null, "The file content does not match its extension.");

        var name = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        await using (var content = file.OpenRead()) await storage.SaveAsync(name, content, ct);
        return (new UploadedFileResponse(name, originalName, file.Length), null);
    }

    /// <summary>
    /// Decides whether a stored file may be downloaded.
    /// Rules, in order: the name must look like a stored name (404); the user must be allowed to read it,
    /// see <see cref="CanReadAsync"/> (403); the file must exist (404).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role.</param>
    /// <param name="name">The stored file name from the URL.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The status to answer with and, for 200, the file's path.</returns>
    public async Task<UploadDownloadResponse> Download(int userId, string role, string name, CancellationToken ct)
    {
        if (!IsStoredName(name)) return new UploadDownloadResponse(404, null);
        if (!await CanReadAsync(userId, role, name, ct)) return new UploadDownloadResponse(403, null);
        return storage.Exists(name) ? new UploadDownloadResponse(200, storage.GetPath(name)) : new UploadDownloadResponse(404, null);
    }

    /// <summary>
    /// True when the user may download the file.
    /// Rules: admins always; students need an active student record and the file linked from their class's
    /// active material or homework, or from their own submission; teachers need it linked from material,
    /// homework or a submission for a class + subject they teach.
    /// DAL: StudentDAL.GetStudentByUserId, StudyMaterialDAL.IsFileVisibleToStudent (USP_Tuition_IsFileVisibleToStudent),
    /// StudyMaterialDAL.IsFileVisibleToTeacher (USP_Tuition_IsFileVisibleToTeacher).
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role.</param>
    /// <param name="fileName">The stored file name.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>True if the file may be sent.</returns>
    public async Task<bool> CanReadAsync(int userId, string role, string fileName, CancellationToken ct)
    {
        if (role == "Admin") return true;
        var urlSuffix = $"/api/uploads/{fileName}";
        if (role == "Student")
        {
            var student = await studentDal.GetStudentByUserId(userId, activeOnly: true, ct);
            return student is not null && await studyMaterialDal.IsFileVisibleToStudent(student.Id, student.ClassRoomId, urlSuffix, ct);
        }
        return role == "Teacher" && await studyMaterialDal.IsFileVisibleToTeacher(userId, urlSuffix, ct);
    }

    /// <summary>The download link for a stored file.</summary>
    /// <param name="baseUrl">The API's scheme and host, for example https://localhost:5080.</param>
    /// <param name="storedName">The stored file name.</param>
    /// <returns>baseUrl + /api/uploads/ + the name.</returns>
    public static string FileUrl(string baseUrl, string storedName) => $"{baseUrl}/api/uploads/{storedName}";

    /// <summary>A stored name is 32 hex digits (a GUID without dashes) plus a supported extension.</summary>
    private static bool IsStoredName(string name) =>
        name.Length == 36
            && Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _)
            && AllowedTypes.ContainsKey(Path.GetExtension(name));

    /// <summary>The file's first bytes must be the usual signature for its extension.</summary>
    private static bool HasExpectedSignature(string extension, ReadOnlySpan<byte> bytes) => extension.ToLowerInvariant() switch
    {
        ".pdf" => bytes.StartsWith("%PDF-"u8),
        ".png" => bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        ".jpg" or ".jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        ".docx" => bytes.StartsWith(new byte[] { 0x50, 0x4B, 0x03, 0x04 }),
        ".doc" => bytes.StartsWith(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }),
        _ => false
    };
}
