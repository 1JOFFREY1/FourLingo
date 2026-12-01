using FluentValidation;

namespace FourLingo.Application.Placement;

/// <summary>
/// Structural validation of the result mode (§3.2). The question mode — an
/// absent body or empty object — has no <c>answers</c> and passes untouched.
/// The controller maps failures to <c>placement_answers_invalid</c> instead of
/// the generic <c>validation_error</c>.
/// </summary>
public sealed class PlacementTestRequestValidator : AbstractValidator<PlacementTestRequest>
{
    public PlacementTestRequestValidator()
    {
        When(request => request.Answers is not null, () =>
        {
            RuleFor(request => request.Answers!)
                .NotEmpty()
                .WithMessage("answers не должен быть пустым.");

            RuleFor(request => request.Answers!)
                .Must(HaveUniqueQuestionIds)
                .WithMessage("questionId не должен повторяться.");

            RuleForEach(request => request.Answers)
                .Must(answer => answer is not null &&
                                PlacementQuestionBank.Find(answer.QuestionId) is not null)
                .WithMessage("questionId отсутствует в банке вопросов.");

            RuleForEach(request => request.Answers)
                .Must(answer =>
                {
                    if (answer is null)
                    {
                        return false;
                    }

                    var question = PlacementQuestionBank.Find(answer.QuestionId);

                    return question is not null &&
                           PlacementQuestionBank.IsKnownOption(question, answer.OptionId);
                })
                .WithMessage("optionId отсутствует среди вариантов вопроса.");
        });
    }

    private static bool HaveUniqueQuestionIds(IReadOnlyList<PlacementAnswer>? answers)
    {
        if (answers is null)
        {
            return true;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var answer in answers)
        {
            if (answer is null || !ids.Add(answer.QuestionId))
            {
                return false;
            }
        }

        return true;
    }
}