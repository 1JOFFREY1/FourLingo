using FourLingo.Api.Errors;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace FourLingo.Api.Authorization;

/// <summary>
/// Turns the authorization failure of the <c>Admin</c> policy into the
/// <c>403 forbidden</c> ProblemDetails of <c>docs/API_ADMIN.md</c> §1/§11.
/// Every other outcome is delegated to the default handler, so the guest
/// challenge stays <c>401</c>, other policies keep their current responses and
/// the controller-level <c>email_not_confirmed</c> 403 is untouched.
/// </summary>
public sealed class AdminAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        // Only an authenticated user that lacks the Admin role reaches Forbidden;
        // a guest is Challenged and falls through to the default 401. The policy
        // object in .NET 10 has no name, so the endpoint metadata is the source
        // of truth for "this route is Admin-only".
        var isAdminPolicy = context.GetEndpoint()?.Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Any(data => string.Equals(
                data.Policy,
                AuthorizationPolicies.Admin,
                StringComparison.Ordinal)) == true;

        if (authorizeResult.Forbidden &&
            isAdminPolicy &&
            context.User.Identity?.IsAuthenticated == true)
        {
            var problem = ApiProblemDetailsFactory.Build(
                context,
                StatusCodes.Status403Forbidden,
                AdminErrorCodes.Forbidden,
                "Требуется роль Admin.");

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: context.RequestAborted);
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
