namespace FourLingo.Application.Users;

public sealed record UserProfileResponse(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    string? TimeZone,
    int DailyGoalXp,
    int Level,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt);
