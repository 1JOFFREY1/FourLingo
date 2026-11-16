namespace FourLingo.Application.Auth;

public interface IAuthService
{
    Task<RegisterResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task<ConfirmEmailResult> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken = default);

    Task ResendConfirmationAsync(
        ResendConfirmationRequest request,
        CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default);

    Task<ResetPasswordResult> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default);

    Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    Task<RefreshResult> RefreshAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default);
}
