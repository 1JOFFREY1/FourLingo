namespace FourLingo.Domain.Content;

public sealed class TopicTag
{
    public Guid Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ICollection<ExerciseTag> Exercises { get; set; } = new List<ExerciseTag>();
}
