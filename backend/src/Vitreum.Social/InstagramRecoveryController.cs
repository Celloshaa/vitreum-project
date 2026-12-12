using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;

namespace Vitreum.Social;

[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/internal/social/instagram")]
public sealed class InstagramRecoveryController : AbpControllerBase
{
    private const string RecoverySecretHeader = "X-Vitreum-Social-Recovery-Secret";
    private static readonly Action<ILogger, Guid, string, string, Exception?> LogExistingConnectionRecovered =
        LoggerMessage.Define<Guid, string, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogExistingConnectionRecovered)),
            "Recovered existing Zernio Instagram connection for tenant {TenantId}, provider profile {ProviderProfileId}, account {ProviderAccountId}");

    private readonly IInstagramConnectionService _connections;
    private readonly VitreumRequestSession _requestSession;
    private readonly ZernioRecoveryContract _recovery;
    private readonly ILogger<InstagramRecoveryController> _logger;

    public InstagramRecoveryController(
        IInstagramConnectionService connections,
        VitreumRequestSession requestSession,
        ZernioRecoveryContract recovery,
        ILogger<InstagramRecoveryController> logger)
    {
        _connections = connections;
        _requestSession = requestSession;
        _recovery = recovery;
        _logger = logger;
    }

    [HttpPost("recover-existing")]
    public async Task<ActionResult<InstagramConnectionStatus>> RecoverExisting(
        [FromBody] InstagramExistingConnectionRecovery recovery,
        CancellationToken cancellationToken)
    {
        if (!_recovery.IsConfigured)
        {
            return NotFound();
        }

        var providedSecret = Request.Headers[RecoverySecretHeader].ToString();
        if (!_recovery.Matches(providedSecret))
        {
            return Unauthorized();
        }

        var principal = await _requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var status = await _connections.RecoverExistingAsync(
            principal.Value,
            recovery.ProviderProfileId,
            recovery.ProviderAccountId,
            recovery.ExpectedPlatformUserId,
            cancellationToken);

        LogExistingConnectionRecovered(
            _logger,
            principal.Value.TenantId,
            recovery.ProviderProfileId,
            recovery.ProviderAccountId,
            null);

        return status;
    }
}
