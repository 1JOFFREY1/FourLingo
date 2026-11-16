namespace FourLingo.Api.RateLimiting;

public static class RateLimitPolicies
{
    public const string Login = "auth-login";

    public const string Register = "auth-register";

    public const string Refresh = "auth-refresh";

    public const string ResendConfirmation = "auth-resend-confirmation";

    public const string ForgotPassword = "auth-forgot-password";
}

public static class RateLimitKeys
{
    public const string Email = "RateLimit:Email";

    public const string Session = "RateLimit:Session";
}
