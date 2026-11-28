using System.Text.Json;
using FluentValidation;
using FourLingo.Application.Content;

namespace FourLingo.Application.Admin.Validators;

/// <summary>
/// Shared exercise rules of <c>docs/API_ADMIN.md</c> §12.2. The type-specific
/// part enforces the invariant "choice has options and exactly one correct;
/// other types have an answer key and no options". The answer key is parsed with
/// <see cref="AnswerGrader"/>, the same reader grading uses, so a payload that
/// passes validation is readable at answer time.
/// </summary>
public abstract class ExerciseRequestValidatorBase<T> : AbstractValidator<T>
    where T : class, IExerciseRequest
{
    private static readonly HashSet<string> KnownTypes = new(StringComparer.Ordinal)
    {
        "choice",
        "translation",
        "matching",
        "fill_blank",
        "audio_stub"
    };

    protected ExerciseRequestValidatorBase()
    {
        RuleFor(request => request.Order)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Порядок упражнения должен быть не меньше 1.");

        RuleFor(request => request.Type)
            .Must(type => type is not null && KnownTypes.Contains(type))
            .WithMessage(
                "Тип упражнения должен быть choice, translation, matching, fill_blank или audio_stub.");

        RuleFor(request => request.Prompt)
            .Must(prompt => !string.IsNullOrWhiteSpace(prompt))
            .WithMessage("Текст упражнения обязателен.")
            .MaximumLength(2000)
            .WithMessage("Текст упражнения не должен превышать 2000 символов.");

        RuleFor(request => request.TagCodes)
            .Must(BeValidTagCodes)
            .WithMessage("tagCodes: не более 10 уникальных кодов длиной 1..64 символа.")
            .When(request => request.TagCodes is not null);

        RuleFor(request => request)
            .Custom(ValidateTypeSpecificPayload);
    }

    private static bool BeValidTagCodes(IReadOnlyList<string>? codes)
    {
        if (codes is null)
        {
            return true;
        }

        if (codes.Count > 10)
        {
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var code in codes)
        {
            if (string.IsNullOrWhiteSpace(code) || code.Length > 64)
            {
                return false;
            }

            if (!seen.Add(code))
            {
                return false;
            }
        }

        return true;
    }

    private static void ValidateTypeSpecificPayload(
        T request,
        ValidationContext<T> context)
    {
        if (request.Type is null || !KnownTypes.Contains(request.Type))
        {
            // The type rule already reported the failure.
            return;
        }

        if (request.Type == "choice")
        {
            ValidateChoice(request, context);
            return;
        }

        if (string.IsNullOrWhiteSpace(request.AnswerKeyJson) ||
            !IsValidAnswerKey(request.Type, request.AnswerKeyJson))
        {
            context.AddFailure(
                "answerKeyJson",
                "answerKeyJson не соответствует формату выбранного типа упражнения.");
        }

        if (request.Options is { Count: > 0 })
        {
            context.AddFailure(
                "options",
                "Для этого типа упражнения options должен быть пустым.");
        }
    }

    private static void ValidateChoice(T request, ValidationContext<T> context)
    {
        if (!string.IsNullOrWhiteSpace(request.AnswerKeyJson))
        {
            context.AddFailure(
                "answerKeyJson",
                "Для choice answerKeyJson должен быть null.");
        }

        var options = request.Options;
        if (options is null || options.Count is < 2 or > 10)
        {
            context.AddFailure(
                "options",
                "Для choice нужно от 2 до 10 вариантов ответа.");
            return;
        }

        var orders = new HashSet<int>();
        var correctCount = 0;

        foreach (var option in options)
        {
            if (option is null)
            {
                context.AddFailure("options", "Вариант ответа обязателен.");
                continue;
            }

            if (option.Order < 1)
            {
                context.AddFailure(
                    "options",
                    "Порядок варианта должен быть не меньше 1.");
            }

            if (!orders.Add(option.Order))
            {
                context.AddFailure(
                    "options",
                    "Порядок вариантов не должен повторяться.");
            }

            if (string.IsNullOrWhiteSpace(option.Text) ||
                option.Text.Trim().Length > 500)
            {
                context.AddFailure(
                    "options",
                    "Текст варианта должен содержать 1..500 символов.");
            }

            if (option.IsCorrect)
            {
                correctCount++;
            }
        }

        if (correctCount != 1)
        {
            context.AddFailure(
                "options",
                "Ровно один вариант должен быть правильным.");
        }
    }

    private static bool IsValidAnswerKey(string type, string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (type == "matching")
            {
                return IsValidMatchingKey(root, json);
            }

            if (root.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var count = 0;
            foreach (var item in root.EnumerateArray())
            {
                count++;

                if (item.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                var value = item.GetString();
                if (string.IsNullOrWhiteSpace(value) ||
                    value.Trim().Length > AnswerGrader.MaxTextLength)
                {
                    return false;
                }
            }

            // 1..20 answers; the grader must see every element, so a silently
            // skipped non-string entry cannot pass.
            return count is >= 1 and <= 20 &&
                   AnswerGrader.ParseAcceptedTexts(json).Count == count;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsValidMatchingKey(JsonElement root, string json)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var count = 0;
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in root.EnumerateObject())
        {
            count++;

            if (string.IsNullOrWhiteSpace(property.Name) ||
                property.Name.Trim().Length > 200 ||
                !keys.Add(property.Name))
            {
                return false;
            }

            if (property.Value.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var value = property.Value.GetString();
            if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 200)
            {
                return false;
            }
        }

        return count is >= 2 and <= 20 &&
               AnswerGrader.ParseMatchingPairs(json).Count == count;
    }
}
