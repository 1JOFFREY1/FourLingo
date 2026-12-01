using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

/// <summary>
/// Shared lesson rules of <c>docs/API_ADMIN.md</c> §12.1: the create and update
/// payloads are identical, so one base keeps them from drifting.
/// </summary>
public abstract class LessonRequestValidatorBase<T> : AbstractValidator<T>
    where T : class, ILessonRequest
{
    protected LessonRequestValidatorBase()
    {
        RuleFor(request => request.Title)
            .Must(title => !string.IsNullOrWhiteSpace(title))
            .WithMessage("Название урока обязательно.")
            .MaximumLength(160)
            .WithMessage("Название урока не должно превышать 160 символов.");

        RuleFor(request => request.Theory)
            .MaximumLength(10000)
            .WithMessage("Теория урока не должна превышать 10000 символов.")
            .When(request => request.Theory is not null);

        RuleFor(request => request.Order)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Порядок урока должен быть не меньше 1.");
    }
}
