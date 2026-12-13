using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Identity;

[Route("api/me")]
public sealed class VitreumCurrentUserController : AbpControllerBase
{
    private readonly VitreumIdentityService _identity;
    private readonly VitreumRequestSession _requestSession;

    public VitreumCurrentUserController(
        VitreumIdentityService identity,
        VitreumRequestSession requestSession)
    {
        _identity = identity;
        _requestSession = requestSession;
    }

    [HttpGet]
    public async Task<VitreumCurrentUser> GetCurrentUser(CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return await _identity.GetCurrentUserAsync(principal, cancellationToken);
    }
}
