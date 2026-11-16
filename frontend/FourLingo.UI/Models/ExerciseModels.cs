namespace FourLingo.UI.Models;

public enum ExerciseType
{
    Choice,
    Translation,
    Matching,
    FillBlank,
    AudioStub
}

public class ExerciseDto
{
    public string Id { get; set; } = string.Empty;
    public ExerciseType Type { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string? AudioUrl { get; set; }
    public List<string> Options { get; set; } = new();
    public List<MatchingPair> MatchingPairs { get; set; } = new();
}

public class MatchingPair
{
    public string Left { get; set; } = string.Empty;
    public string Right { get; set; } = string.Empty;
}

public enum ExerciseStatus
{
    Idle,
    Submitting,
    Checked
}
