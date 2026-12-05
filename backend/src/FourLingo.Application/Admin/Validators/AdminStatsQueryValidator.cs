using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

/// <summary>
/// <c>limit</c> rule of <c>docs/API_ADMIN.md</c> §9.2, §9.3 and §12.4. The value
/// is optional; the controller applies the default of 20. Written explicitly for
/// <see cref="int"/>? so an omitted value is valid and only an out-of-range one
/// fails, matching <see cref="AdminUsersQueryValidator"/>.
/// </summary>
public sealed class AdminStatsQueryValidator : AbstractValidator<AdminStatsQuery>
{
    public AdminStatsQueryValidator()
    {
        RuleFor(query => query.Limit)
            .Must(limit => !limit.HasValue || limit.Value is >= 1 and <= 100)
            .WithMessage("limit должен быть в диапазоне 1..100.");
    }
}
