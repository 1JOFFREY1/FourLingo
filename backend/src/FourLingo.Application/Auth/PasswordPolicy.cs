namespace FourLingo.Application.Auth;

public static class PasswordPolicy
{
    public const int MinLength = 8;

    public const int MaxLength = 128;

    public static bool IsValid(string password) =>
        password.Length is >= MinLength and <= MaxLength &&
        password.Any(char.IsLetter) &&
        password.Any(char.IsDigit);
}
