using FluentValidation;

namespace FourLingo.Application.Auth.Validators;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Email обязателен.")
            .MaximumLength(256).WithMessage("Email не должен превышать 256 символов.")
            .EmailAddress().WithMessage("Некорректный email.");

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Пароль обязателен.")
            .MinimumLength(8).WithMessage("Пароль должен содержать минимум 8 символов.")
            .MaximumLength(128).WithMessage("Пароль не должен превышать 128 символов.")
            .Matches("[A-Za-z]").WithMessage("Пароль должен содержать минимум одну букву.")
            .Matches("[0-9]").WithMessage("Пароль должен содержать минимум одну цифру.");

        RuleFor(request => request.DisplayName)
            .NotEmpty().WithMessage("Имя обязательно.")
            .MinimumLength(2).WithMessage("Имя должно содержать минимум 2 символа.")
            .MaximumLength(50).WithMessage("Имя не должно превышать 50 символов.");
    }
}
