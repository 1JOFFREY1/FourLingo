using FourLingo.Api.Errors;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult ApiProblem(
        int statusCode,
        string code,
        string detail) =>
        ApiProblemDetailsFactory.Create(HttpContext, statusCode, code, detail);
}
