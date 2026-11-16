using System.Globalization;

namespace FourLingo.Application.Auth;

public static class PasswordResetToken
{
    private const char Separator = '|';

    public static string Wrap(string token, DateTimeOffset expiresAt) =>
        $"{token}{Separator}" +
        expiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    public static bool TryUnwrap(
        string? wrapped,
        out string token,
        out DateTimeOffset expiresAt)
    {
        token = string.Empty;
        expiresAt = default;

        if (string.IsNullOrWhiteSpace(wrapped))
        {
            return false;
        }

        var separator = wrapped.LastIndexOf(Separator);
        if (separator <= 0 || separator == wrapped.Length - 1)
        {
            return false;
        }

        var identityToken = wrapped[..separator];
        var expiresPart = wrapped[(separator + 1)..];

        if (string.IsNullOrWhiteSpace(identityToken) ||
            !long.TryParse(
                expiresPart,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var seconds))
        {
            return false;
        }

        token = identityToken;
        expiresAt = DateTimeOffset.FromUnixTimeSeconds(seconds);

        return true;
    }
}
