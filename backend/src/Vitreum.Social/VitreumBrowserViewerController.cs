using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Auditing;
using Vitreum.Identity;

namespace Vitreum.Social;

[DisableAuditing]
[Route("api/social/vitreum-browser/viewer")]
public sealed class VitreumBrowserController : AbpControllerBase
{
    private readonly IVitreumBrowserService _browser;
    private readonly VitreumRequestSession _requestSession;
    private readonly VitreumBrowserProjectionLease _projectionLease;

    public VitreumBrowserController(
        IVitreumBrowserService browser,
        VitreumRequestSession requestSession,
        VitreumBrowserProjectionLease projectionLease)
    {
        _browser = browser;
        _requestSession = requestSession;
        _projectionLease = projectionLease;
    }

    [HttpGet("status")]
    public async Task<ActionResult<VitreumBrowserStatus>> GetStatus(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var status = await _browser.GetStatusAsync(principal.Value, cancellationToken);
        ApplyProjectionLease(principal.Value, status);
        return status;
    }

    [HttpPost("check")]
    public async Task<ActionResult<VitreumBrowserStatus>> Check(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var status = await _browser.CheckAsync(principal.Value, cancellationToken);
        ApplyProjectionLease(principal.Value, status);
        return status;
    }

    [HttpPost("start")]
    public async Task<ActionResult<VitreumBrowserStatus>> Start(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
        VitreumBrowserStartRequest? request,
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var status = await _browser.StartAsync(
            principal.Value,
            request?.DeviceDescriptor,
            CancellationToken.None);
        ApplyProjectionLease(principal.Value, status);
        return status;
    }

    [HttpPost("stop")]
    public async Task<ActionResult<VitreumBrowserStatus>> Stop(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var status = await _browser.StopAsync(principal.Value, cancellationToken);
        _projectionLease.Revoke(principal.Value);
        return status;
    }

    [HttpPost("disconnect")]
    public async Task<ActionResult<VitreumBrowserStatus>> Disconnect(
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var status = await _browser.DisconnectAsync(principal.Value, cancellationToken);
        _projectionLease.Revoke(principal.Value);
        return status;
    }

    [HttpGet("projection-access")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> AuthorizeProjection(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null || VitreumRequestSession.ReadSessionId(Request) is not Guid)
        {
            return Unauthorized();
        }

        return _projectionLease.Authorize(principal.Value, Request.Headers["X-Vitreum-Projection-Path"].ToString())
            ? NoContent()
            : StatusCode(StatusCodes.Status403Forbidden);
    }

    private void ApplyProjectionLease(VitreumPrincipal principal, VitreumBrowserStatus status)
    {
        if (status.ProjectionPath is { } path)
        {
            _projectionLease.Claim(principal, path);
        }
        else
        {
            _projectionLease.ClearInactive(principal);
        }
    }

    private async Task<VitreumPrincipal?> ResolvePrincipalAsync(
        CancellationToken cancellationToken)
    {
        return await _requestSession.ResolveAsync(Request, cancellationToken);
    }
}
