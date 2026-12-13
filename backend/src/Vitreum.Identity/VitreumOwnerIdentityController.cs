using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Identity;

[Route("api/owner/identity")]
public sealed class VitreumOwnerIdentityController : AbpControllerBase
{
    private readonly VitreumIdentityService _identity;
    private readonly VitreumRequestSession _requestSession;

    public VitreumOwnerIdentityController(
        VitreumIdentityService identity,
        VitreumRequestSession requestSession)
    {
        _identity = identity;
        _requestSession = requestSession;
    }

    [HttpPut("users/{userId:guid}/capabilities/platform-owner")]
    public async Task<IActionResult> GrantPlatformOwner(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (!await _identity.HasCapabilityAsync(
                principal.Value.UserId,
                VitreumCapability.PlatformOwner,
                cancellationToken))
        {
            return Forbid();
        }

        await _identity.GrantCapabilityAsync(
            principal.Value.UserId,
            userId,
            VitreumCapability.PlatformOwner,
            cancellationToken);
        return NoContent();
    }

    [HttpDelete("users/{userId:guid}/capabilities/platform-owner")]
    public async Task<IActionResult> RevokePlatformOwner(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (!await _identity.HasCapabilityAsync(
                principal.Value.UserId,
                VitreumCapability.PlatformOwner,
                cancellationToken))
        {
            return Forbid();
        }

        await _identity.RevokeCapabilityAsync(
            principal.Value.UserId,
            userId,
            VitreumCapability.PlatformOwner,
            cancellationToken);
        return NoContent();
    }
}
