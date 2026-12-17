namespace TuitionCenter.BAL.Interfaces;

/// <summary>
/// Sends the password reset link. Implemented in the API project (PasswordResetNotifier), which
/// emails it through SMTP or, in Development without SMTP settings, writes it to the console log.
/// </summary>
public interface IPasswordResetNotifier
{
    /// <summary>Sends the reset link for a password reset token to the account e-mail.</summary>
    /// <param name="email">The e-mail address.</param>
    /// <param name="rawToken">The token as sent to the user.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    /// <returns>A task that completes when the work is done.</returns>
    Task SendAsync(string email, string rawToken, CancellationToken cancellationToken);
}
