namespace FourLingo.Web.Services.Personalization;

// Контракт: docs/API_PERSONALIZATION.md §4–6.

public sealed record RecommendationsResponse(
    IReadOnlyList<RecommendationItem> Items,
    string? Message);

public sealed record RecommendationItem(
    string TagCode,
    string TagName,
    int AccuracyPercent,
    int AnsweredCount,
    string Reason,
    Guid? SuggestedLessonId,
    Guid? SuggestedExerciseId);

public sealed record SrsDueResponse(
    int DueCount,
    IReadOnlyList<SrsCard> Items);

public sealed record SrsCard(
    Guid Id,
    string TagCode,
    string TagName,
    string Prompt,
    string Answer,
    double Ease,
    int IntervalDays,
    int Repetitions,
    DateTimeOffset NextReviewAtUtc,
    DateTimeOffset? LastReviewedAtUtc);

/// <summary>Оценка SM-2: again, hard, good, easy.</summary>
public sealed record SrsReviewRequest(string Grade);

// §6. ИИ-собеседник

public sealed record CreateConversationRequest(string Scenario);

public sealed record SendConversationMessageRequest(string Text);

public sealed record ConversationMessageDto(
    Guid Id,
    int Sequence,
    string Role,
    string Text,
    DateTimeOffset CreatedAtUtc);

public sealed record ConversationCreatedResponse(
    Guid Id,
    string Scenario,
    string Title,
    DateTimeOffset CreatedAtUtc,
    int MessageLimitPerDay,
    int MessagesRemainingToday,
    IReadOnlyList<ConversationMessageDto> Messages);

public sealed record ConversationHistoryResponse(
    Guid Id,
    string Scenario,
    string Title,
    DateTimeOffset CreatedAtUtc,
    int MessageLimitPerDay,
    int MessagesRemainingToday,
    IReadOnlyList<ConversationMessageDto> Messages);

public sealed record MessageExchangeResponse(
    ConversationMessageDto UserMessage,
    ConversationMessageDto AssistantMessage,
    int MessagesRemainingToday,
    bool LimitReached);

public sealed record ChatScenarioOption(
    string Code,
    string Title,
    string Subtitle);

public static class ConversationScenarios
{
    public static readonly IReadOnlyList<ChatScenarioOption> All =
    [
        new("intro", "Знакомство", "Представьтесь и расскажите о себе в непринуждённой беседе."),
        new("cafe", "В кафе", "Закажите напитки и еду, уточните детали у бариста."),
        new("airport", "В аэропорту", "Пройдите регистрацию, паспортный контроль и посадку."),
        new("interview", "Собеседование", "Ответьте на вопросы рекрутера об опыте и мотивации.")
    ];
}
