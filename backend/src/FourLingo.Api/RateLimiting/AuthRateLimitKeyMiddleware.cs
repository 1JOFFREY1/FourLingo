using System.Text;
using System.Text.Json;

namespace FourLingo.Api.RateLimiting;

public sealed class AuthRateLimitKeyMiddleware(RequestDelegate next)
{
    private static readonly PathString LoginPath = "/api/v1/auth/login";
    private static readonly PathString RegisterPath = "/api/v1/auth/register";
    private static readonly PathString ResendPath = "/api/v1/auth/resend-confirmation";
    private static readonly PathString ForgotPasswordPath = "/api/v1/auth/forgot-password";
    private static readonly PathString RefreshPath = "/api/v1/auth/refresh";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!HttpMethods.IsPost(context.Request.Method))
        {
            await next(context);
            return;
        }

        var path = context.Request.Path;

        if (path == LoginPath || path == RegisterPath ||
            path == ResendPath || path == ForgotPasswordPath)
        {
            var email = await ReadEmailAsync(context);
            if (!string.IsNullOrWhiteSpace(email))
            {
                context.Items[RateLimitKeys.Email] = email.Trim().ToLowerInvariant();
            }
        }
        else if (path == RefreshPath)
        {
            var session = context.Request.Cookies["refresh_token"];
            if (!string.IsNullOrWhiteSpace(session))
            {
                context.Items[RateLimitKeys.Session] = session;
            }
        }

        await next(context);
    }

    private static async Task<string?> ReadEmailAsync(HttpContext context)
    {
        var request = context.Request;
        request.EnableBuffering();
        request.Body.Position = 0;

        using var reader = new StreamReader(
            request.Body,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);

        var body = await reader.ReadToEndAsync(context.RequestAborted);
        request.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (string.Equals(
                    property.Name,
                    "email",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return property.Value.ValueKind == JsonValueKind.String
                        ? property.Value.GetString()
                        : null;
                }
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
