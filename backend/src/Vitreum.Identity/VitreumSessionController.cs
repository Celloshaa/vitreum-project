using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Identity;

[Route("api/auth")]
public sealed class VitreumSessionController : AbpControllerBase
{
    private static readonly Action<ILogger, Guid, Exception?> LogSessionEndHandlerFailed =
        LoggerMessage.Define<Guid>(
            LogLevel.Warning,
            new EventId(1, nameof(LogSessionEndHandlerFailed)),
            "Session end handler failed for session {SessionId}.");

    private readonly VitreumIdentityService _identity;
    private readonly VitreumRequestSession _requestSession;
    private readonly IEnumerable<IVitreumSessionEndHandler> _sessionEndHandlers;
    private readonly ILogger<VitreumSessionController> _logger;

    public VitreumSessionController(
        VitreumIdentityService identity,
        VitreumRequestSession requestSession,
        IEnumerable<IVitreumSessionEndHandler> sessionEndHandlers,
        ILogger<VitreumSessionController> logger)
    {
        _identity = identity;
        _requestSession = requestSession;
        _sessionEndHandlers = sessionEndHandlers;
        _logger = logger;
    }

    [HttpGet("session")]
    public async Task<SessionResponse> GetSession(CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return new SessionResponse(principal is not null);
    }

    [HttpPost("session")]
    public async Task<SessionResponse> StartSession(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is not null)
        {
            Response.Headers.CacheControl = "no-store";
            return new SessionResponse(true);
        }

        var authenticated = await _identity.AuthenticateAsync(
            request.Username,
            request.Password,
            cancellationToken);
        if (authenticated is not VitreumPrincipal value)
        {
            throw new BusinessException("identity.invalid_credentials");
        }

        var sessionId = await _identity.StartSessionAsync(value.UserId, cancellationToken);

        Response.Cookies.Append(
            VitreumSessionCookie.Name,
            sessionId.ToString("N"),
            CreateSessionCookieOptions(Request.IsHttps));
        Response.Headers.CacheControl = "no-store";

        return new SessionResponse(true);
    }

    [HttpPost("logout")]
    public async Task Logout(CancellationToken cancellationToken)
    {
        var sessionId = VitreumRequestSession.ReadSessionId(Request);
        if (sessionId is Guid value)
        {
            var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
            if (principal is VitreumPrincipal resolved)
            {
                foreach (var handler in _sessionEndHandlers)
                {
                    try
                    {
                        await handler.SessionEndingAsync(
                            value,
                            resolved,
                            CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        LogSessionEndHandlerFailed(_logger, value, exception);
                    }
                }
            }
            await _identity.EndSessionAsync(value, cancellationToken);
        }

        Response.Cookies.Delete(
            VitreumSessionCookie.Name,
            CreateSessionCookieOptions(Request.IsHttps));
    }

    private static CookieOptions CreateSessionCookieOptions(bool secure)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/"
        };
    }
}

public sealed record LoginRequest(string Username, string Password);

public sealed record SessionResponse(bool Authenticated);
