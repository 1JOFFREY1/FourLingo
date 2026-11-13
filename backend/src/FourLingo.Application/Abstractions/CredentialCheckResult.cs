namespace FourLingo.Application.Abstractions;

public enum CredentialStatus
{
    Success,
    InvalidCredentials,
    EmailNotConfirmed,
    LockedOut
}

public sealed record CredentialCheckResult(
    CredentialStatus Status,
    UserSession? User)
{
    public static CredentialCheckResult Success(UserSession user) =>
        new(CredentialStatus.Success, user);

    public static CredentialCheckResult InvalidCredentials() =>
        new(CredentialStatus.InvalidCredentials, null);

    public static CredentialCheckResult EmailNotConfirmed() =>
        new(CredentialStatus.EmailNotConfirmed, null);

    public static CredentialCheckResult LockedOut() =>
        new(CredentialStatus.LockedOut, null);
}
