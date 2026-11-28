using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace TuitionManagement.API.Infrastructure;

public sealed record StoredUpload(string Name, string OriginalName, long Size);

public sealed class SafeUploadStore(IWebHostEnvironment environment)
{
    public const long MaxFileSize = 10 * 1024 * 1024;
    private static readonly IReadOnlyDictionary<string, string[]> AllowedTypes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ["application/pdf"], [".png"] = ["image/png"], [".jpg"] = ["image/jpeg"], [".jpeg"] = ["image/jpeg"],
        [".doc"] = ["application/msword", "application/octet-stream"],
        [".docx"] = ["application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/octet-stream"]
    };

    public async Task<(StoredUpload? Upload, string? Error)> SaveAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > MaxFileSize) return (null, "Choose a file smaller than 10 MB.");
        var extension = Path.GetExtension(Path.GetFileName(file.FileName));
        if (!AllowedTypes.TryGetValue(extension, out var types) || !types.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            return (null, "Supported files are PDF, DOC, DOCX, PNG and JPG.");
        var header = new byte[8];
        await using (var input = file.OpenReadStream())
        {
            var read = await input.ReadAsync(header, ct);
            if (!HasExpectedSignature(extension, header.AsSpan(0, read))) return (null, "The file content does not match its extension.");
        }
        var name = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var storage = Path.Combine(environment.ContentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(storage);
        await using var output = System.IO.File.Create(Path.Combine(storage, name));
        await file.CopyToAsync(output, ct);
        return (new StoredUpload(name, Path.GetFileName(file.FileName), file.Length), null);
    }

    public static bool IsSupportedName(string name) => name.Length == 36 && Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _) && AllowedTypes.ContainsKey(Path.GetExtension(name));
    public string GetPath(string name) => Path.Combine(environment.ContentRootPath, "App_Data", "uploads", name);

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
