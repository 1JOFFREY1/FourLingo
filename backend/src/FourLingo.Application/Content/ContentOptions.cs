namespace FourLingo.Application.Content;

public sealed class ContentOptions
{
    public const string SectionName = "Content";

    /// <summary>
    /// Minimum score (in percent) required for a lesson attempt to be passed.
    /// </summary>
    public int PassingScore { get; set; } = 60;
}
