namespace FourLingo.Application.Progress;

/// <summary>
/// Snapshot of a completed lesson attempt, passed to the accrual service inside
/// the completion transaction. <c>IsRepeat</c> is resolved by the content layer
/// before the completion write, so the same value is used for
/// <c>LessonAttempt.XpEarned</c> and for the XP event. <c>XpAmount</c> is
/// computed once by the content layer before the completion write and is the
/// single source for both <c>XpEarned</c> and the XP event; the accrual service
/// never recomputes it. A null <c>TimeZoneId</c> means "use the profile value".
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
    bool IsRepeat,
    int XpAmount);
