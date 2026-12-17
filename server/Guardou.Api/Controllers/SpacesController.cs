using System.Net.Mime;
using Guardou.Api.Authentication;
using Guardou.Api.Models;
using Guardou.Application.Spaces;
using Guardou.Domain.Spaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Guardou.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/spaces")]
public sealed class SpacesController(SpaceService spaces, SpaceEncryption encryption) : ControllerBase
{
    private const string MemberRoute = "{id}/members/{userId}";

    [HttpGet(Name = "GetSpaces")]
    [ProducesResponseType<IReadOnlyList<SpaceEntry>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<IReadOnlyList<SpaceEntry>> List(CancellationToken cancellationToken)
    {
        return spaces.ListAsync(User.UserId(), cancellationToken);
    }

    [HttpGet("{id}", Name = "GetSpace")]
    [ProducesResponseType<SpaceEntry>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SpaceEntry> Get(string id, CancellationToken cancellationToken)
    {
        return spaces.GetAsync(User.UserId(), id, cancellationToken);
    }

    [HttpPost(Name = "CreateSpace")]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType<SpaceEntry>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(NewSpaceRequest request, CancellationToken cancellationToken)
    {
        SpaceLook look = new(request.Name, request.Icon, request.Color);
        SpaceEntry space = await spaces.CreateAsync(User.UserId(), look, request.Passphrase, cancellationToken);
        return CreatedAtRoute("GetSpace", new { id = space.Id }, space);
    }

    [HttpPut("{id}", Name = "UpdateSpace")]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType<SpaceEntry>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SpaceEntry> Update(string id, SpaceRequest request, CancellationToken cancellationToken)
    {
        return spaces.UpdateAsync(User.UserId(), id, LookOf(request), cancellationToken);
    }

    [HttpDelete("{id}", Name = "DeleteSpace")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await spaces.DeleteAsync(User.UserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpPut(MemberRoute, Name = "AddSpaceMember")]
    [ProducesResponseType<SpaceEntry>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SpaceEntry> AddMember(string id, string userId, CancellationToken cancellationToken)
    {
        return spaces.AddMemberAsync(User.UserId(), id, userId, cancellationToken);
    }

    [HttpDelete(MemberRoute, Name = "RemoveSpaceMember")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(string id, string userId, CancellationToken cancellationToken)
    {
        await spaces.RemoveMemberAsync(User.UserId(), id, userId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/unlock", Name = "UnlockSpace")]
    [EnableRateLimiting(AuthenticationRateLimit.Policy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Unlock(string id, PassphraseRequest request, CancellationToken cancellationToken)
    {
        await encryption.UnlockAsync(User.UserId(), id, request.Passphrase, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/lock", Name = "LockSpace")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Lock(string id, CancellationToken cancellationToken)
    {
        await encryption.LockAsync(User.UserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id}/passphrase", Name = "ChangeSpacePassphrase")]
    [EnableRateLimiting(AuthenticationRateLimit.Policy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ChangePassphrase(string id, PassphraseChangeRequest request, CancellationToken cancellationToken)
    {
        await encryption.ChangePassphraseAsync(User.UserId(), id, request.Passphrase, request.NewPassphrase, cancellationToken);
        return NoContent();
    }

    private static SpaceLook LookOf(SpaceRequest request)
    {
        return new SpaceLook(request.Name, request.Icon, request.Color);
    }
}
