using System.IdentityModel.Tokens.Jwt;
using FourLingo.Api.Filters;
using FourLingo.Application.Auth;
using FourLingo.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/users")]
public sealed class UsersController(IUserProfileService profiles) : ApiControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await profiles.GetAsync(userId.Value, cancellationToken);

        return result.Succeeded
            ? Ok(result.Profile)
            : ApiProblem(
                StatusCodes.Status401Unauthorized,
                result.ErrorCode ?? UserProfileErrorCodes.NotFound,
                "Пользователь не найден.");
    }

    [HttpPatch("me")]
    [ServiceFilter(typeof(ValidationFilter<UpdateProfileRequest>))]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await profiles.UpdateAsync(
            userId.Value,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Profile)
            : ApiProblem(
                StatusCodes.Status400BadRequest,
                result.ErrorCode ?? UserProfileErrorCodes.UpdateFailed,
                "Не удалось обновить профиль.");
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}
