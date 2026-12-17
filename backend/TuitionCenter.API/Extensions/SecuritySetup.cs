using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace TuitionCenter.API.Extensions;

/// <summary>JWT sign-in, role policies, rate limits and CORS.</summary>
public static class SecuritySetup
{
    /// <summary>
    /// Validates the JWT issued by AuthService (signed with Jwt:Key) and adds one policy per
    /// role plus "AdminOrTeacher". Use them as [Authorize(Policy = "Admin")].
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="jwtKey">The signing key for access tokens (setting "Jwt:Key").</param>
    /// <returns>The IServiceCollection.</returns>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, string jwtKey)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                ValidateIssuer = false,
                ValidateAudience = false,
                ClockSkew = TimeSpan.FromSeconds(30),
                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.NameIdentifier
            };
        });

        services.AddAuthorization(options =>
        {
            foreach (var role in new[] { "Admin", "Teacher", "Student" }) options.AddPolicy(role, p => p.RequireRole(role));
            options.AddPolicy("AdminOrTeacher", p => p.RequireRole("Admin", "Teacher"));
        });
        return services;
    }

    /// <summary>
    /// Per-IP limits, applied with [EnableRateLimiting("...")]:
    ///  - "login": 8 attempts a minute (login and token refresh).
    ///  - "password-recovery": 5 an hour (forgot and reset password).
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The IServiceCollection.</returns>
    public static IServiceCollection AddApiRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy("login", context => PerIp(context, permits: 8, TimeSpan.FromMinutes(1)));
            options.AddPolicy("password-recovery", context => PerIp(context, permits: 5, TimeSpan.FromHours(1)));
        });
        return services;
    }

    private static RateLimitPartition<string> PerIp(HttpContext context, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true,
            });

    /// <summary>Lets the Angular app call the API. Origins come from "AllowedOrigins" in appsettings.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The app configuration (reads the allowed frontend origins).</param>
    /// <returns>The IServiceCollection.</returns>
    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"];
        services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
        return services;
    }
}
