using Microsoft.Extensions.Hosting;

namespace FourLingo.Api.Auth;

public static class AuthCookieOptions
{
    public static CookieOptions Create(
        IHostEnvironment environment,
        DateTimeOffset? expiresAt) => new()
        {
            HttpOnly = true,
            Secure = !environment.IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Path = AuthCookies.Path,
            Expires = expiresAt,
            IsEssential = true
        };
}
