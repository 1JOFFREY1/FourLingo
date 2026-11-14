using FluentValidation;

namespace FourLingo.Application.Users.Validators;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request)
            .Must(request =>
                request.DisplayName is not null ||
                request.TimeZone is not null ||
                request.DailyGoalXp is not null ||
                request.Level is not null)
            .WithMessage("Передайте хотя бы одно поле для обновления.")
            .OverridePropertyName("request");

        RuleFor(request => request.DisplayName)
            .MinimumLength(2).WithMessage("Имя должно содержать минимум 2 символа.")
            .MaximumLength(50).WithMessage("Имя не должно превышать 50 символов.")
            .When(request => request.DisplayName is not null);

        RuleFor(request => request.TimeZone)
            .Must(BeValidTimeZone).WithMessage("Укажите корректный часовой пояс IANA.")
            .When(request => request.TimeZone is not null);

        RuleFor(request => request.DailyGoalXp)
            .InclusiveBetween(10, 200)
            .WithMessage("Дневная цель должна быть от 10 до 200 XP.")
            .Must(goal => goal % 10 == 0)
            .WithMessage("Дневная цель должна быть кратна 10.")
            .When(request => request.DailyGoalXp is not null);

        RuleFor(request => request.Level)
            .InclusiveBetween(1, 5)
            .WithMessage("Уровень должен быть от 1 (A1) до 5 (C1).")
            .When(request => request.Level is not null);
    }

    private static bool BeValidTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _) ||
               TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out _);
    }
}
