using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
        var sessionId = VitreumRequestSession.ReadSessionId(Request)!.Value;
        var status = await _browser.GetStatusAsync(principal.Value, cancellationToken);
        if (status.ProjectionPath is { } path)
        {
            if (!_projectionLease.Authorize(principal.Value, sessionId, path) &&
                !_projectionLease.Claim(principal.Value, sessionId, path))
            {
                return ActiveElsewhere();
            }
        }
        else
        {
            _projectionLease.ClearInactive(principal.Value);
        }
        return status;
    }

    [HttpPost("start")]
    [Consumes("application/json")]
    public async Task<ActionResult<VitreumBrowserStatus>> Start(
        [FromBody] VitreumBrowserStartRequest request,
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (request is null)
        {
            return BadRequest();
        }

        Response.Headers.CacheControl = "no-store";
        var sessionId = VitreumRequestSession.ReadSessionId(Request)!.Value;
        if (!_projectionLease.Reserve(principal.Value, sessionId))
        {
            return ActiveElsewhere();
        }
        var width = Math.Clamp(request.Width, 1, 8192);
        var height = Math.Clamp(request.Height, 1, 8192);
        try
        {
            var status = await _browser.StartAsync(
                principal.Value,
                width,
                height,
                CancellationToken.None);
            if (status.ProjectionPath is { } path)
            {
                if (!_projectionLease.BindReserved(principal.Value, sessionId, path))
                {
                    if (_projectionLease.CanStop(principal.Value, sessionId))
                    {
                        try
                        {
                            await _browser.StopAsync(principal.Value, CancellationToken.None);
                        }
                        catch
                        {
                            // The browser session remains inactive for this tab; the lease still fails closed.
                        }
                    }
                    return ActiveElsewhere();
                }
            }
            else
            {
                _projectionLease.ReleaseReservation(principal.Value, sessionId);
                _projectionLease.ClearInactive(principal.Value);
            }
            return status;
        }
        catch
        {
            _projectionLease.ReleaseReservation(principal.Value, sessionId);
            throw;
        }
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
        var sessionId = VitreumRequestSession.ReadSessionId(Request)!.Value;
        if (!_projectionLease.CanStop(principal.Value, sessionId))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        var status = await _browser.StopAsync(principal.Value, cancellationToken);
        _projectionLease.Revoke(principal.Value, sessionId);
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
        var sessionId = VitreumRequestSession.ReadSessionId(Request)!.Value;
        if (!_projectionLease.CanStop(principal.Value, sessionId))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        var status = await _browser.DisconnectAsync(principal.Value, cancellationToken);
        _projectionLease.Revoke(principal.Value, sessionId);
        return status;
    }

    [HttpPost("visibility")]
    [Consumes("application/json")]
    public async Task<ActionResult<VitreumBrowserStatus>> Visibility(
        [FromBody] VitreumBrowserVisibilityRequest? request,
        CancellationToken cancellationToken)
    {
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (request is null)
        {
            return BadRequest();
        }

        var visibility = request.Visibility?.Trim().ToLowerInvariant();
        if (visibility is not ("hidden" or "visible" or "closed"))
        {
            return BadRequest();
        }

        Response.Headers.CacheControl = "no-store";
        var sessionId = VitreumRequestSession.ReadSessionId(Request)!.Value;
        if (visibility != "visible" && !_projectionLease.CanStop(principal.Value, sessionId))
        {
            return ActiveElsewhere();
        }
        var status = await _browser.SetVisibilityAsync(
            principal.Value,
            visibility,
            CancellationToken.None);
        if (!status.ViewerActive)
        {
            _projectionLease.Revoke(principal.Value, sessionId);
        }
        return status;
    }

    [HttpGet("projection-access")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> AuthorizeProjection(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null || VitreumRequestSession.ReadSessionId(Request) is not Guid sessionId)
        {
            return Unauthorized();
        }

        return _projectionLease.Authorize(principal.Value, sessionId, Request.Headers["X-Vitreum-Projection-Path"].ToString())
            ? NoContent()
            : StatusCode(StatusCodes.Status403Forbidden);
    }

    private ActionResult<VitreumBrowserStatus> ActiveElsewhere()
    {
        return StatusCode(StatusCodes.Status409Conflict, new
        {
            error = new
            {
                code = "social.vitreum_browser_active_elsewhere",
                message = "Instagram sign-in is already active in another tab."
            }
        });
    }

    private async Task<VitreumPrincipal?> ResolvePrincipalAsync(
        CancellationToken cancellationToken)
    {
        return await _requestSession.ResolveAsync(Request, cancellationToken);
    }
}
