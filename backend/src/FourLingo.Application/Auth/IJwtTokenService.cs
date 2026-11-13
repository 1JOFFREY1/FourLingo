using FourLingo.Application.Abstractions;

namespace FourLingo.Application.Auth;

public sealed record IssuedAccessToken(string Token, int ExpiresIn);

public interface IJwtTokenService
{
    IssuedAccessToken Create(UserSession user);
}
