using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Progress;

/// <summary>
/// The one SQL for "XP earned in a UTC window" (backend review C5). Progress and
/// streak both read a day's total through this helper, so they can never
/// disagree about the same local day.
/// </summary>
public static class XpDayReader
{
    /// <summary>
    /// Total XP of the user's events inside <paramref name="startUtc"/> ..
    /// <paramref name="endUtc"/> (start inclusive, end exclusive).
    /// </summary>
    public static async Task<int> ReadTotalInWindowAsync(
        AppDbContext dbContext,
        Guid userId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken = default)
    {
        // SQLite stores DateTimeOffset as text, so EF cannot translate a range
        // comparison on it. julianday() parses the stored ISO-8601 text (offset
        // included), which keeps the comparison chronological even if a value
        // was written with a non-zero offset. The (UserId, CreatedAtUtc) index
        // still narrows the user's rows; the day window is a small remainder.
        return await dbContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COALESCE(SUM("Amount"), 0) AS "Value"
                FROM "XpEvents"
                WHERE "UserId" = {0}
                  AND julianday("CreatedAtUtc") >= julianday({1})
                  AND julianday("CreatedAtUtc") < julianday({2})
                """,
                userId,
                startUtc,
                endUtc)
            .SingleAsync(cancellationToken);
    }
}
