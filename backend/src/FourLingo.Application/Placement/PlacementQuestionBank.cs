namespace FourLingo.Application.Placement;

/// <summary>
/// Internal question record. Unlike <see cref="PlacementQuestion"/> it carries
/// <see cref="CorrectOptionId"/>; the API maps it to the public DTO and never
/// serializes this record (§3.1).
/// </summary>
public sealed record PlacementBankQuestion(
    string Id,
    int Level,
    string Prompt,
    IReadOnlyList<PlacementOption> Options,
    string CorrectOptionId);

/// <summary>
/// Static placement bank of <c>docs/API_PERSONALIZATION.md</c> §3.1: 15
/// questions, three per CEFR level. Read-only and code-only; it is never edited
/// through the database.
/// </summary>
public static class PlacementQuestionBank
{
    public const int QuestionCount = 15;

    public const int EstimatedMinutes = 7;

    public const int Levels = 5;

    public const int QuestionsPerLevel = 3;

    public static IReadOnlyList<PlacementBankQuestion> All { get; } =
    [
        new(
            "pt-a1-1",
            1,
            "Как поздороваться утром?",
            [
                new("a", "Good morning"),
                new("b", "Good night"),
                new("c", "Goodbye"),
                new("d", "Please")
            ],
            "a"),
        new(
            "pt-a1-2",
            1,
            "Выберите перевод: «Спасибо»",
            [
                new("a", "Sorry"),
                new("b", "Thank you"),
                new("c", "Hello"),
                new("d", "Yes")
            ],
            "b"),
        new(
            "pt-a1-3",
            1,
            "Какое слово означает «книга»?",
            [
                new("a", "Table"),
                new("b", "Water"),
                new("c", "Book"),
                new("d", "Door")
            ],
            "c"),
        new(
            "pt-a2-1",
            2,
            "Выберите правильную форму: She ___ to school every day.",
            [
                new("a", "go"),
                new("b", "going"),
                new("c", "gone"),
                new("d", "goes")
            ],
            "d"),
        new(
            "pt-a2-2",
            2,
            "Что означает «yesterday»?",
            [
                new("a", "вчера"),
                new("b", "сегодня"),
                new("c", "завтра"),
                new("d", "сейчас")
            ],
            "a"),
        new(
            "pt-a2-3",
            2,
            "Выберите перевод: «Я хочу чай»",
            [
                new("a", "I wants tea"),
                new("b", "I want tea"),
                new("c", "I wanting tea"),
                new("d", "I tea want")
            ],
            "b"),
        new(
            "pt-b1-1",
            3,
            "Выберите правильный вариант: If it ___ tomorrow, we will stay home.",
            [
                new("a", "will rain"),
                new("b", "rained"),
                new("c", "rains"),
                new("d", "raining")
            ],
            "c"),
        new(
            "pt-b1-2",
            3,
            "Что означает «borrow»?",
            [
                new("a", "подарить"),
                new("b", "потерять"),
                new("c", "купить"),
                new("d", "взять на время")
            ],
            "d"),
        new(
            "pt-b1-3",
            3,
            "Выберите наиболее подходящее слово: He is very ___; he always makes people laugh.",
            [
                new("a", "funny"),
                new("b", "angry"),
                new("c", "quiet"),
                new("d", "tired")
            ],
            "a"),
        new(
            "pt-b2-1",
            4,
            "Выберите правильную форму: By the time we arrived, the film ___.",
            [
                new("a", "has started"),
                new("b", "had started"),
                new("c", "started"),
                new("d", "was starting")
            ],
            "b"),
        new(
            "pt-b2-2",
            4,
            "Что означает «nevertheless»?",
            [
                new("a", "следовательно"),
                new("b", "кроме того"),
                new("c", "тем не менее"),
                new("d", "например")
            ],
            "c"),
        new(
            "pt-b2-3",
            4,
            "Выберите правильный вариант: She suggested ___ a break.",
            [
                new("a", "to take"),
                new("b", "take"),
                new("c", "took"),
                new("d", "taking")
            ],
            "d"),
        new(
            "pt-c1-1",
            5,
            "Выберите наиболее точный вариант: The proposal was met with ___ criticism.",
            [
                new("a", "widespread"),
                new("b", "wide"),
                new("c", "widely"),
                new("d", "widening")
            ],
            "a"),
        new(
            "pt-c1-2",
            5,
            "Что означает «to mitigate»?",
            [
                new("a", "усиливать"),
                new("b", "смягчать"),
                new("c", "откладывать"),
                new("d", "игнорировать")
            ],
            "b"),
        new(
            "pt-c1-3",
            5,
            "Выберите правильную форму: Had I known, I ___ differently.",
            [
                new("a", "would act"),
                new("b", "had acted"),
                new("c", "would have acted"),
                new("d", "will act")
            ],
            "c")
    ];

    private static readonly Dictionary<string, PlacementBankQuestion> ById =
        All.ToDictionary(question => question.Id, StringComparer.Ordinal);

    public static PlacementBankQuestion? Find(string? questionId) =>
        questionId is not null && ById.TryGetValue(questionId, out var question)
            ? question
            : null;

    public static bool IsKnownOption(PlacementBankQuestion question, string? optionId) =>
        optionId is not null &&
        question.Options.Any(option => string.Equals(option.Id, optionId, StringComparison.Ordinal));
}