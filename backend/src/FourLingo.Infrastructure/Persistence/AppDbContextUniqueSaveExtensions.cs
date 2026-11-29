using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Persistence;

/// <summary>
/// The shared savepoint dance for writes that are allowed to lose a unique-index
/// race (backend review C4). The failed insert is isolated in a savepoint, so the
/// surrounding transaction stays usable, and the losing entry is detached so the
/// caller can continue or retry.
/// </summary>
public static class AppDbContextUniqueSaveExtensions
{
    /// <summary>
    /// Saves the tracked entry and returns <c>false</c> when the database rejects
    /// it with a UNIQUE constraint violation. Other update failures propagate:
    /// only the documented idempotency conflict is swallowed.
    /// </summary>
    public static async Task<bool> TrySaveIgnoringDuplicateAsync(
        this AppDbContext dbContext,
        object entry,
        CancellationToken cancellationToken = default)
    {
        var transaction = dbContext.Database.CurrentTransaction;
        var savepoint = transaction is null ? null : $"unique-{Guid.NewGuid():N}";

        if (savepoint is not null)
        {
            await transaction!.CreateSavepointAsync(savepoint, cancellationToken);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqliteUniqueViolation.IsUniqueViolation(exception))
        {
            dbContext.Entry(entry).State = EntityState.Detached;

            if (savepoint is not null)
            {
                await transaction!.RollbackToSavepointAsync(savepoint, cancellationToken);
            }

            return false;
        }

        if (savepoint is not null)
        {
            await transaction!.ReleaseSavepointAsync(savepoint, cancellationToken);
        }

        return true;
    }
}
