using Volo.Abp;
using Vitreum.Identity;

namespace Vitreum.Social;

public interface IVitreumBrowserService
{
    Task<VitreumBrowserStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> StartAsync(
        VitreumPrincipal principal,
        int viewportWidth,
        int viewportHeight,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> StopAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> SetVisibilityAsync(
        VitreumPrincipal principal,
        string visibility,
        CancellationToken cancellationToken = default);
}

internal sealed class VitreumBrowserService : IVitreumBrowserService
{
    private readonly IInstagramConnectionService _connections;
    private readonly IVitreumBrowserBridge _bridge;

    public VitreumBrowserService(
        IInstagramConnectionService connections,
        IVitreumBrowserBridge bridge)
    {
        _connections = connections;
        _bridge = bridge;
    }

    public async Task<VitreumBrowserStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var expectedPlatformUserId =
            await _connections.GetBoundPlatformUserIdAsync(principal, cancellationToken);
        if (string.IsNullOrWhiteSpace(expectedPlatformUserId))
        {
            throw new BusinessException("social.vitreum_browser_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.GetStatusAsync(
                ProfileId(principal),
                expectedPlatformUserId,
                cancellationToken));
        return PublicStatus(status);
    }

    public async Task<VitreumBrowserStatus> StartAsync(
        VitreumPrincipal principal,
        int viewportWidth,
        int viewportHeight,
        CancellationToken cancellationToken = default)
    {
        var official = await _connections.GetIdentityAsync(principal, cancellationToken);
        if (official is null ||
            string.IsNullOrWhiteSpace(official.Username) ||
            string.IsNullOrWhiteSpace(official.PlatformUserId))
        {
            throw new BusinessException("social.vitreum_browser_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.StartAsync(
                ProfileId(principal),
                official.Username,
                official.PlatformUserId,
                viewportWidth,
                viewportHeight,
                cancellationToken));
        return PublicStatus(status);
    }

    public async Task<VitreumBrowserStatus> StopAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var status = await BridgeCallAsync(
            () => _bridge.StopAsync(ProfileId(principal), cancellationToken));
        return PublicStatus(status);
    }

    public async Task<VitreumBrowserStatus> DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var expectedPlatformUserId =
            await _connections.GetBoundPlatformUserIdAsync(principal, cancellationToken);
        if (string.IsNullOrWhiteSpace(expectedPlatformUserId))
        {
            throw new BusinessException("social.vitreum_browser_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.DisconnectAsync(
                ProfileId(principal),
                expectedPlatformUserId,
                cancellationToken));
        return PublicStatus(status);
    }

    public async Task<VitreumBrowserStatus> SetVisibilityAsync(
        VitreumPrincipal principal,
        string visibility,
        CancellationToken cancellationToken = default)
    {
        var expectedPlatformUserId =
            await _connections.GetBoundPlatformUserIdAsync(principal, cancellationToken);
        if (string.IsNullOrWhiteSpace(expectedPlatformUserId))
        {
            throw new BusinessException("social.vitreum_browser_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.SetVisibilityAsync(
                ProfileId(principal),
                expectedPlatformUserId,
                visibility,
                cancellationToken));
        return PublicStatus(status);
    }

    private static string ProfileId(VitreumPrincipal principal)
    {
        return $"tenant-{principal.TenantId:N}";
    }

    private static VitreumBrowserStatus PublicStatus(VitreumBrowserBridgeStatus status)
    {
        return new VitreumBrowserStatus(
            status.State,
            status.ViewerActive,
            status.ProfileStored,
            status.ProjectionPath);
    }

    private static async Task<T> BridgeCallAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (VitreumBrowserBridgeException)
        {
            throw new BusinessException("social.vitreum_browser_unavailable");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException("social.vitreum_browser_unavailable");
        }
        catch (TaskCanceledException)
        {
            throw new BusinessException("social.vitreum_browser_unavailable");
        }
    }
}
