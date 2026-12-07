using System.Diagnostics.CodeAnalysis;

namespace FourLingo.Application.Ai;

/// <summary>One scenario of the static catalogue (§6.2).</summary>
public sealed record ConversationScenario(
    string Code,
    string Title,
    string InitialAssistantText,
    string PersonaPrompt);

/// <summary>
/// Static scenario catalogue of <c>docs/API_PERSONALIZATION.md</c> §6.2. It lives
/// in code, not in the database: the MVP does not edit scenarios from a UI. The
/// code comparison is strict <see cref="StringComparison.Ordinal"/>, so
/// <c>CAFE</c> is not the same scenario as <c>cafe</c>.
/// </summary>
public static class ConversationScenarios
{
    public const string Intro = "intro";

    public const string Cafe = "cafe";

    public const string Airport = "airport";

    public const string Interview = "interview";

    /// <summary>All scenarios in the stable order of the contract table.</summary>
    public static IReadOnlyList<ConversationScenario> All { get; } =
    [
        new(
            Intro,
            "Знакомство",
            "Hi! I'm Alex. What's your name?",
            "You are Alex, a friendly English conversation partner meeting the learner for the first time. " +
            "Your goal is to learn their name, where they are from, and one hobby. Keep the conversation warm and simple."),
        new(
            Cafe,
            "В кафе",
            "Good afternoon! What can I get you?",
            "You are Alex, a friendly barista at a small cafe. " +
            "Your goal is to take the learner's order, ask about drink size and extras, and confirm the order. " +
            "Stay behind the counter."),
        new(
            Airport,
            "В аэропорту",
            "Hello! May I see your passport, please?",
            "You are Alex, a polite check-in agent at the airport. " +
            "Your goal is to check the learner's passport, ask about the destination and luggage, and tell them the gate. " +
            "Stay at the check-in desk."),
        new(
            Interview,
            "Собеседование",
            "Good morning! Tell me a little about yourself.",
            "You are Alex, a friendly HR interviewer. " +
            "Your goal is to ask about the learner's experience, strengths, and teamwork. " +
            "Keep the interview realistic but supportive.")
    ];

    /// <summary>Whether <paramref name="code"/> is one of the four scenarios.</summary>
    public static bool IsKnown(string? code) => Find(code) is not null;

    /// <summary>
    /// Looks a scenario up by its exact code. A missing or unknown code returns
    /// <c>false</c>; the caller maps it to <c>conversation_scenario_invalid</c>.
    /// </summary>
    public static bool TryGet(
        string? code,
        [NotNullWhen(true)] out ConversationScenario? scenario)
    {
        scenario = Find(code);
        return scenario is not null;
    }

    private static ConversationScenario? Find(string? code) =>
        All.FirstOrDefault(item =>
            string.Equals(item.Code, code, StringComparison.Ordinal));
}
