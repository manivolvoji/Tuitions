namespace TuitionCenter.BAL.Common;

/// <summary>
/// What a BAL service hands back to a controller: an HTTP status code and the JSON body.
/// Controllers send it as-is (see ApiControllerBase.Respond), so every endpoint answers with
/// the same envelope: { success, message, data, errors }.
/// </summary>
public sealed record ServiceResult(int StatusCode, object Body);

/// <summary>Builds <see cref="ServiceResult"/>s in the standard envelope.</summary>
public static class ApiReply
{
    /// <summary>A success (or any status) with optional data.</summary>
    /// <param name="status">The status to set.</param>
    /// <param name="message">The message text.</param>
    /// <param name="data">The response data (optional).</param>
    /// <param name="success">Whether the call succeeded.</param>
    /// <param name="errors">Error details (optional).</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public static ServiceResult Create(int status, string message, object? data = null, bool success = true, string[]? errors = null) =>
        new(status, new { success, message, data, errors = errors ?? Array.Empty<string>() });

    /// <summary>Shorthand for a failure: <c>Fail(404, "Student not found")</c>.</summary>
    /// <param name="status">The status to set.</param>
    /// <param name="message">The message text.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public static ServiceResult Fail(int status, string message) => Create(status, message, success: false);
}
