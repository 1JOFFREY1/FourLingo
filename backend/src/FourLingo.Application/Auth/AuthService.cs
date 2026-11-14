using FourLingo.Application.Abstractions;
using FourLingo.Domain.Users;

namespace FourLingo.Application.Auth;

public sealed class AuthService(
    IIdentityService identity,
    IEmailSender emailSender,
    IJwtTokenService jwtTokenService,
    IRefreshTokenService refreshTokenService,
    TimeProvider timeProvider) : IAuthService
{
    private static readonly TimeSpan PasswordResetTokenLifetime = TimeSpan.FromHours(1);
    public async Task<RegisterResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var displayName = request.DisplayName.Trim();

        var created = await identity.CreateUserAsync(
            email,
            request.Password,
            displayName,
            cancellationToken);

        if (!created.Succeeded)
        {
            return created.Errors.Any(error =>
                error is "DuplicateEmail" or "DuplicateUserName")
                ? RegisterResult.Failure(AuthErrorCodes.EmailTaken)
                : RegisterResult.Failure(AuthErrorCodes.RegistrationFailed);
        }

        var userId = await identity.FindUserIdByEmailAsync(email, cancellationToken);
        if (userId is null)
        {
            return RegisterResult.Failure(AuthErrorCodes.RegistrationFailed);
        }

        var roleAssigned = await identity.AddToRoleAsync(
            userId.Value,
            Roles.Student,
            cancellationToken);

        if (!roleAssigned.Succeeded)
        {
            return RegisterResult.Failure(AuthErrorCodes.RegistrationFailed);
        }

        var emailSent = await SendConfirmationAsync(
            userId.Value,
            email,
            cancellationToken);

        return emailSent
            ? RegisterResult.Success(userId.Value, email)
            : RegisterResult.Failure(AuthErrorCodes.EmailSendFailed);
    }

    public async Task<ConfirmEmailResult> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        var confirmed = await identity.ConfirmEmailAsync(
            request.UserId,
            request.Token,
            cancellationToken);

        return confirmed.Succeeded
            ? ConfirmEmailResult.Success()
            : ConfirmEmailResult.Failure(AuthErrorCodes.InvalidToken);
    }

    public async Task ResendConfirmationAsync(
        ResendConfirmationRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var userId = await identity.FindUserIdByEmailAsync(email, cancellationToken);

        if (userId is null)
        {
            return;
        }

        if (await identity.IsEmailConfirmedAsync(userId.Value, cancellationToken))
        {
            return;
        }

        await SendConfirmationAsync(userId.Value, email, cancellationToken);
    }

    public async Task ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var userId = await identity.FindUserIdByEmailAsync(email, cancellationToken);

        if (userId is null)
        {
            return;
        }

        var token = await identity.GeneratePasswordResetTokenAsync(
            userId.Value,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        var wrappedToken = PasswordResetToken.Wrap(
            token,
            timeProvider.GetUtcNow().Add(PasswordResetTokenLifetime));

        await emailSender.SendPasswordResetAsync(
            email,
            userId.Value,
            wrappedToken,
            cancellationToken);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var userId = await identity.FindUserIdByEmailAsync(email, cancellationToken);

        if (userId is null)
        {
            return ResetPasswordResult.Failure(AuthErrorCodes.InvalidToken);
        }

        if (!PasswordResetToken.TryUnwrap(
            request.Token,
            out var identityToken,
            out var expiresAt))
        {
            return ResetPasswordResult.Failure(AuthErrorCodes.InvalidToken);
        }

        if (expiresAt <= timeProvider.GetUtcNow())
        {
            return ResetPasswordResult.Failure(AuthErrorCodes.ExpiredToken);
        }

        if (!PasswordPolicy.IsValid(request.NewPassword))
        {
            return ResetPasswordResult.Failure(AuthErrorCodes.WeakPassword);
        }

        var reset = await identity.ResetPasswordAsync(
            userId.Value,
            identityToken,
            request.NewPassword,
            cancellationToken);

        if (!reset.Succeeded)
        {
            return reset.Errors.Any(error =>
                error.StartsWith("Password", StringComparison.Ordinal))
                ? ResetPasswordResult.Failure(AuthErrorCodes.WeakPassword)
                : ResetPasswordResult.Failure(AuthErrorCodes.InvalidToken);
        }

        await refreshTokenService.RevokeAllForUserAsync(
            userId.Value,
            cancellationToken);

        return ResetPasswordResult.Success();
    }

    public async Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var check = await identity.CheckPasswordAsync(
            NormalizeEmail(request.Email),
            request.Password,
            cancellationToken);

        return check.Status switch
        {
            CredentialStatus.Success => await IssueLoginAsync(
                check.User!,
                cancellationToken),
            CredentialStatus.EmailNotConfirmed =>
                LoginResult.Failure(AuthErrorCodes.EmailNotConfirmed),
            CredentialStatus.LockedOut =>
                LoginResult.Failure(AuthErrorCodes.AccountLocked),
            _ => LoginResult.Failure(AuthErrorCodes.InvalidCredentials)
        };
    }

    public async Task<RefreshResult> RefreshAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return RefreshResult.Failure(AuthErrorCodes.InvalidRefreshToken);
        }

        var stored = await refreshTokenService.FindAsync(refreshToken, cancellationToken);
        if (stored is null)
        {
            return RefreshResult.Failure(AuthErrorCodes.InvalidRefreshToken);
        }

        if (stored.RevokedAtUtc is not null)
        {
            if (stored.ReplacedByTokenHash is not null)
            {
                await refreshTokenService.RevokeAllForUserAsync(
                    stored.UserId,
                    cancellationToken);

                return RefreshResult.Failure(AuthErrorCodes.RefreshTokenReused);
            }

            return RefreshResult.Failure(AuthErrorCodes.InvalidRefreshToken);
        }

        if (stored.ExpiresAtUtc <= timeProvider.GetUtcNow())
        {
            return RefreshResult.Failure(AuthErrorCodes.RefreshTokenExpired);
        }

        var user = await identity.GetUserSessionAsync(stored.UserId, cancellationToken);
        if (user is null)
        {
            return RefreshResult.Failure(AuthErrorCodes.InvalidRefreshToken);
        }

        var accessToken = jwtTokenService.Create(user);
        var rotated = await refreshTokenService.RotateAsync(stored, cancellationToken);

        return RefreshResult.Success(accessToken, rotated);
    }

    public async Task LogoutAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var stored = await refreshTokenService.FindAsync(refreshToken, cancellationToken);
        if (stored is null)
        {
            return;
        }

        await refreshTokenService.RevokeAsync(stored, cancellationToken);
    }

    private async Task<LoginResult> IssueLoginAsync(
        UserSession user,
        CancellationToken cancellationToken)
    {
        var accessToken = jwtTokenService.Create(user);
        var refreshToken = await refreshTokenService.IssueAsync(
            user.Id,
            cancellationToken);

        var response = new AuthUserResponse(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Roles,
            user.EmailConfirmed);

        return LoginResult.Success(accessToken, response, refreshToken);
    }

    private async Task<bool> SendConfirmationAsync(
        Guid userId,
        string email,
        CancellationToken cancellationToken)
    {
        var token = await identity.GenerateEmailConfirmationTokenAsync(
            userId,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        await emailSender.SendEmailConfirmationAsync(
            email,
            userId,
            token,
            cancellationToken);

        return true;
    }

    private static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();
}
