namespace FourLingo.Application.Abstractions;

public interface IIdentityService
{
    Task<OperationResult> CreateUserAsync(
        string email,
        string password,
        string displayName,
        CancellationToken cancellationToken = default);

    Task<OperationResult> AddToRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default);

    Task<Guid?> FindUserIdByEmailAsync(
        string email,
        CancellationToken cancellationToken = default);

    Task<bool> IsEmailConfirmedAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<string?> GenerateEmailConfirmationTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ConfirmEmailAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken = default);

    Task<string?> GeneratePasswordResetTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ResetPasswordAsync(
        Guid userId,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<CredentialCheckResult> CheckPasswordAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);

    Task<UserSession?> GetUserSessionAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
