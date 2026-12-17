namespace TuitionCenter.API.Middleware;

/// <summary>
/// Last line of defence: any unhandled exception is logged and answered with a 500 in the
/// standard envelope, so the client never sees a stack trace.
/// </summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    /// <summary>Runs the rest of the pipeline; if it throws, logs the exception and answers 500 with the standard envelope and no exception details.</summary>
    /// <param name="context">The current HTTP request.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled request failure");
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "An unexpected error occurred",
                data = (object?)null,
                errors = Array.Empty<string>(),
            });
        }
    }
}
