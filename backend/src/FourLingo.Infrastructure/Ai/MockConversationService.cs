using FourLingo.Application.Ai;

namespace FourLingo.Infrastructure.Ai;

/// <summary>
/// MVP provider of <c>docs/API_PERSONALIZATION.md</c> §6.1: deterministic replies
/// by scenario, no network and no randomness. Replacing it with a real model is
/// a new <see cref="IConversationService"/> implementation and one DI line; no
/// DTO, route or storage code changes.
/// </summary>
public sealed class MockConversationService : IConversationService
{
    private const string FallbackReply = "Let's continue our conversation.";

    private static readonly IReadOnlyDictionary<string, string> FollowUps =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ConversationScenarios.Intro] = "Nice to meet you! Where are you from?",
            [ConversationScenarios.Cafe] = "Sure! Would you like milk or sugar?",
            [ConversationScenarios.Airport] = "Thank you. How long will you stay?",
            [ConversationScenarios.Interview] = "Thank you. What are your strengths?"
        };

    public Task<ConversationReply> ReplyAsync(
        ConversationRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The opening line is the same catalogue text the API documents (§6.2),
        // so a real provider only has to replace the follow-up branch.
        var text = request.History.Count == 0
            ? OpeningLine(request.Scenario)
            : FollowUps.GetValueOrDefault(request.Scenario, FallbackReply);

        return Task.FromResult(new ConversationReply(text, SuggestedReplies: null));
    }

    private static string OpeningLine(string scenario) =>
        ConversationScenarios.TryGet(scenario, out var definition)
            ? definition.InitialAssistantText
            : FallbackReply;
}
