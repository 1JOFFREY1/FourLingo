namespace FourLingo.Domain.Content;

public sealed class Course
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int Level { get; set; }

    public bool IsPublished { get; set; }

    public ICollection<Module> Modules { get; set; } = new List<Module>();
}
