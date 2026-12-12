using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;

namespace Vitreum.Social;

[Route("api/social/instagram")]
public sealed class InstagramConnectionController : AbpControllerBase
{
    private readonly IInstagramConnectionService _connections;
    private readonly VitreumRequestSession _requestSession;

    public InstagramConnectionController(
        IInstagramConnectionService connections,
        VitreumRequestSession requestSession)
    {
        _connections = connections;
        _requestSession = requestSession;
    }

    [HttpGet("status")]
    public async Task<ActionResult<InstagramConnectionStatus>> GetStatus(
        CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        return await _connections.GetStatusAsync(principal.Value, cancellationToken);
    }

    [HttpPost("connect")]
    public async Task<ActionResult<InstagramConnectPreparation>> Connect(
        CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        return await _connections.PrepareAsync(principal.Value, cancellationToken);
    }

    [HttpPost("complete")]
    public async Task<ActionResult<InstagramConnectionStatus>> Complete(
        [FromBody] InstagramConnectCompletion completion,
        CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        return await _connections.CompleteAsync(
            principal.Value,
            completion.ProviderProfileId,
            completion.ProviderAccountId,
            cancellationToken);
    }

    [HttpPost("disconnect")]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        await _connections.DisconnectAsync(principal.Value, cancellationToken);
        return NoContent();
    }
}
