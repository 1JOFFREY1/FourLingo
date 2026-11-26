namespace FourLingo.Application.Progress;

/// <summary>
/// Snapshot of a completed lesson attempt, passed to the accrual service inside
/// the completion transaction. <c>IsRepeat</c> is resolved by the content layer
/// before the completion write, so the same value is used for
/// <c>LessonAttempt.XpEarned</c> and for the XP event. A null
/// <c>TimeZoneId</c> means "use the profile value".
/// </summary>
public sealed record ProgressAccrualRequest(
    Guid UserId,
    Guid AttemptId,
    Guid LessonId,
    int ExerciseCount,
    int CorrectCount,
    int Score,
    bool Passed,
    DateTimeOffset CompletedAtUtc,
    string? TimeZoneId,
    bool IsRepeat);
