using Microsoft.AspNetCore.Hosting;
using TuitionCenter.BAL.Interfaces;

namespace TuitionCenter.API.Infrastructure;

/// <summary>
/// Keeps uploaded files in App_Data/uploads. Storage only: which files are accepted and who may read
/// them is decided by <see cref="TuitionCenter.BAL.UploadBAL"/>.
/// </summary>
public sealed class UploadFileStore(IWebHostEnvironment environment) : IUploadStorage
{
    private string Folder => Path.Combine(environment.ContentRootPath, "App_Data", "uploads");

    /// <inheritdoc/>
    public async Task SaveAsync(string storedName, Stream content, CancellationToken ct)
    {
        Directory.CreateDirectory(Folder);
        await using var output = File.Create(Path.Combine(Folder, storedName));
        await content.CopyToAsync(output, ct);
    }

    /// <inheritdoc/>
    public string GetPath(string storedName) => Path.Combine(Folder, storedName);

    /// <inheritdoc/>
    public bool Exists(string storedName) => File.Exists(GetPath(storedName));
}
