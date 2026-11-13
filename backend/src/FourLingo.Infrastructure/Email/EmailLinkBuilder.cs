using FourLingo.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace FourLingo.Infrastructure.Email;

public sealed class EmailLinkBuilder(IConfiguration configuration) : IEmailLinkBuilder
{
    public string BuildEmailConfirmationLink(Guid userId, string token) =>
        $"{BaseUrl}/confirm-email" +
        $"?userId={Uri.EscapeDataString(userId.ToString())}" +
        $"&token={Uri.EscapeDataString(token)}";

    public string BuildPasswordResetLink(string email, string token) =>
        $"{BaseUrl}/reset-password" +
        $"?email={Uri.EscapeDataString(email)}" +
        $"&token={Uri.EscapeDataString(token)}";

    private string BaseUrl
    {
        get
        {
            var baseUrl = configuration["Frontend:BaseUrl"];
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                throw new InvalidOperationException(
                    "Frontend:BaseUrl is not configured.");
            }

            return baseUrl.TrimEnd('/');
        }
    }
}
