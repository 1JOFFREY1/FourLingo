namespace FourLingo.Application.Auth;

public static class AuthErrorCodes
{
    public const string EmailTaken = "email_taken";

    public const string InvalidToken = "invalid_token";

    public const string ExpiredToken = "expired_token";

    public const string WeakPassword = "weak_password";

    public const string RegistrationFailed = "registration_failed";

    public const string EmailSendFailed = "email_send_failed";

    public const string InvalidCredentials = "invalid_credentials";

    public const string EmailNotConfirmed = "email_not_confirmed";

    public const string AccountLocked = "account_locked";

    public const string InvalidRefreshToken = "invalid_refresh_token";

    public const string RefreshTokenExpired = "refresh_token_expired";

    public const string RefreshTokenReused = "refresh_token_reused";
}

public sealed record RegisterResult(bool Succeeded, Guid UserId, string Email, string? ErrorCode)
{
    public static RegisterResult Success(Guid userId, string email) =>
        new(true, userId, email, null);

    public static RegisterResult Failure(string errorCode) =>
        new(false, Guid.Empty, string.Empty, errorCode);
}

public sealed record ConfirmEmailResult(bool Succeeded, string? ErrorCode)
{
    public static ConfirmEmailResult Success() => new(true, null);

    public static ConfirmEmailResult Failure(string errorCode) => new(false, errorCode);
}

public sealed record ResetPasswordResult(bool Succeeded, string? ErrorCode)
{
    public static ResetPasswordResult Success() => new(true, null);

    public static ResetPasswordResult Failure(string errorCode) => new(false, errorCode);
}

public sealed record LoginResult(
    bool Succeeded,
    string? ErrorCode,
    IssuedAccessToken? AccessToken,
    AuthUserResponse? User,
    IssuedRefreshToken? RefreshToken)
{
    public static LoginResult Success(
        IssuedAccessToken accessToken,
        AuthUserResponse user,
        IssuedRefreshToken refreshToken) =>
        new(true, null, accessToken, user, refreshToken);

    public static LoginResult Failure(string errorCode) =>
        new(false, errorCode, null, null, null);
}

public sealed record RefreshResult(
    bool Succeeded,
    string? ErrorCode,
    IssuedAccessToken? AccessToken,
    IssuedRefreshToken? RefreshToken)
{
    public static RefreshResult Success(
        IssuedAccessToken accessToken,
        IssuedRefreshToken refreshToken) =>
        new(true, null, accessToken, refreshToken);

    public static RefreshResult Failure(string errorCode) =>
        new(false, errorCode, null, null);
}
