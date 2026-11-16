namespace FourLingo.Domain.Content;

public sealed class LessonAttempt
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid LessonId { get; set; }

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset? CompletedAtUtc { get; set; }

    public int? CorrectCount { get; set; }

    public int? Score { get; set; }

    public bool? Passed { get; set; }

    public int XpEarned { get; set; }

    public Lesson Lesson { get; set; } = null!;

    public ICollection<ExerciseAttempt> ExerciseAttempts { get; set; } = new List<ExerciseAttempt>();
}
