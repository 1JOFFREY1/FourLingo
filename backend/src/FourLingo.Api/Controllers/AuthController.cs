using FourLingo.Api.Auth;
using FourLingo.Api.Filters;
using FourLingo.Api.RateLimiting;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;

namespace FourLingo.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController(
    IAuthService authService,
    IHostEnvironment environment) : ApiControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicies.Register)]
    [ServiceFilter(typeof(ValidationFilter<RegisterRequest>))]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return result.ErrorCode == AuthErrorCodes.EmailTaken
                ? ApiProblem(
                    StatusCodes.Status409Conflict,
                    AuthErrorCodes.EmailTaken,
                    "Пользователь с таким email уже существует.")
                : ApiProblem(
                    result.ErrorCode == AuthErrorCodes.EmailSendFailed
                        ? StatusCodes.Status502BadGateway
                        : StatusCodes.Status400BadRequest,
                    result.ErrorCode ?? AuthErrorCodes.RegistrationFailed,
                    "Не удалось зарегистрировать пользователя.");
        }

        return StatusCode(
            StatusCodes.Status201Created,
            new RegisterResponse(result.UserId, result.Email, true));
    }

    [HttpPost("confirm-email")]
    [ServiceFilter(typeof(ValidationFilter<ConfirmEmailRequest>))]
    public async Task<IActionResult> ConfirmEmail(
        [FromBody] ConfirmEmailRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ConfirmEmailAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                result.ErrorCode ?? AuthErrorCodes.InvalidToken,
                "Ссылка подтверждения недействительна или истекла.");
        }

        return NoContent();
    }

    [HttpPost("resend-confirmation")]
    [EnableRateLimiting(RateLimitPolicies.ResendConfirmation)]
    [ServiceFilter(typeof(ValidationFilter<ResendConfirmationRequest>))]
    public async Task<IActionResult> ResendConfirmation(
        [FromBody] ResendConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        await authService.ResendConfirmationAsync(request, cancellationToken);

        return Accepted();
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimitPolicies.ForgotPassword)]
    [ServiceFilter(typeof(ValidationFilter<ForgotPasswordRequest>))]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await authService.ForgotPasswordAsync(request, cancellationToken);

        return Accepted();
    }

    [HttpPost("reset-password")]
    [ServiceFilter(typeof(ValidationFilter<ResetPasswordRequest>))]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ResetPasswordAsync(
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return result.ErrorCode switch
            {
                AuthErrorCodes.ExpiredToken => ApiProblem(
                    StatusCodes.Status400BadRequest,
                    AuthErrorCodes.ExpiredToken,
                    "Ссылка сброса пароля истекла."),
                AuthErrorCodes.WeakPassword => ApiProblem(
                    StatusCodes.Status400BadRequest,
                    AuthErrorCodes.WeakPassword,
                    "Пароль не соответствует политике."),
                _ => ApiProblem(
                    StatusCodes.Status400BadRequest,
                    result.ErrorCode ?? AuthErrorCodes.InvalidToken,
                    "Ссылка сброса пароля недействительна.")
            };
        }

        return NoContent();
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [ServiceFilter(typeof(ValidationFilter<LoginRequest>))]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return result.ErrorCode switch
            {
                AuthErrorCodes.InvalidCredentials => ApiProblem(
                    StatusCodes.Status401Unauthorized,
                    AuthErrorCodes.InvalidCredentials,
                    "Неверный email или пароль."),
                AuthErrorCodes.EmailNotConfirmed => ApiProblem(
                    StatusCodes.Status403Forbidden,
                    AuthErrorCodes.EmailNotConfirmed,
                    "Email не подтверждён."),
                AuthErrorCodes.AccountLocked => ApiProblem(
                    StatusCodes.Status423Locked,
                    AuthErrorCodes.AccountLocked,
                    "Аккаунт временно заблокирован после неудачных попыток входа."),
                _ => ApiProblem(
                    StatusCodes.Status400BadRequest,
                    result.ErrorCode ?? AuthErrorCodes.InvalidCredentials,
                    "Не удалось выполнить вход.")
            };
        }

        SetRefreshCookie(result.RefreshToken!);

        return Ok(new LoginResponse(
            result.AccessToken!.Token,
            "Bearer",
            result.AccessToken.ExpiresIn,
            result.User!));
    }

    [HttpPost("refresh")]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(
            Request.Cookies[AuthCookies.RefreshToken],
            cancellationToken);

        if (!result.Succeeded)
        {
            ClearRefreshCookie();

            return ApiProblem(
                StatusCodes.Status401Unauthorized,
                result.ErrorCode ?? AuthErrorCodes.InvalidRefreshToken,
                "Refresh-токен недействителен. Требуется повторный вход.");
        }

        SetRefreshCookie(result.RefreshToken!);

        return Ok(new RefreshResponse(
            result.AccessToken!.Token,
            "Bearer",
            result.AccessToken.ExpiresIn));
    }

    [Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(
            Request.Cookies[AuthCookies.RefreshToken],
            cancellationToken);

        ClearRefreshCookie();

        return NoContent();
    }

    private void SetRefreshCookie(IssuedRefreshToken refreshToken) =>
        Response.Cookies.Append(
            AuthCookies.RefreshToken,
            refreshToken.Token,
            AuthCookieOptions.Create(environment, refreshToken.ExpiresAtUtc));

    private void ClearRefreshCookie() =>
        Response.Cookies.Delete(
            AuthCookies.RefreshToken,
            AuthCookieOptions.Create(environment, null));
}
