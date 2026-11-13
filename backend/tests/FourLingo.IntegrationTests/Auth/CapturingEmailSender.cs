using FourLingo.Application.Abstractions;

namespace FourLingo.IntegrationTests.Auth;

public sealed record ConfirmationEmail(
    string Email,
    Guid UserId,
    string Token,
    string Link);

public sealed record PasswordResetEmail(
    string Email,
    Guid UserId,
    string Token,
    string Link);

public sealed class CapturingEmailSender(IEmailLinkBuilder links) : IEmailSender
{
    private readonly List<ConfirmationEmail> _sent = [];
    private readonly List<PasswordResetEmail> _resetSent = [];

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

    public IReadOnlyList<PasswordResetEmail> ResetSent
    {
        get
        {
            lock (_resetSent)
            {
                return _resetSent.ToArray();
            }
        }
    }

    public Task SendEmailConfirmationAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        var message = new ConfirmationEmail(
            email,
            userId,
            token,
            links.BuildEmailConfirmationLink(userId, token));

        lock (_sent)
        {
            _sent.Add(message);
        }

        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        var message = new PasswordResetEmail(
            email,
            userId,
            token,
            links.BuildPasswordResetLink(email, token));

        lock (_resetSent)
        {
            _resetSent.Add(message);
        }

        return Task.CompletedTask;
    }
}
