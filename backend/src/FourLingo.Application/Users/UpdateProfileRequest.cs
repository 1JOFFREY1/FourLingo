namespace FourLingo.Application.Users;

public sealed record UpdateProfileRequest(
    string? DisplayName,
    string? TimeZone,
    int? DailyGoalXp,
    int? Level);
