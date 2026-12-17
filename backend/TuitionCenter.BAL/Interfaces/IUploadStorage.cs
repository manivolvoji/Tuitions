namespace TuitionCenter.BAL.Interfaces;

/// <summary>
/// Where uploaded files are kept. Implemented in the API project (UploadFileStore, a folder on disk).
/// It only stores and finds files: every rule about which files are accepted, and who may read them,
/// is in <see cref="UploadBAL"/>.
/// </summary>
public interface IUploadStorage
{
    /// <summary>Writes a file under the given stored name, replacing nothing (names are new GUIDs).</summary>
    /// <param name="storedName">The name to store the file under, from <see cref="UploadBAL"/>.</param>
    /// <param name="content">The file content, read to the end.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the work is done.</returns>
    Task SaveAsync(string storedName, Stream content, CancellationToken ct);

    /// <summary>The full path of a stored file.</summary>
    /// <param name="storedName">The stored file name.</param>
    /// <returns>The path on disk; the file may not exist.</returns>
    string GetPath(string storedName);

    /// <summary>True when a stored file exists.</summary>
    /// <param name="storedName">The stored file name.</param>
    /// <returns>True if the file is on disk.</returns>
    bool Exists(string storedName);
}
