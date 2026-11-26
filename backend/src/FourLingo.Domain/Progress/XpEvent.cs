namespace FourLingo.Domain.Progress;

public sealed class XpEvent
{
    public const string LessonAttemptSource = "lesson_attempt";

    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>
    /// String code of the event source, not an enum: new sources must not
    /// require a schema change. In the MVP the only value is
    /// <see cref="LessonAttemptSource"/>.
    /// </summary>
    public string Source { get; set; } = LessonAttemptSource;

    public Guid SourceId { get; set; }

    public int Amount { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}
