namespace FourLingo.Domain.Content;

public sealed class Lesson
{
    public Guid Id { get; set; }

    public Guid ModuleId { get; set; }

    public string Title { get; set; } = string.Empty;

    public int Order { get; set; }

    public string Theory { get; set; } = string.Empty;

    public Module Module { get; set; } = null!;

    public ICollection<Exercise> Exercises { get; set; } = new List<Exercise>();

    public ICollection<LessonAttempt> Attempts { get; set; } = new List<LessonAttempt>();
}
