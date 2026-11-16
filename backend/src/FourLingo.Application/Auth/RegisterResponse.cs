namespace FourLingo.Application.Auth;

public sealed record RegisterResponse(Guid UserId, string Email, bool RequiresEmailConfirmation);
