using Volo.Abp;
using Vitreum.Identity;

namespace Vitreum.Social;

internal sealed class VitreumBrowserSessionEndHandler : IVitreumSessionEndHandler
{
    private readonly IVitreumBrowserService _browser;
    private readonly VitreumBrowserProjectionLease _projectionLease;

    public VitreumBrowserSessionEndHandler(
        IVitreumBrowserService browser,
        VitreumBrowserProjectionLease projectionLease)
    {
        _browser = browser;
        _projectionLease = projectionLease;
    }

    public async Task SessionEndingAsync(
        Guid sessionId,
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        _projectionLease.Revoke(principal, sessionId);
        try
        {
            await _browser.StopAsync(principal, CancellationToken.None);
        }
        catch (BusinessException)
        {
            // Browser shutdown is best-effort and must never block logout.
        }
    }
}
