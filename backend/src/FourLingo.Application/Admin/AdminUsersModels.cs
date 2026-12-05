namespace FourLingo.Application.Admin;

/// <summary>
/// Admin user of <c>docs/API_ADMIN.md</c> §8.1. Deliberately separate from the
/// learner <see cref="Users.UserProfileResponse"/>: it exposes exactly the
/// contract fields and never Identity internals such as password hashes,
/// security stamps, concurrency stamps or refresh tokens.
/// </summary>
public sealed record AdminUser(
    Guid Id,
    string Email,
    string? DisplayName,
    int Level,
    string Role,
    DateTimeOffset CreatedAtUtc,
    string? TimeZoneId);

/// <summary>Page of users of <c>docs/API_ADMIN.md</c> §8.1.</summary>
public sealed record AdminUserPage(
    IReadOnlyList<AdminUser> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>Body of <c>PATCH /admin/users/{id}/role</c> (§8.3).</summary>
public sealed record SetUserRoleRequest(string? Role);

/// <summary>
/// Query string of <c>GET /admin/users</c> (§1.1). It is a separate type so the
/// shared <c>ValidationFilter</c> can turn out-of-range values into the
/// contract's <c>400 validation_error</c> before the service runs.
/// </summary>
public sealed class AdminUsersQuery
{
    public int? Page { get; set; }

    public int? PageSize { get; set; }
}
