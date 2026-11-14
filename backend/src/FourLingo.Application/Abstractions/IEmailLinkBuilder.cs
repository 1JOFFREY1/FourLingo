namespace FourLingo.Application.Abstractions;

public interface IEmailLinkBuilder
{
    string BuildEmailConfirmationLink(Guid userId, string token);

    string BuildPasswordResetLink(string email, string token);
}
