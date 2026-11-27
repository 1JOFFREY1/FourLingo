using System.Diagnostics.CodeAnalysis;

namespace FourLingo.Application.Ai;

/// <summary>One scenario of the static catalogue (§6.2).</summary>
public sealed record ConversationScenario(string Code, string Title, string InitialAssistantText);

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
        new(Intro, "Знакомство", "Hi! I'm Alex. What's your name?"),
        new(Cafe, "В кафе", "Good afternoon! What can I get you?"),
        new(Airport, "В аэропорту", "Hello! May I see your passport, please?"),
        new(Interview, "Собеседование", "Good morning! Tell me a little about yourself.")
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
