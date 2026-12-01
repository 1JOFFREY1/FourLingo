using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

public sealed class CreateModuleRequestValidator : AbstractValidator<CreateModuleRequest>
{
    public CreateModuleRequestValidator()
    {
        RuleFor(request => request.Title)
            .Must(title => !string.IsNullOrWhiteSpace(title))
            .WithMessage("Название модуля обязательно.")
            .MaximumLength(160)
            .WithMessage("Название модуля не должно превышать 160 символов.");

        RuleFor(request => request.Description)
            .MaximumLength(1000)
            .WithMessage("Описание модуля не должно превышать 1000 символов.")
            .When(request => request.Description is not null);

        RuleFor(request => request.Order)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Порядок модуля должен быть не меньше 1.");
    }
}
