namespace FourLingo.Domain.Content;

public sealed class ExerciseTag
{
    public Guid ExerciseId { get; set; }

    public Guid TopicTagId { get; set; }

    public Exercise Exercise { get; set; } = null!;

    public TopicTag TopicTag { get; set; } = null!;
}
