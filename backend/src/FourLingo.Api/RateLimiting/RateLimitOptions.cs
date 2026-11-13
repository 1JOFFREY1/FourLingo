namespace FourLingo.Api.RateLimiting;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    public int LoginPermitLimit { get; set; } = 5;

    public int RegisterPermitLimit { get; set; } = 3;

    public int RefreshPermitLimit { get; set; } = 30;

    public int ResendConfirmationPermitLimit { get; set; } = 3;

    public int ForgotPasswordPermitLimit { get; set; } = 3;
}
