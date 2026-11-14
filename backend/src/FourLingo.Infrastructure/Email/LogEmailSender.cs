using FourLingo.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace FourLingo.Infrastructure.Email;

public sealed partial class LogEmailSender(
    ILogger<LogEmailSender> logger,
    IEmailLinkBuilder links) : IEmailSender
{
    public Task SendEmailConfirmationAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        var link = links.BuildEmailConfirmationLink(userId, token);

        LogConfirmationLink(logger, email, link);

        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        var link = links.BuildPasswordResetLink(email, token);

        LogPasswordResetLink(logger, email, link);

        return Task.CompletedTask;
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Ссылка подтверждения email для {Email}: {Link}")]
    private static partial void LogConfirmationLink(
        ILogger logger,
        string email,
        string link);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Information,
        Message = "Ссылка сброса пароля для {Email}: {Link}")]
    private static partial void LogPasswordResetLink(
        ILogger logger,
        string email,
        string link);
}
