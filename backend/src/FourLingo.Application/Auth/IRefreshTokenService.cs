using FourLingo.Domain.Users;

namespace FourLingo.Application.Auth;

public sealed record IssuedRefreshToken(string Token, DateTimeOffset ExpiresAtUtc);

public interface IRefreshTokenService
{
    string Hash(string token);

    Task<IssuedRefreshToken> IssueAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<RefreshToken?> FindAsync(
        string token,
        CancellationToken cancellationToken = default);

    Task<IssuedRefreshToken> RotateAsync(
        RefreshToken current,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        RefreshToken token,
        CancellationToken cancellationToken = default);

    Task RevokeAllForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
