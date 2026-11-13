namespace FourLingo.Application.Abstractions;

public sealed record UserSession(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool EmailConfirmed);
