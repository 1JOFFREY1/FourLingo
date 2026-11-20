namespace FourLingo.Domain.Content;

public sealed class Exercise
{
    public Guid Id { get; set; }

    public Guid LessonId { get; set; }

    public int Order { get; set; }

    public ExerciseType Type { get; set; }

    public string Prompt { get; set; } = string.Empty;

    // Server-only expected answer data for non-choice exercise types.
    public string? AnswerKeyJson { get; set; }

    public Lesson Lesson { get; set; } = null!;

    public ICollection<ExerciseOption> Options { get; set; } = new List<ExerciseOption>();

    public ICollection<ExerciseTag> Tags { get; set; } = new List<ExerciseTag>();
}
