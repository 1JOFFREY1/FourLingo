using System.ComponentModel.DataAnnotations;

namespace FourLingo.Web.Services.Auth;

/// <summary>Клиентская проверка по правилам docs/API_AUTH.md. Сервер остаётся источником истины.</summary>
public static class AuthValidation
{
    public static string? ValidateEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "Email обязателен.";
        }

        var trimmed = email.Trim();
        if (trimmed.Length > 256)
        {
            return "Email не должен превышать 256 символов.";
        }

        return new EmailAddressAttribute().IsValid(trimmed) ? null : "Некорректный email.";
    }

    public static string? ValidateRequiredPassword(string? password)
        => string.IsNullOrEmpty(password) ? "Пароль обязателен." : null;

    public static string? ValidateNewPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return "Пароль обязателен.";
        }

        if (password.Length < 8)
        {
            return "Пароль должен содержать минимум 8 символов.";
        }

        if (password.Length > 128)
        {
            return "Пароль не должен превышать 128 символов.";
        }

        if (!password.Any(char.IsAsciiLetter))
        {
            return "Пароль должен содержать минимум одну букву.";
        }

        return password.Any(char.IsAsciiDigit) ? null : "Пароль должен содержать минимум одну цифру.";
    }

    public static string? ValidateDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return "Имя обязательно.";
        }

        var trimmed = displayName.Trim();
        if (trimmed.Length < 2)
        {
            return "Имя должно содержать минимум 2 символа.";
        }

        return trimmed.Length > 50 ? "Имя не должно превышать 50 символов." : null;
    }
}
