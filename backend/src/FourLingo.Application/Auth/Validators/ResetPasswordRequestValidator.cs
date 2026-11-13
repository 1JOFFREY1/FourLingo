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
            .NotEmpty().WithMessage("Пароль обязателен.")
            .MinimumLength(8).WithMessage("Пароль должен содержать минимум 8 символов.")
            .MaximumLength(128).WithMessage("Пароль не должен превышать 128 символов.")
            .Matches("[A-Za-z]").WithMessage("Пароль должен содержать минимум одну букву.")
            .Matches("[0-9]").WithMessage("Пароль должен содержать минимум одну цифру.");
    }
}
