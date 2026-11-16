using FourLingo.Application.Abstractions;
using FourLingo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace FourLingo.Infrastructure.Identity;

public sealed class IdentityService(UserManager<AppUser> userManager) : IIdentityService
{
    public async Task<OperationResult> CreateUserAsync(
        string email,
        string password,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName,
            LockoutEnabled = true
        };

        var result = await userManager.CreateAsync(user, password);
        return ToOperationResult(result);
    }

    public async Task<OperationResult> AddToRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return OperationResult.Failure("UserNotFound");
        }

        var result = await userManager.AddToRoleAsync(user, role);
        return ToOperationResult(result);
    }

    public async Task<Guid?> FindUserIdByEmailAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        return user?.Id;
    }

    public async Task<bool> IsEmailConfirmedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user?.EmailConfirmed ?? false;
    }

    public async Task<string?> GenerateEmailConfirmationTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null
            ? null
            : await userManager.GenerateEmailConfirmationTokenAsync(user);
    }

    public async Task<OperationResult> ConfirmEmailAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return OperationResult.Failure("InvalidToken");
        }

        var result = await userManager.ConfirmEmailAsync(user, token);
        return ToOperationResult(result);
    }

    public async Task<string?> GeneratePasswordResetTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null
            ? null
            : await userManager.GeneratePasswordResetTokenAsync(user);
    }

    public async Task<OperationResult> ResetPasswordAsync(
        Guid userId,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return OperationResult.Failure("InvalidToken");
        }

        var result = await userManager.ResetPasswordAsync(user, token, newPassword);
        return ToOperationResult(result);
    }

    public async Task<CredentialCheckResult> CheckPasswordAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return CredentialCheckResult.InvalidCredentials();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return CredentialCheckResult.LockedOut();
        }

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user);

            return await userManager.IsLockedOutAsync(user)
                ? CredentialCheckResult.LockedOut()
                : CredentialCheckResult.InvalidCredentials();
        }

        if (!user.EmailConfirmed)
        {
            return CredentialCheckResult.EmailNotConfirmed();
        }

        await userManager.ResetAccessFailedCountAsync(user);

        return CredentialCheckResult.Success(await ToUserSessionAsync(user));
    }

    public async Task<UserSession?> GetUserSessionAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null ? null : await ToUserSessionAsync(user);
    }

    private async Task<UserSession> ToUserSessionAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);

        return new UserSession(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName ?? string.Empty,
            roles.ToArray(),
            user.EmailConfirmed);
    }

    private static OperationResult ToOperationResult(IdentityResult result) =>
        result.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(result.Errors.Select(error => error.Code).ToArray());
}
