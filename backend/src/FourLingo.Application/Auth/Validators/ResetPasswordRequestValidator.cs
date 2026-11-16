using FluentValidation;

namespace FourLingo.Application.Auth.Validators;

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Email обязателен.")
            .MaximumLength(256).WithMessage("Email не должен превышать 256 символов.")
            .EmailAddress().WithMessage("Некорректный email.");

        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Токен обязателен.");

        RuleFor(request => request.NewPassword)
            .NotEmpty().WithMessage("Пароль обязателен.");
    }
}
