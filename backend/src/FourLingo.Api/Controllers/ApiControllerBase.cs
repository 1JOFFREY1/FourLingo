using System.IdentityModel.Tokens.Jwt;
using FourLingo.Api.Errors;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>
    /// Fallback error code for an unmapped failure. A concrete "not found" code
    /// here would send the client hunting for a resource that does not exist
    /// (backend review A2).
    /// </summary>
    protected const string ServerErrorCode = "server_error";

    /// <summary>
    /// The learner from the JWT <c>sub</c> claim — the single place the token is
    /// parsed (backend review M1). Null means the request has no usable token.
    /// </summary>
    protected Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;

    protected IActionResult ApiProblem(
        int statusCode,
        string code,
        string detail) =>
        ApiProblemDetailsFactory.Create(HttpContext, statusCode, code, detail);
}
