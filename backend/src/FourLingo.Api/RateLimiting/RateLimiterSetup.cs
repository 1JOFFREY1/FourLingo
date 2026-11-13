using System.Globalization;
using System.Threading.RateLimiting;
using FourLingo.Api.Errors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.Api.RateLimiting;

public static class RateLimiterSetup
{
    public static IServiceCollection AddAuthRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var options = configuration
            .GetSection(RateLimitOptions.SectionName)
            .Get<RateLimitOptions>() ?? new RateLimitOptions();

        services.AddSingleton(options);
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiter.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(
                    MetadataName.RetryAfter,
                    out var retryAfter))
                {
                    var seconds = Math.Max(
                        1,
                        (int)Math.Ceiling(retryAfter.TotalSeconds));

                    context.HttpContext.Response.Headers.RetryAfter =
                        seconds.ToString(CultureInfo.InvariantCulture);
                }

                var problem = ApiProblemDetailsFactory.Build(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    "too_many_requests",
                    "Слишком много запросов. Повторите позже.");

                context.HttpContext.Response.StatusCode =
                    StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType =
                    "application/problem+json";

                await context.HttpContext.Response.WriteAsJsonAsync(
                    problem,
                    cancellationToken);
            };

            limiter.AddPolicy(
                RateLimitPolicies.Login,
                context => CreatePartition(
                    context,
                    RateLimitPolicies.Login,
                    options => options.LoginPermitLimit,
                    TimeSpan.FromMinutes(1)));

            limiter.AddPolicy(
                RateLimitPolicies.Register,
                context => CreatePartition(
                    context,
                    RateLimitPolicies.Register,
                    options => options.RegisterPermitLimit,
                    TimeSpan.FromHours(1)));

            limiter.AddPolicy(
                RateLimitPolicies.Refresh,
                context => CreatePartition(
                    context,
                    RateLimitPolicies.Refresh,
                    options => options.RefreshPermitLimit,
                    TimeSpan.FromMinutes(1)));

            limiter.AddPolicy(
                RateLimitPolicies.ResendConfirmation,
                context => CreatePartition(
                    context,
                    RateLimitPolicies.ResendConfirmation,
                    options => options.ResendConfirmationPermitLimit,
                    TimeSpan.FromHours(1)));

            limiter.AddPolicy(
                RateLimitPolicies.ForgotPassword,
                context => CreatePartition(
                    context,
                    RateLimitPolicies.ForgotPassword,
                    options => options.ForgotPasswordPermitLimit,
                    TimeSpan.FromHours(1)));
        });

        return services;
    }

    private static RateLimitPartition<string> CreatePartition(
        HttpContext context,
        string policy,
        Func<RateLimitOptions, int> getPermitLimit,
        TimeSpan window)
    {
        var options = context.RequestServices.GetRequiredService<RateLimitOptions>();
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var email = context.Items[RateLimitKeys.Email] as string;
        var session = context.Items[RateLimitKeys.Session] as string;

        var key = policy switch
        {
            RateLimitPolicies.Login => $"{ip}:{email ?? "unknown"}",
            RateLimitPolicies.Register => ip,
            RateLimitPolicies.Refresh => $"{ip}:{session ?? "anonymous"}",
            RateLimitPolicies.ResendConfirmation => $"{ip}:{email ?? "unknown"}",
            RateLimitPolicies.ForgotPassword => $"{ip}:{email ?? "unknown"}",
            _ => ip
        };

        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, getPermitLimit(options)),
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true
            });
    }
}
