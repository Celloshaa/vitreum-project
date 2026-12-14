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

        Response.Headers.CacheControl = "no-store";
        return await _connections.PrepareAsync(principal.Value, cancellationToken);
    }

    [HttpPost("connect/options")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramConnectPreparation>> ConnectWithOptions(
        [FromBody] InstagramConnectionOptions options, CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        if (!SameOrigin() || options is null) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        return await _connections.PrepareAsync(principal.Value, options, cancellationToken);
    }

    [HttpGet("connections/{connectionId}")]
    public async Task<ActionResult<InstagramConnectionSession>> ConnectionSession(string connectionId, CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        return await _connections.GetSessionAsync(principal.Value, connectionId, cancellationToken);
    }

    [HttpPost("connections/{connectionId}/selection")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramConnectionSession>> SelectConnection(string connectionId,
        [FromBody] InstagramConnectionSelection selection, CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        if (!SameOrigin() || selection is null) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        return await _connections.SelectSessionAsync(principal.Value, connectionId, selection, cancellationToken);
    }

    [HttpPost("connections/{connectionId}/code")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramConnectionSession>> SubmitConnectionCode(string connectionId,
        [FromBody] InstagramConnectionCode code, CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        if (!SameOrigin() || code is null) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        return await _connections.SubmitSessionCodeAsync(principal.Value, connectionId, code, cancellationToken);
    }

    [HttpPost("connections/{connectionId}/bind")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramConnectionStatus>> BindConnection(string connectionId,
        [FromBody] InstagramConnectionBindingSelection selection, CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        if (!SameOrigin() || selection is null) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        return await _connections.BindSessionAsync(principal.Value, connectionId, selection.AccountId, cancellationToken);
    }

    private bool SameOrigin()
    {
        if (Request.Headers["Sec-Fetch-Site"] == "cross-site") return false;
        var origin = Request.Headers.Origin.ToString();
        return string.IsNullOrEmpty(origin) || string.Equals(origin, $"{Request.Scheme}://{Request.Host}", StringComparison.OrdinalIgnoreCase);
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
