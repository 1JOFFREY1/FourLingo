namespace FourLingo.Application.Users;

public interface IUserProfileService
{
    Task<UserProfileResult> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserProfileResult> UpdateAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default);
}
