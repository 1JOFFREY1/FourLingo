using FluentValidation;

namespace FourLingo.Application.Auth.Validators;

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(request => request.UserId)
            .NotEmpty().WithMessage("Идентификатор пользователя обязателен.");

        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Токен подтверждения обязателен.");
    }
}
