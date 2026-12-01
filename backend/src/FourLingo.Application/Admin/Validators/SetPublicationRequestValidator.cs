using FluentValidation;

namespace FourLingo.Application.Admin.Validators;

public sealed class SetPublicationRequestValidator : AbstractValidator<SetPublicationRequest>
{
    public SetPublicationRequestValidator()
    {
        RuleFor(request => request.IsPublished)
            .NotNull()
            .WithMessage("Поле isPublished обязательно.");
    }
}
