using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Persistence;

/// <summary>
/// The one predicate for "SQLite rejected a write with a UNIQUE constraint
/// violation" (backend review C4). Every idempotency path in the project relies
/// on it: XP events, achievements, SRS cards, streak rows, conversation messages
/// and the demo seed.
/// <para>
/// The strict form is the canon: SQLite error 19 (constraint) plus either
/// <c>SQLITE_CONSTRAINT_UNIQUE</c> (2067) or the documented message text. It
/// covers primary-key collisions too, because SQLite reports those with the same
/// <c>UNIQUE constraint failed</c> text. The previous looser copy in
/// <c>StreakService</c> matched any message containing "UNIQUE"; the strict
/// predicate is a superset of that behaviour, so no caller loses coverage.
/// </para>
/// </summary>
public static class SqliteUniqueViolation
{
    public static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite &&
        sqlite.SqliteErrorCode == 19 &&
        (sqlite.SqliteExtendedErrorCode == 2067 ||
         sqlite.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));
}
