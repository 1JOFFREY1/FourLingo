using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

public sealed class CreateCourseRequestValidator : AbstractValidator<CreateCourseRequest>
{
    public CreateCourseRequestValidator()
    {
        RuleFor(request => request.Title)
            .Must(title => !string.IsNullOrWhiteSpace(title))
            .WithMessage("Название курса обязательно.")
            .MaximumLength(160)
            .WithMessage("Название курса не должно превышать 160 символов.");

        RuleFor(request => request.Description)
            .MaximumLength(2000)
            .WithMessage("Описание курса не должно превышать 2000 символов.")
            .When(request => request.Description is not null);

        RuleFor(request => request.Level)
            .InclusiveBetween(1, 5)
            .WithMessage("Уровень курса должен быть от 1 (A1) до 5 (C1).");
    }
}
