namespace FourLingo.Domain.Content;

public sealed class ExerciseAttempt
{
    public Guid Id { get; set; }

    public Guid LessonAttemptId { get; set; }

    public Guid ExerciseId { get; set; }

    // Snapshot of the exercise order at the time the lesson attempt starts.
    public int Order { get; set; }

    public string? AnswerJson { get; set; }

    public bool? IsCorrect { get; set; }

    public DateTimeOffset? AnsweredAtUtc { get; set; }

    public int XpEarned { get; set; }

    public LessonAttempt LessonAttempt { get; set; } = null!;

    public Exercise Exercise { get; set; } = null!;
}
