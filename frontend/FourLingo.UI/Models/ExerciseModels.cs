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
    public Guid Id { get; set; }
    public ExerciseType Type { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string? AudioUrl { get; set; }
    public List<ExerciseOptionDto> Options { get; set; } = new();
    public List<MatchingPair> Pairs { get; set; } = new();
    public List<string> Tags { get; set; } = new();
}

public class ExerciseOptionDto
{
    public Guid Id { get; set; }
    public string Text { get; set; } = string.Empty;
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

public class ExerciseAnswer
{
    public Guid? OptionId { get; set; }
    public string? Text { get; set; }
    public List<MatchingPair>? Pairs { get; set; }
}
