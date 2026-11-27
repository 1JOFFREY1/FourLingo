namespace FourLingo.Domain.Srs;

/// <summary>
/// One spaced-repetition card of <c>docs/API_PERSONALIZATION.md</c> §4.2. Cards
/// are created by the server from a completed lesson attempt; there is no manual
/// CRUD. Only primitives are stored so the domain stays free of content and
/// identity types.
/// </summary>
public sealed class SrsCard
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Exercise the card was created from; deduplication key (§4.1).</summary>
    public Guid SourceExerciseId { get; set; }

    public string TagCode { get; set; } = string.Empty;

    /// <summary>
    /// Topic name copied at creation time, so the queue does not join the tag
    /// table on every read.
    /// </summary>
    public string TagName { get; set; } = string.Empty;

    public string Prompt { get; set; } = string.Empty;

    public string Answer { get; set; } = string.Empty;

    /// <summary>Interval multiplier, bounded to <c>1.3..2.8</c> (§4.2).</summary>
    public decimal Ease { get; set; }

    /// <summary>Current interval in days, always at least 1.</summary>
    public int IntervalDays { get; set; }

    /// <summary>Number of successful repetitions in a row.</summary>
    public int Repetitions { get; set; }

    public DateTimeOffset NextReviewAtUtc { get; set; }

    public DateTimeOffset? LastReviewedAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}