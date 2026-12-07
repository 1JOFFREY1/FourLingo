using FourLingo.Application.Ai;
using FourLingo.Domain.Conversations;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace FourLingo.Infrastructure.Ai;

/// <summary>
/// Real provider of <c>docs/API_PERSONALIZATION.md</c> §6.1 backed by an
/// OpenAI-compatible endpoint. OpenRouter is the default free option; the same
/// class also works with Gemini or a local Ollama server by changing BaseUrl,
/// Model and the key. Persistence, ownership and quota stay in
/// <see cref="Conversations.ConversationSessionService"/>.
/// </summary>
public sealed partial class OpenAiCompatibleConversationService(
    IChatClient chatClient,
    OpenAiCompatibleOptions options,
    OpenAiRequestBudget budget,
    ILogger<OpenAiCompatibleConversationService> logger) : IConversationService
{
    private const string FallbackReply = "Let's continue our conversation.";

    public async Task<ConversationReply> ReplyAsync(
        ConversationRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The opening line is the documented catalogue text, so the UI and the
        // E2E scenarios stay stable and creating a session spends no tokens.
        if (request.History.Count == 0 && string.IsNullOrWhiteSpace(request.UserText))
        {
            return new ConversationReply(OpeningLine(request.Scenario), SuggestedReplies: null);
        }

        if (!budget.TryAcquire())
        {
            LogBudgetExceeded(logger, request.Scenario, options.DailyRequestLimit);
            throw new InvalidOperationException(
                "The shared AI demo request budget is exhausted for today.");
        }

        var messages = BuildMessages(request);
        var timeoutSeconds = Math.Max(1, options.TimeoutSeconds);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        ChatResponse response;
        try
        {
            response = await chatClient.GetResponseAsync(
                messages,
                new ChatOptions
                {
                    MaxOutputTokens = options.MaxOutputTokens,
                    Temperature = 0.35f,
                    // Free OpenRouter reasoning models otherwise spend the
                    // whole completion budget on hidden reasoning and return
                    // an empty visible answer. OpenRouter maps this to
                    // "reasoning_effort": "none".
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None }
                },
                timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            LogTimeout(logger, timeoutSeconds, request.Scenario);
            throw new TimeoutException(
                $"The AI provider did not answer within {timeoutSeconds} seconds.");
        }
        catch (Exception exception)
        {
            LogProviderFailure(logger, request.Scenario, exception);
            throw;
        }

        var text = response.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            LogEmptyReply(logger, request.Scenario);
            throw new InvalidOperationException("The AI provider returned an empty reply.");
        }

        return new ConversationReply(text, SuggestedReplies: null);
    }

    private static List<ChatMessage> BuildMessages(ConversationRequest request)
    {
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, BuildSystemPrompt(request.Scenario))
        };

        foreach (var message in request.History)
        {
            messages.Add(new ChatMessage(
                message.Role == ConversationRole.User ? ChatRole.User : ChatRole.Assistant,
                message.Text));
        }

        if (!string.IsNullOrWhiteSpace(request.UserText))
        {
            messages.Add(new ChatMessage(ChatRole.User, request.UserText));
        }

        return messages;
    }

    private static string BuildSystemPrompt(string scenarioCode)
    {
        var scenario = ConversationScenarios.TryGet(scenarioCode, out var found)
            ? found
            : null;
        var title = scenario?.Title ?? scenarioCode;
        var persona = scenario?.PersonaPrompt
            ?? "You are Alex, a friendly English conversation partner for a Russian-speaking learner at CEFR A1-A2.";

        return $"""
            {persona}

            Scenario: {title} ({scenarioCode}). The learner is Russian-speaking and at CEFR A1-A2.

            Rules:
            - You are always the assistant, Alex. Never write the learner's lines or answer your own question.
            - Reply in simple English only, one or two short sentences, at most 40 words.
            - React to the learner's last message and stay inside the scenario.
            - If the learner's message is unclear, off-topic, or nonsense, ask one short clarifying question and return to the scenario.
            - End with exactly one simple question.
            - Do not repeat a question that was already answered.
            - Do not mention that you are an AI or that this is a lesson.
            - If the learner makes a serious mistake, model the correct phrase naturally instead of giving a long explanation.
            """;
    }

    private static string OpeningLine(string scenarioCode) =>
        ConversationScenarios.TryGet(scenarioCode, out var scenario)
            ? scenario.InitialAssistantText
            : FallbackReply;

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Провайдер не ответил за {TimeoutSeconds} с (сценарий {Scenario}).")]
    private static partial void LogTimeout(
        ILogger logger,
        int timeoutSeconds,
        string scenario);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Провайдер вернул пустой ответ (сценарий {Scenario}).")]
    private static partial void LogEmptyReply(ILogger logger, string scenario);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Error,
        Message = "Ошибка AI-провайдера (сценарий {Scenario}).")]
    private static partial void LogProviderFailure(
        ILogger logger,
        string scenario,
        Exception exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "Дневной лимит запросов к AI исчерпан: {Limit} (сценарий {Scenario}).")]
    private static partial void LogBudgetExceeded(
        ILogger logger,
        string scenario,
        int limit);
}
