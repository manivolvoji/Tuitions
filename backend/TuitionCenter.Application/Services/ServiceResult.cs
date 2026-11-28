namespace TuitionManagement.API.BAL;

public sealed record ServiceResult(int StatusCode, object Body);

public static class ApiReply
{
    public static ServiceResult Create(int status, string message, object? data = null, bool success = true, string[]? errors = null) =>
        new(status, new { success, message, data, errors = errors ?? Array.Empty<string>() });
}
