namespace FourLingo.Application.Admin;

/// <summary>
/// Admin users and roles of <c>docs/API_ADMIN.md</c> §8. Role changes go through
/// <c>UserManager</c> and are guarded by the <c>last_admin</c> rule.
/// </summary>
public interface IAdminUserService
{
    Task<AdminResult<AdminUserPage>> GetUsersAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AdminResult<AdminUser>> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<AdminResult<AdminUser>> SetRoleAsync(
        Guid userId,
        string? role,
        CancellationToken cancellationToken = default);
}
