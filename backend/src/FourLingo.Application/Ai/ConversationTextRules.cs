namespace FourLingo.Application.Ai;

/// <summary>
/// Message text rule of <c>docs/API_PERSONALIZATION.md</c> §6.4. Kept as a pure
/// function so the controller and the application service cannot disagree on
/// trimming or on the length range.
/// </summary>
public static class ConversationTextRules
{
    public const int MaxLength = 500;

    /// <summary>
    /// Trims the text and checks the <c>1..500</c> range. A missing value is an
    /// empty string, so it is rejected with the same rule.
    /// </summary>
    public static bool TryNormalize(string? text, out string normalized)
    {
        normalized = text?.Trim() ?? string.Empty;

        return normalized.Length is >= 1 and <= MaxLength;
    }
}
