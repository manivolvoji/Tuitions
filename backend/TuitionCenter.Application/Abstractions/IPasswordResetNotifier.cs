namespace TuitionManagement.API.DAL;

public interface IPasswordResetNotifier
{
    Task SendAsync(string email, string rawToken, CancellationToken cancellationToken);
}
