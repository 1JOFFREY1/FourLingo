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

        // The SQLite provider cannot translate DateTimeOffset comparisons, so
        // the due predicate runs after the per-user read (the same limitation
        // the progress queries work around for local-day windows). A learner's
        // card set is bounded by the content they completed, and the userId
        // filter still uses the index.
        var cards = await dbContext.SrsCards
            .AsNoTracking()
            .Where(card => card.UserId == userId)
            .ToListAsync(cancellationToken);

        var due = cards
            .Where(card => card.NextReviewAtUtc <= now)
            .OrderBy(card => card.NextReviewAtUtc)
            .ThenBy(card => card.Id)
            .ToList();

        // §4.4: dueCount is independent of the requested page size.
        return new SrsDueResponse(
            due.Count,
            due.Take(limit).Select(ToDto).ToList());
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