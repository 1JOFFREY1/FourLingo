using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

/// <summary>
/// Shared tag rules of <c>docs/API_ADMIN.md</c> §12.3. The code pattern is
/// checked character by character instead of with a regex so the validation
/// stays allocation-free and analyzer-clean.
/// </summary>
public abstract class TagRequestValidatorBase<T> : AbstractValidator<T>
    where T : class, ITagRequest
{
    protected TagRequestValidatorBase()
    {
        RuleFor(request => request.Code)
            .Must(IsValidCode)
            .WithMessage(
                "Код тега должен соответствовать ^[a-z][a-z0-9_]*$ и содержать 1..64 символа.");

        RuleFor(request => request.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Название тега обязательно.")
            .MaximumLength(120)
            .WithMessage("Название тега не должно превышать 120 символов.");
    }

    private static bool IsValidCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64)
        {
            return false;
        }

        if (code[0] is < 'a' or > 'z')
        {
            return false;
        }

        foreach (var character in code)
        {
            if (character is >= 'a' and <= 'z' or
                >= '0' and <= '9' or
                '_')
            {
                continue;
            }

            return false;
        }

        return true;
    }
}
