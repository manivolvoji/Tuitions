using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TuitionCenter.BAL.Interfaces;

namespace TuitionCenter.API.Infrastructure;

/// <summary>
/// Emails password reset links through the SMTP server in "Email:Smtp". In Development with no
/// SMTP host configured, the link is written to the console log instead.
/// </summary>
public sealed class PasswordResetNotifier(
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<PasswordResetNotifier> logger) : IPasswordResetNotifier
{
    /// <inheritdoc cref="IPasswordResetNotifier.SendAsync"/>
    /// <remarks>Uses SMTP when configured; in Development without SMTP settings the link is written to the log.</remarks>
    /// <param name="email">The e-mail address.</param>
    /// <param name="rawToken">The token as sent to the user.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public async Task SendAsync(string email, string rawToken, CancellationToken cancellationToken)
    {
        var baseUrl = configuration["Frontend:PasswordResetUrl"] ?? "http://localhost:4200/reset-password";
        var link = $"{baseUrl}?token={Uri.EscapeDataString(rawToken)}";
        var host = configuration["Email:Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            if (environment.IsDevelopment())
            {
                logger.LogInformation("Development password-reset link for {Email}: {ResetLink}", email, link);
                return;
            }
            throw new InvalidOperationException("Email:Smtp:Host must be configured to deliver password reset links.");
        }

        var from = configuration["Email:Smtp:From"] ?? throw new InvalidOperationException("Email:Smtp:From must be configured.");
        var port = int.TryParse(configuration["Email:Smtp:Port"], out var configuredPort) ? configuredPort : 587;
        using var message = new MailMessage(
            from,
            email,
            "BrightPath password reset",
            $"Use this link within 30 minutes to reset your password: {link}");
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = bool.TryParse(configuration["Email:Smtp:EnableSsl"], out var ssl) ? ssl : true,
            Credentials = new NetworkCredential(configuration["Email:Smtp:Username"], configuration["Email:Smtp:Password"])
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}
