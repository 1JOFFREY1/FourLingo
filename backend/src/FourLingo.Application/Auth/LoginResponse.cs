namespace FourLingo.Application.Auth;

public sealed record AuthUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool EmailConfirmed);

public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    AuthUserResponse User);

public sealed record RefreshResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn);
