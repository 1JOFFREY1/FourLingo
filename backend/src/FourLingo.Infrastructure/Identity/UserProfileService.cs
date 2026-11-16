using FourLingo.Application.Users;
using Microsoft.AspNetCore.Identity;

namespace FourLingo.Infrastructure.Identity;

public sealed class UserProfileService(UserManager<AppUser> userManager)
    : IUserProfileService
{
    public async Task<UserProfileResult> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());

        return user is null
            ? UserProfileResult.Failure(UserProfileErrorCodes.NotFound)
            : UserProfileResult.Success(await ToResponseAsync(user));
    }

    public async Task<UserProfileResult> UpdateAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return UserProfileResult.Failure(UserProfileErrorCodes.NotFound);
        }

        if (request.DisplayName is not null)
        {
            user.DisplayName = request.DisplayName.Trim();
        }

        if (request.TimeZone is not null)
        {
            user.TimeZoneId = request.TimeZone;
        }

        if (request.DailyGoalXp is not null)
        {
            user.DailyGoalXp = request.DailyGoalXp.Value;
        }

        if (request.Level is not null)
        {
            user.Level = request.Level.Value;
        }

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return UserProfileResult.Failure(UserProfileErrorCodes.UpdateFailed);
        }

        return UserProfileResult.Success(await ToResponseAsync(user));
    }

    private async Task<UserProfileResponse> ToResponseAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);

        return new UserProfileResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName ?? string.Empty,
            roles.ToArray(),
            user.TimeZoneId,
            user.DailyGoalXp,
            user.Level,
            user.EmailConfirmed,
            user.CreatedAtUtc);
    }
}
