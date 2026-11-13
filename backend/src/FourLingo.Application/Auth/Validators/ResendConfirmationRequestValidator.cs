using FluentValidation;

namespace FourLingo.Application.Auth.Validators;

public sealed class ResendConfirmationRequestValidator : AbstractValidator<ResendConfirmationRequest>
{
    public ResendConfirmationRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Email обязателен.")
            .MaximumLength(256).WithMessage("Email не должен превышать 256 символов.")
            .EmailAddress().WithMessage("Некорректный email.");
    }
}
