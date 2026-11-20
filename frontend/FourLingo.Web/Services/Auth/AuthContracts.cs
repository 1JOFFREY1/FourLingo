namespace FourLingo.Web.Services.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    AuthUser User);

public sealed record AuthUser(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool EmailConfirmed);

public sealed record RefreshResponse(string AccessToken, string TokenType, int ExpiresIn);

public sealed record RegisterRequest(string Email, string Password, string DisplayName);

public sealed record RegisterResponse(Guid UserId, string Email, bool RequiresEmailConfirmation);

public sealed record ConfirmEmailRequest(Guid UserId, string Token);

public sealed record ResendConfirmationRequest(string Email);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);

public sealed record UserProfile(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    string? TimeZone,
    int DailyGoalXp,
    int Level,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt);

public sealed record UpdateProfileRequest(
    string? DisplayName,
    string? TimeZone,
    int? DailyGoalXp,
    int? Level);
