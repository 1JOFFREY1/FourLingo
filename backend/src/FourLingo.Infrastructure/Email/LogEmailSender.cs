using FourLingo.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FourLingo.Infrastructure.Email;

public sealed partial class LogEmailSender(
    ILogger<LogEmailSender> logger,
    IConfiguration configuration) : IEmailSender
{
    public Task SendEmailConfirmationAsync(
        string email,
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = configuration["Frontend:BaseUrl"] ?? "http://localhost:5000";
        var link = $"{baseUrl.TrimEnd('/')}/confirm-email" +
                   $"?userId={userId}&token={Uri.EscapeDataString(token)}";

        LogConfirmationLink(logger, email, link);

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
}
