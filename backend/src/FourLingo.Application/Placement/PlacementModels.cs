namespace FourLingo.Application.Placement;

/// <summary>One answer option of a placement question (§3.1).</summary>
public sealed record PlacementOption(string Id, string Text);

/// <summary>
/// A placement question as the client sees it: the correct option is never
/// part of this DTO (§3.1).
/// </summary>
public sealed record PlacementQuestion(
    string Id,
    int Level,
    string Prompt,
    IReadOnlyList<PlacementOption> Options);

/// <summary>Question mode of <c>POST /api/v1/placement-test</c> (§3.2).</summary>
public sealed record PlacementQuestionsResponse(
    int QuestionCount,
    int EstimatedMinutes,
    IReadOnlyList<PlacementQuestion> Questions);

/// <summary>One submitted answer of the result mode (§3.2).</summary>
public sealed record PlacementAnswer(string QuestionId, string OptionId);

/// <summary>
/// Result-mode request. A missing or <c>null</c> <see cref="Answers"/> means
/// question mode; an empty list is rejected by the validator.
/// </summary>
public sealed record PlacementTestRequest(IReadOnlyList<PlacementAnswer>? Answers);

/// <summary>Per-level breakdown for the result screen (§3.2).</summary>
public sealed record PlacementLevelResult(int Level, int CorrectCount, bool Passed);

/// <summary>Pure outcome of <see cref="PlacementCalculator"/> before persistence.</summary>
public sealed record PlacementCalculation(
    int ComputedLevel,
    int AppliedLevel,
    bool LevelRaised,
    int CorrectCount,
    IReadOnlyList<PlacementLevelResult> PerLevel);

/// <summary>Result mode of <c>POST /api/v1/placement-test</c> (§3.2).</summary>
public sealed record PlacementTestResponse(
    int Level,
    string LevelCode,
    int PreviousLevel,
    bool LevelRaised,
    int CorrectCount,
    int QuestionCount,
    IReadOnlyList<PlacementLevelResult> PerLevel,
    Guid? StartModuleId,
    DateTimeOffset TakenAtUtc);