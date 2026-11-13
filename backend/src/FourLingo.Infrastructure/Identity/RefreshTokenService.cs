using System.Security.Cryptography;
using System.Text;
using FourLingo.Application.Auth;
using FourLingo.Domain.Users;

namespace FourLingo.Infrastructure.Identity;

public sealed class RefreshTokenService(
    IRefreshTokenStore store,
    JwtOptions options,
    TimeProvider timeProvider) : IRefreshTokenService
{
    public string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)))
            .ToLowerInvariant();

    public async Task<IssuedRefreshToken> IssueAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var token = CreateOpaqueToken();
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddDays(options.RefreshTokenDays);

        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = Hash(token),
            CreatedAtUtc = now,
            ExpiresAtUtc = expiresAt
        };

        await store.AddAsync(entity, cancellationToken);

        return new IssuedRefreshToken(token, expiresAt);
    }

    public Task<RefreshToken?> FindAsync(
        string token,
        CancellationToken cancellationToken = default) =>
        store.FindByHashAsync(Hash(token), cancellationToken);

    public async Task<IssuedRefreshToken> RotateAsync(
        RefreshToken current,
        CancellationToken cancellationToken = default)
    {
        var issued = await IssueAsync(current.UserId, cancellationToken);

        current.RevokedAtUtc = timeProvider.GetUtcNow();
        current.ReplacedByTokenHash = Hash(issued.Token);

        await store.SaveChangesAsync(cancellationToken);

        return issued;
    }

    public async Task RevokeAsync(
        RefreshToken token,
        CancellationToken cancellationToken = default)
    {
        if (token.RevokedAtUtc is not null)
        {
            return;
        }

        token.RevokedAtUtc = timeProvider.GetUtcNow();
        await store.SaveChangesAsync(cancellationToken);
    }

    public Task RevokeAllForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        store.RevokeAllForUserAsync(
            userId,
            timeProvider.GetUtcNow(),
            cancellationToken);

    private static string CreateOpaqueToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
}
