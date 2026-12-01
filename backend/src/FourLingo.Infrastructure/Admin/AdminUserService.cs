using FourLingo.Application.Admin;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Admin;

/// <summary>
/// Admin users and roles of <c>docs/API_ADMIN.md</c> §8. The role is read with a
/// correlated <c>EXISTS</c> over <c>AspNetUserRoles</c> inside the projection, so
/// the list never issues a role query per user. Roles are changed only through
/// <see cref="UserManager{TUser}"/> so Identity invariants stay intact, and the
/// last-admin check runs in the same transaction as the change (§13 п. 24).
/// </summary>
public sealed class AdminUserService(
    AppDbContext dbContext,
    UserManager<AppUser> userManager) : IAdminUserService
{
    public async Task<AdminResult<AdminUserPage>> GetUsersAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await dbContext.Users
            .AsNoTracking()
            .CountAsync(cancellationToken);

        // §1.1: a page past the last one is a valid empty page, not a 404.
        // The skip is computed as long so page = int.MaxValue cannot overflow.
        var skip = (long)(page - 1) * pageSize;
        if (skip >= totalCount)
        {
            return AdminResult<AdminUserPage>.Success(
                new AdminUserPage([], page, pageSize, totalCount));
        }

        var adminRoleId = await FindAdminRoleIdAsync(cancellationToken);

        // The SQLite provider cannot translate DateTimeOffset in ORDER BY (the
        // same limitation SrsService works around), so the ordered page is
        // selected with explicit SQL. It sorts on the stored TEXT column, which
        // is exactly what the AspNetUsers(CreatedAtUtc) index covers, and id is
        // the tie-breaker for equal timestamps (§1.1). Every write goes through
        // TimeProvider.GetUtcNow() (always UTC, offset zero), so the stored
        // offsets are uniform and the lexicographic order of the TEXT column
        // matches chronological order. julianday("CreatedAtUtc") would also work
        // if offsets ever varied, but the plain column keeps the index usable.
        var ids = await dbContext.Database
            .SqlQuery<Guid>(
                $"""
                SELECT "Id" AS "Value"
                FROM "AspNetUsers"
                ORDER BY "CreatedAtUtc" DESC, "Id" ASC
                LIMIT {pageSize} OFFSET {skip}
                """)
            .ToListAsync(cancellationToken);

        var users = await ProjectToAdminUser(
                dbContext.Users
                    .AsNoTracking()
                    .Where(user => ids.Contains(user.Id)),
                adminRoleId)
            .ToListAsync(cancellationToken);

        var usersById = users.ToDictionary(user => user.Id);
        var items = new List<AdminUser>(ids.Count);

        foreach (var id in ids)
        {
            if (usersById.TryGetValue(id, out var user))
            {
                items.Add(user);
            }
        }

        return AdminResult<AdminUserPage>.Success(
            new AdminUserPage(items, page, pageSize, totalCount));
    }

    public async Task<AdminResult<AdminUser>> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var adminRoleId = await FindAdminRoleIdAsync(cancellationToken);
        var user = await ProjectToAdminUser(
                dbContext.Users
                    .AsNoTracking()
                    .Where(item => item.Id == userId),
                adminRoleId)
            .SingleOrDefaultAsync(cancellationToken);

        return user is null
            ? AdminResult<AdminUser>.Failure(AdminErrorCodes.UserNotFound)
            : AdminResult<AdminUser>.Success(user);
    }

    public async Task<AdminResult<AdminUser>> SetRoleAsync(
        Guid userId,
        string? role,
        CancellationToken cancellationToken = default)
    {
        var targetRole = NormalizeRole(role);
        if (targetRole is null)
        {
            return AdminResult<AdminUser>.Failure(AdminErrorCodes.RoleInvalid);
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return AdminResult<AdminUser>.Failure(AdminErrorCodes.UserNotFound);
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        var otherRole = targetRole == Roles.Admin ? Roles.Student : Roles.Admin;
        var hasTarget = currentRoles.Contains(targetRole, StringComparer.Ordinal);
        var hasOther = currentRoles.Contains(otherRole, StringComparer.Ordinal);

        // §8.3: repeating the current role is idempotent and writes nothing.
        if (hasTarget && !hasOther)
        {
            return AdminResult<AdminUser>.Success(ToAdminUser(user, targetRole));
        }

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // §8.3 and §13 п. 24: the last-admin check shares the transaction with
        // the change, so two concurrent demotions cannot remove both admins.
        if (hasOther && otherRole == Roles.Admin)
        {
            var adminRoleId = await FindAdminRoleIdAsync(cancellationToken);
            var adminCount = await dbContext.UserRoles
                .CountAsync(
                    link => link.RoleId == adminRoleId,
                    cancellationToken);

            if (adminCount <= 1)
            {
                await transaction.RollbackAsync(cancellationToken);

                return AdminResult<AdminUser>.Failure(AdminErrorCodes.LastAdmin);
            }
        }

        // §8.3: add the new role first and remove the old one second, so a
        // failed write never leaves the user without a role.
        if (!hasTarget)
        {
            var added = await userManager.AddToRoleAsync(user, targetRole);
            if (!added.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);

                throw new InvalidOperationException(
                    $"Failed to add role '{targetRole}' to user {userId}: " +
                    string.Join(", ", added.Errors.Select(error => error.Code)));
            }
        }

        if (hasOther)
        {
            var removed = await userManager.RemoveFromRoleAsync(user, otherRole);
            if (!removed.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);

                throw new InvalidOperationException(
                    $"Failed to remove role '{otherRole}' from user {userId}: " +
                    string.Join(", ", removed.Errors.Select(error => error.Code)));
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return AdminResult<AdminUser>.Success(ToAdminUser(user, targetRole));
    }

    /// <summary>
    /// Projects <see cref="AppUser"/> into <see cref="AdminUser"/> with the role
    /// resolved by a correlated <c>EXISTS</c> over <c>AspNetUserRoles</c>. This
    /// keeps the role out of a second round trip: iterating
    /// <c>UserManager.GetRolesAsync</c> would issue one query per user (N+1). A
    /// user with both roles gets <c>Admin</c>, as §8.1 requires.
    /// </summary>
    private IQueryable<AdminUser> ProjectToAdminUser(
        IQueryable<AppUser> users,
        Guid adminRoleId) =>
        users.Select(user => new AdminUser(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            user.Level,
            dbContext.UserRoles.Any(link =>
                link.UserId == user.Id && link.RoleId == adminRoleId)
                ? Roles.Admin
                : Roles.Student,
            user.CreatedAtUtc,
            user.TimeZoneId));

    private async Task<Guid> FindAdminRoleIdAsync(CancellationToken cancellationToken) =>
        await dbContext.Roles
            .AsNoTracking()
            .Where(role => role.Name == Roles.Admin)
            .Select(role => role.Id)
            .SingleOrDefaultAsync(cancellationToken);

    private static string? NormalizeRole(string? role) =>
        role?.Trim() switch
        {
            Roles.Admin => Roles.Admin,
            Roles.Student => Roles.Student,
            _ => null
        };

    private static AdminUser ToAdminUser(AppUser user, string role) =>
        new(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            user.Level,
            role,
            user.CreatedAtUtc,
            user.TimeZoneId);
}
