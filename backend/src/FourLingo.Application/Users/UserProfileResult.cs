namespace FourLingo.Application.Users;

public static class UserProfileErrorCodes
{
    public const string NotFound = "user_not_found";

    public const string UpdateFailed = "profile_update_failed";
}

public sealed record UserProfileResult(
    bool Succeeded,
    UserProfileResponse? Profile,
    string? ErrorCode)
{
    public static UserProfileResult Success(UserProfileResponse profile) =>
        new(true, profile, null);

    public static UserProfileResult Failure(string errorCode) =>
        new(false, null, errorCode);
}
