using System.Security.Claims;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Middleware;

/// <summary>
/// After every POST, PUT, PATCH or DELETE, records who called which path and the resulting
/// status code (see <see cref="AuditLogBAL.RecordRequestAsync"/>). Uses its own DI scope so a
/// failed request's unsaved changes are never written with the audit row. Audit failures are
/// logged and never break the response.
/// </summary>
public sealed class AuditMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory, ILogger<AuditMiddleware> logger)
{
    /// <summary>Runs the rest of the pipeline, then records the request in the audit log if it was a write (POST, PUT, PATCH or DELETE).</summary>
    /// <param name="context">The current HTTP request.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);
        if (context.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE")) return;

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var auditLogs = scope.ServiceProvider.GetRequiredService<AuditLogBAL>();
            int? userId = int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
            var entityId = context.Request.RouteValues.TryGetValue("id", out var routeId) ? routeId?.ToString() : null;
            await auditLogs.RecordRequestAsync(
                userId,
                context.Request.Method,
                context.Request.Path.Value,
                entityId,
                context.Response.StatusCode,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not write the HTTP audit event");
        }
    }
}
