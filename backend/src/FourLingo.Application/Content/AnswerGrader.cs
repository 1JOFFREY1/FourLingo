using System.Text.Json;
using FourLingo.Domain.Content;

#pragma warning disable CA1309 // The content contract requires invariant-culture comparison of learner text.

namespace FourLingo.Application.Content;

/// <summary>
/// Type-aware grading of a learner answer. All parsing and comparison happens
/// on the server; nothing from the answer key is ever projected to a client.
/// </summary>
public static class AnswerGrader
{
    public const int MaxTextLength = 500;

    /// <summary>
    /// Structural validation of the payload that does not depend on the
    /// exercise type and therefore runs before any database access.
    /// Returns <c>null</c> when the payload is structurally usable.
    /// </summary>
    public static string? ValidatePayload(AnswerPayload? answer)
    {
        if (answer is null)
        {
            return ContentErrorCodes.ValidationError;
        }

        var hasOption = answer.OptionId is not null;
        var hasText = !string.IsNullOrWhiteSpace(answer.Text);
        var hasPairs = answer.Pairs is { Count: > 0 };

        if (!hasOption && !hasText && !hasPairs)
        {
            return ContentErrorCodes.ValidationError;
        }

        if (hasOption && (hasText || hasPairs))
        {
            return ContentErrorCodes.InvalidAnswer;
        }

        if (hasText && hasPairs)
        {
            return ContentErrorCodes.InvalidAnswer;
        }

        if (hasOption && answer.OptionId == Guid.Empty)
        {
            return ContentErrorCodes.ValidationError;
        }

        if (answer.Text is { } text && text.Trim().Length > MaxTextLength)
        {
            return ContentErrorCodes.InvalidAnswer;
        }

        if (answer.Pairs is { } pairs &&
            pairs.Any(pair =>
                string.IsNullOrWhiteSpace(pair.Left) ||
                string.IsNullOrWhiteSpace(pair.Right)))
        {
            return ContentErrorCodes.InvalidAnswer;
        }

        return null;
    }

    /// <summary>
    /// Converts a structurally valid payload into the shape expected for the
    /// given exercise type. Returns <c>false</c> when the shape does not match
    /// the type, which is reported as <c>invalid_answer</c>.
    /// </summary>
    public static bool TryNormalize(
        AnswerPayload answer,
        ExerciseType type,
        out NormalizedAnswer normalized)
    {
        normalized = new NormalizedAnswer(null, null, []);

        switch (type)
        {
            case ExerciseType.Choice:
                if (answer.OptionId is not { } optionId || optionId == Guid.Empty)
                {
                    return false;
                }

                normalized = NormalizedAnswer.FromOption(optionId);
                return true;

            case ExerciseType.Translation:
            case ExerciseType.FillBlank:
            case ExerciseType.AudioStub:
                if (string.IsNullOrWhiteSpace(answer.Text) ||
                    answer.Text.Trim().Length > MaxTextLength)
                {
                    return false;
                }

                normalized = NormalizedAnswer.FromText(answer.Text.Trim());
                return true;

            case ExerciseType.Matching:
                if (answer.Pairs is not { Count: > 0 } pairs ||
                    pairs.Any(pair =>
                        string.IsNullOrWhiteSpace(pair.Left) ||
                        string.IsNullOrWhiteSpace(pair.Right)))
                {
                    return false;
                }

                normalized = NormalizedAnswer.FromPairs(
                    pairs
                        .Select(pair => new AnswerPair(pair.Left.Trim(), pair.Right.Trim()))
                        .ToList());
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Grades one answer against the exercise answer key.
    /// </summary>
    /// <param name="type">Exercise type.</param>
    /// <param name="answer">Normalized learner answer.</param>
    /// <param name="correctOptionIds">Identifiers of options flagged as correct.</param>
    /// <param name="answerKeyJson">Server-only answer key for non-choice types.</param>
    public static bool IsCorrect(
        ExerciseType type,
        NormalizedAnswer answer,
        IReadOnlyCollection<Guid> correctOptionIds,
        string? answerKeyJson)
    {
        switch (type)
        {
            case ExerciseType.Choice:
                return answer.OptionId is { } optionId &&
                       correctOptionIds.Contains(optionId);

            case ExerciseType.Translation:
            case ExerciseType.FillBlank:
            case ExerciseType.AudioStub:
                return answer.Text is { } text &&
                       ParseAcceptedTexts(answerKeyJson)
                           .Any(expected => TextEquals(expected, text));

            case ExerciseType.Matching:
                return answer.Pairs.Count > 0 &&
                       MatchesAllPairs(ParseMatchingPairs(answerKeyJson), answer.Pairs);

            default:
                return false;
        }
    }

    /// <summary>
    /// Reads a JSON array of accepted text answers. A bare JSON string is also
    /// accepted for tolerance against hand-authored content.
    /// </summary>
    public static IReadOnlyList<string> ParseAcceptedTexts(string? answerKeyJson)
    {
        if (string.IsNullOrWhiteSpace(answerKeyJson))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(answerKeyJson);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.String)
            {
                var single = root.GetString();
                return string.IsNullOrWhiteSpace(single) ? [] : [single];
            }

            if (root.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return root
                .EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value!)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// Reads a JSON object mapping left to right side of a matching exercise,
    /// preserving the authored order.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseMatchingPairs(string? answerKeyJson)
    {
        var pairs = new List<KeyValuePair<string, string>>();

        if (string.IsNullOrWhiteSpace(answerKeyJson))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            using var document = JsonDocument.Parse(answerKeyJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new Dictionary<string, string>();
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                var right = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString()
                    : null;

                if (!string.IsNullOrWhiteSpace(property.Name) &&
                    !string.IsNullOrWhiteSpace(right))
                {
                    pairs.Add(new KeyValuePair<string, string>(property.Name, right!));
                }
            }
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }

        return pairs.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    private static bool MatchesAllPairs(
        IReadOnlyDictionary<string, string> expected,
        IReadOnlyList<AnswerPair> submitted)
    {
        if (expected.Count == 0 || submitted.Count != expected.Count)
        {
            return false;
        }

        var matchedLefts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in submitted)
        {
            var match = expected
                .Where(item =>
                    TextEquals(item.Key, pair.Left) &&
                    TextEquals(item.Value, pair.Right))
                .Select(item => item.Key)
                .FirstOrDefault(key => !matchedLefts.Contains(key));

            if (match is null)
            {
                return false;
            }

            matchedLefts.Add(match);
        }

        return true;
    }

    private static bool TextEquals(string expected, string actual) =>
        string.Equals(
            expected.Trim(),
            actual.Trim(),
            StringComparison.InvariantCultureIgnoreCase);
}
