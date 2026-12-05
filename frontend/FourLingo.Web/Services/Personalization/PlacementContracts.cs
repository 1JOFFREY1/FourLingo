namespace FourLingo.Web.Services.Personalization;

// Контракт: docs/API_PERSONALIZATION.md §3.

public sealed record PlacementOptionDto(string Id, string Text);

public sealed record PlacementQuestionDto(
    string Id,
    int Level,
    string Prompt,
    IReadOnlyList<PlacementOptionDto> Options);

public sealed record PlacementQuestionsResponse(
    int QuestionCount,
    int EstimatedMinutes,
    IReadOnlyList<PlacementQuestionDto> Questions);

public sealed record PlacementAnswerDto(string QuestionId, string OptionId);

public sealed record PlacementTestRequest(IReadOnlyList<PlacementAnswerDto> Answers);

public sealed record PlacementLevelResultDto(int Level, int CorrectCount, bool Passed);

public sealed record PlacementTestResponse(
    int Level,
    string LevelCode,
    int PreviousLevel,
    bool LevelRaised,
    int CorrectCount,
    int QuestionCount,
    IReadOnlyList<PlacementLevelResultDto> PerLevel,
    Guid? StartModuleId,
    DateTimeOffset TakenAtUtc);
