namespace FourLingo.Application.Abstractions;

public interface IEmailSender
{
    Task SendEmailConfirmationAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default);

    Task SendPasswordResetAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default);
}
