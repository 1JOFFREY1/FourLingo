using FourLingo.Application.Abstractions;

namespace FourLingo.IntegrationTests.Auth;

public sealed record ConfirmationEmail(string Email, Guid UserId, string Token);

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly List<ConfirmationEmail> _sent = [];

    public IReadOnlyList<ConfirmationEmail> Sent
    {
        get
        {
            lock (_sent)
            {
                return _sent.ToArray();
            }
        }
    }

    public Task SendEmailConfirmationAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        lock (_sent)
        {
            _sent.Add(new ConfirmationEmail(email, userId, token));
        }

        return Task.CompletedTask;
    }
}
