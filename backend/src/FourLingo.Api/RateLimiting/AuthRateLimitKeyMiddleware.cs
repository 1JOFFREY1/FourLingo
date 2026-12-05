using System.Text;
using System.Text.Json;

namespace FourLingo.Api.RateLimiting;

public sealed class AuthRateLimitKeyMiddleware(RequestDelegate next)
{
    /// <summary>
    /// Credential payloads are tiny (email, password, display name). 8 KB is
    /// far above the largest of them and stops the middleware from buffering an
    /// arbitrarily large body just to look for "email"; the limiter still
    /// applies, keyed by IP.
    /// </summary>
    private const int MaxBodyBytes = 8192;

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

        // Buffering stays on: the endpoint reads the same body afterwards.
        request.EnableBuffering();

        if (request.ContentLength is > MaxBodyBytes)
        {
            // Do not read an oversized body at all; without an email the
            // limiter falls back to the IP key. Returning 413 is the endpoint's
            // concern, not this middleware's.
            return null;
        }

        request.Body.Position = 0;

        var body = await ReadBodyAsync(request.Body, context.RequestAborted);
        request.Body.Position = 0;

        if (body is null || string.IsNullOrWhiteSpace(body))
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

    /// <summary>
    /// Reads at most <see cref="MaxBodyBytes"/> bytes and returns <c>null</c>
    /// when the body is larger, so a chunked request without Content-Length is
    /// capped too. The buffered stream is still readable from the start by the
    /// endpoint.
    /// </summary>
    private static async Task<string?> ReadBodyAsync(
        Stream body,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxBodyBytes + 1];
        var total = 0;

        while (total < buffer.Length)
        {
            var read = await body.ReadAsync(
                buffer.AsMemory(total),
                cancellationToken);

            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total > MaxBodyBytes
            ? null
            : Encoding.UTF8.GetString(buffer, 0, total);
    }
}
