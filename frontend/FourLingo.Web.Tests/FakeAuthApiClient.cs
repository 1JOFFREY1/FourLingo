using FourLingo.Web.Services.Auth;

namespace FourLingo.Web.Tests;

internal sealed class FakeAuthApiClient : IAuthApiClient
{
    public Func<LoginRequest, Task<LoginResponse>>? LoginHandler { get; set; }

    public Func<RegisterRequest, Task<RegisterResponse>>? RegisterHandler { get; set; }

    public Func<ConfirmEmailRequest, Task>? ConfirmEmailHandler { get; set; }

    public Func<ResendConfirmationRequest, Task>? ResendHandler { get; set; }

    public Func<ResetPasswordRequest, Task>? ResetPasswordHandler { get; set; }

    public Func<ForgotPasswordRequest, Task>? ForgotPasswordHandler { get; set; }

    public Func<CancellationToken, Task<RefreshResponse?>>? RefreshHandler { get; set; }

    public int LoginCalls { get; private set; }

    public int RegisterCalls { get; private set; }

    public int LogoutCalls { get; private set; }

    public int ForgotPasswordCalls { get; private set; }

    public int RefreshCalls { get; private set; }

    public bool LogoutCompleted { get; private set; }

    public Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        LoginCalls++;
        return LoginHandler?.Invoke(request)
            ?? throw new InvalidOperationException("LoginAsync не настроен в этом тесте.");
    }

    public Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        RegisterCalls++;
        return RegisterHandler?.Invoke(request)
            ?? throw new InvalidOperationException("RegisterAsync не настроен в этом тесте.");
    }

    public Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken = default)
        => ConfirmEmailHandler?.Invoke(request)
            ?? throw new InvalidOperationException("ConfirmEmailAsync не настроен в этом тесте.");

    public Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken = default)
        => ResendHandler?.Invoke(request)
            ?? throw new InvalidOperationException("ResendConfirmationAsync не настроен в этом тесте.");

    public Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        ForgotPasswordCalls++;
        return ForgotPasswordHandler?.Invoke(request)
            ?? throw new InvalidOperationException("ForgotPasswordAsync не настроен в этом тесте.");
    }

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
        => ResetPasswordHandler?.Invoke(request)
            ?? throw new InvalidOperationException("ResetPasswordAsync не настроен в этом тесте.");

    public Task<RefreshResponse?> TryRefreshAsync(CancellationToken cancellationToken = default)
    {
        RefreshCalls++;
        return RefreshHandler?.Invoke(cancellationToken) ?? Task.FromResult<RefreshResponse?>(null);
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        LogoutCalls++;
        LogoutCompleted = true;
        return Task.CompletedTask;
    }
}
