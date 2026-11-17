namespace FourLingo.Domain.Content;

public sealed class ExerciseOption
{
    public Guid Id { get; set; }

    public Guid ExerciseId { get; set; }

    public int Order { get; set; }

    public string Text { get; set; } = string.Empty;

    // Never expose this flag in learner-facing content responses.
    public bool IsCorrect { get; set; }

    public Exercise Exercise { get; set; } = null!;
}
