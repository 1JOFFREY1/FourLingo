using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Admin tags of <c>docs/API_ADMIN.md</c> §7. A tag is a standalone resource,
/// so it has its own GET and the only admin POST that returns a Location.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/tags")]
public sealed class AdminTagsController(IAdminContentService admin)
    : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetTags(CancellationToken cancellationToken)
    {
        var result = await admin.GetTagsAsync(cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpGet("{tagId:guid}")]
    public async Task<IActionResult> GetTag(
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var result = await admin.GetTagAsync(tagId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpPost]
    [ServiceFilter(typeof(ValidationFilter<CreateTagRequest>))]
    public async Task<IActionResult> CreateTag(
        [FromBody] CreateTagRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.CreateTagAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return AdminProblem(result.ErrorCode);
        }

        var created = result.Value!;

        return CreatedAtAction(
            nameof(GetTag),
            new { tagId = created.Id },
            created);
    }

    [HttpPut("{tagId:guid}")]
    [ServiceFilter(typeof(ValidationFilter<UpdateTagRequest>))]
    public async Task<IActionResult> UpdateTag(
        Guid tagId,
        [FromBody] UpdateTagRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.UpdateTagAsync(
            tagId,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpDelete("{tagId:guid}")]
    public async Task<IActionResult> DeleteTag(
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var result = await admin.DeleteTagAsync(tagId, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : AdminProblem(result.ErrorCode);
    }
}
