namespace FourLingo.Application.Auth;

public sealed record ResetPasswordRequest(
    string Email,
    string Token,
    string NewPassword);
