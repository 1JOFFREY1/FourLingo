using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

/// <summary>
/// Pagination rules of <c>docs/API_ADMIN.md</c> §1.1 and §12.4. Both values are
/// optional; the controller applies the defaults (1 and 20). The rules are
/// written explicitly for <see cref="int"/>? so an omitted value is valid and
/// only an out-of-range one fails.
/// </summary>
public sealed class AdminUsersQueryValidator : AbstractValidator<AdminUsersQuery>
{
    public AdminUsersQueryValidator()
    {
        RuleFor(query => query.Page)
            .Must(page => !page.HasValue || page.Value >= 1)
            .WithMessage("page должен быть не меньше 1.");

        RuleFor(query => query.PageSize)
            .Must(pageSize => !pageSize.HasValue || pageSize is >= 1 and <= 100)
            .WithMessage("pageSize должен быть в диапазоне 1..100.");
    }
}
