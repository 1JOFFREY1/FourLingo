namespace FourLingo.Domain.Content;

#pragma warning disable CA1716 // The domain entity intentionally uses the established content term.
public sealed class Module
{
    public Guid Id { get; set; }

    public Guid CourseId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int Order { get; set; }

    public Course Course { get; set; } = null!;

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
#pragma warning restore CA1716
