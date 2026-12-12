using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Auditing;
using Vitreum.Identity;

namespace Vitreum.Social;

[DisableAuditing]
[Route("api/social/advanced/viewer")]
public sealed class AdvancedBrowserController : AbpControllerBase
{
    private readonly IAdvancedBrowserService _advanced;
    private readonly VitreumRequestSession _requestSession;

    public AdvancedBrowserController(
        IAdvancedBrowserService advanced,
        VitreumRequestSession requestSession)
    {
        _advanced = advanced;
        _requestSession = requestSession;
    }

    [HttpGet("status")]
    public async Task<ActionResult<AdvancedViewerStatus>> GetStatus(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        return await _advanced.GetStatusAsync(principal.Value, cancellationToken);
    }

    [HttpPost("start")]
    public async Task<ActionResult<AdvancedViewerStatus>> Start(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        return await _advanced.StartAsync(principal.Value, cancellationToken);
    }

    [HttpPost("stop")]
    public async Task<ActionResult<AdvancedViewerStatus>> Stop(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        return await _advanced.StopAsync(principal.Value, cancellationToken);
    }

    [HttpGet("frame")]
    public async Task<IActionResult> GetFrame(CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        var frame = await _advanced.GetFrameAsync(principal.Value, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(frame, "image/jpeg");
    }

    [HttpGet("stream")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> Stream(CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.StatusCode = 200;
        Response.ContentType = "multipart/x-mixed-replace; boundary=frame";
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Accel-Buffering"] = "no";
        await _advanced.StreamFramesAsync(principal.Value, Response.Body, cancellationToken);
        return new EmptyResult();
    }

    [HttpPost("input")]
    public async Task<ActionResult<AdvancedViewerStatus>> Input(
        [FromBody] AdvancedViewerInput input,
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        return await _advanced.SendInputAsync(principal.Value, input, cancellationToken);
    }

    private async Task<VitreumPrincipal?> ResolvePrincipalAsync(
        CancellationToken cancellationToken)
    {
        return await _requestSession.ResolveAsync(Request, cancellationToken);
    }
}
