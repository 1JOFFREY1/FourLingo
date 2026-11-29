using FourLingo.Application.Srs;
using FourLingo.Domain.Srs;
using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Srs;

/// <summary>
/// SRS of <c>docs/API_PERSONALIZATION.md</c> §4. Scheduling is delegated to the
/// pure <see cref="SrsCalculator"/>; this service only reads, persists and keeps
/// card creation idempotent through the unique index.
/// </summary>
public sealed class SrsService(AppDbContext dbContext, TimeProvider timeProvider)
    : ISrsService
{
    public async Task<SrsDueResponse> GetDueAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();

        // SQLite stores DateTimeOffset as text, so EF cannot translate the due
        // comparison; julianday() parses the stored ISO-8601 text (offset
        // included) and compares instants — the same technique as the progress
        // day windows. The (UserId, NextReviewAtUtc) index narrows the scan to
        // one learner and provides the order, so the queue no longer loads the
        // learner's whole card set into memory.
        var dueCount = await dbContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS "Value"
                FROM "SrsCards"
                WHERE "UserId" = {0}
                  AND julianday("NextReviewAtUtc") <= julianday({1})
                """,
                userId,
                now)
            .SingleAsync(cancellationToken);

        // §4.4: dueCount is independent of the requested page size, so it is a
        // separate COUNT rather than a LIMIT + 1 probe. The page is filtered,
        // sorted and truncated in SQL; FromSql binds every hole as a parameter.
        // Cards are always written in UTC (timeProvider.GetUtcNow()), so the
        // stored text sorts chronologically; julianday() in the predicate still
        // parses values that carry an offset.
        // The Id tie-break compares the TEXT GUID representation, not .NET Guid
        // order. §4.4 requires determinism, not a specific Guid order, so this
        // is deliberate: do not "fix" it back to a managed sort.
        var cards = await dbContext.SrsCards
            .FromSql(
                $"""
                SELECT *
                FROM "SrsCards"
                WHERE "UserId" = {userId}
                  AND julianday("NextReviewAtUtc") <= julianday({now})
                ORDER BY "NextReviewAtUtc" ASC, "Id" ASC
                LIMIT {limit}
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new SrsDueResponse(
            dueCount,
            cards.Select(ToDto).ToList());
    }

    public async Task<SrsCardDto?> ReviewAsync(
        Guid userId,
        Guid cardId,
        SrsGrade grade,
        CancellationToken cancellationToken = default)
    {
        // The owner is part of the predicate, so a foreign card is
        // indistinguishable from a missing one (§4.5).
        var card = await dbContext.SrsCards
            .SingleOrDefaultAsync(
                item => item.Id == cardId && item.UserId == userId,
                cancellationToken);

        if (card is null)
        {
            return null;
        }

        var reviewedAt = timeProvider.GetUtcNow();
        var calculation = SrsCalculator.Calculate(
            grade,
            card.Ease,
            card.IntervalDays,
            card.Repetitions);

        card.Repetitions = calculation.Repetitions;
        card.IntervalDays = calculation.IntervalDays;
        card.Ease = calculation.Ease;
        // §4.3: the next review is counted from the review moment, not from the
        // local calendar day.
        card.NextReviewAtUtc = reviewedAt.AddDays(calculation.IntervalDays);
        card.LastReviewedAtUtc = reviewedAt;

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToDto(card);
    }

    public async Task CreateForCompletedAttemptAsync(
        Guid userId,
        Guid attemptId,
        IReadOnlyList<SrsExerciseContent> answeredExercises,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken = default)
    {
        var seeds = SrsCardFactory.Create(answeredExercises, completedAt);
        if (seeds.Count == 0)
        {
            return;
        }

        var sourceExerciseIds = seeds
            .Select(seed => seed.SourceExerciseId)
            .ToList();

        var existing = await dbContext.SrsCards
            .AsNoTracking()
            .Where(card =>
                card.UserId == userId &&
                sourceExerciseIds.Contains(card.SourceExerciseId))
            .Select(card => card.SourceExerciseId)
            .ToListAsync(cancellationToken);

        var existingIds = existing.ToHashSet();
        var index = 0;

        foreach (var seed in seeds)
        {
            if (!existingIds.Add(seed.SourceExerciseId))
            {
                // §4.1: a repeated completion creates nothing and never touches
                // the existing schedule.
                continue;
            }

            var card = new SrsCard
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                SourceExerciseId = seed.SourceExerciseId,
                TagCode = seed.TagCode,
                TagName = seed.TagName,
                Prompt = seed.Prompt,
                Answer = seed.Answer,
                Ease = seed.Ease,
                IntervalDays = seed.IntervalDays,
                Repetitions = seed.Repetitions,
                NextReviewAtUtc = seed.NextReviewAtUtc,
                LastReviewedAtUtc = null,
                CreatedAtUtc = completedAt
            };

            dbContext.SrsCards.Add(card);

            // A parallel completion may insert the same exercise first; the
            // unique index decides, and this savepoint lets the loser continue
            // inside the completion transaction.
            await TrySaveIgnoringDuplicateAsync(
                card,
                $"srs-{attemptId:N}-{index}",
                cancellationToken);
            index++;
        }
    }

    private static SrsCardDto ToDto(SrsCard card) =>
        new(
            card.Id,
            card.TagCode,
            card.TagName,
            card.Prompt,
            card.Answer,
            card.Ease,
            card.IntervalDays,
            card.Repetitions,
            card.NextReviewAtUtc,
            card.LastReviewedAtUtc);

    /// <summary>
    /// Saves one card and reports <c>false</c> when the unique
    /// <c>(UserId, SourceExerciseId)</c> index rejects it. Other failures
    /// propagate, because only the documented idempotency conflict is expected.
    /// </summary>
    private async Task<bool> TrySaveIgnoringDuplicateAsync(
        SrsCard card,
        string savepointName,
        CancellationToken cancellationToken)
    {
        var transaction = dbContext.Database.CurrentTransaction;
        var savepoint = transaction is null ? null : savepointName;

        if (savepoint is not null)
        {
            await transaction!.CreateSavepointAsync(savepoint, cancellationToken);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            dbContext.Entry(card).State = EntityState.Detached;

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

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite &&
        sqlite.SqliteErrorCode == 19 &&
        (sqlite.SqliteExtendedErrorCode == 2067 ||
         sqlite.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));
}