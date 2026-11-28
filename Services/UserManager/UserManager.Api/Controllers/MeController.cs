using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserManager.Api.Contracts.Requests;
using UserManager.Api.Contracts.Responses;
using UserManager.Application.Avatars;
using UserManager.Application.UseCases.Avatars.Commands;
using UserManager.Application.UseCases.Avatars.Queries;
using UserManager.Application.UseCases.Users.Commands;
using UserManager.Application.UseCases.Users.Queries;

namespace UserManager.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/me")]
public sealed class MeController : ControllerBase
{
    private const long AvatarRequestLimit = 3 * 1024 * 1024;
    private const string VersionedAvatarCache = "private, max-age=31536000, immutable";
    private const string UnversionedAvatarCache = "private, no-cache";

    private readonly IMediator _mediator;

    public MeController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetCurrentUserQuery(), cancellationToken);

        if (!result.IsSuccess)
            return this.Failure(result);

        var user = result.Value!;
        return Ok(new MeResponse(user.Id, user.Name, user.Email, user.CreatedAt, user.AvatarId));
    }

    [HttpPut]
    public async Task<IActionResult> Rename([FromBody] RenameUserRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new RenameCurrentUserCommand(request.Name), cancellationToken);

        if (!result.IsSuccess)
            return this.Failure(result);

        return NoContent();
    }

    [HttpPut("avatar")]
    [RequestSizeLimit(AvatarRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = AvatarRequestLimit)]
    public async Task<IActionResult> ChangeAvatar(IFormFile? file, CancellationToken cancellationToken)
    {
        await using var content = file?.OpenReadStream() ?? Stream.Null;
        var result = await _mediator.Send(new ChangeCurrentUserAvatarCommand(content, file?.Length ?? 0), cancellationToken);

        if (!result.IsSuccess)
            return this.Failure(result);

        return NoContent();
    }

    [HttpGet("avatar")]
    public async Task<IActionResult> GetAvatar([FromQuery(Name = "v")] Guid? version, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetCurrentUserAvatarQuery(version), cancellationToken);

        if (!result.IsSuccess)
            return this.Failure(result);

        var avatar = result.Value!;
        Response.Headers.CacheControl = avatar.IsRequestedVersion ? VersionedAvatarCache : UnversionedAvatarCache;
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(avatar.Content, AvatarFormat.ContentType);
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> RemoveAvatar(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new RemoveCurrentUserAvatarCommand(), cancellationToken);

        if (!result.IsSuccess)
            return this.Failure(result);

        return NoContent();
    }
}
