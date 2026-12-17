using Volo.Abp;
using Vitreum.Identity;

namespace Vitreum.Social;

public interface IAdvancedBrowserService
{
    Task<AdvancedViewerStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<AdvancedViewerStatus> StartAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<byte[]> GetFrameAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task StreamFramesAsync(
        VitreumPrincipal principal,
        Stream destination,
        CancellationToken cancellationToken = default);
    Task<AdvancedViewerStatus> SendInputAsync(
        VitreumPrincipal principal,
        AdvancedViewerInput input,
        CancellationToken cancellationToken = default);

    Task<AdvancedViewerStatus> StopAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<AdvancedViewerStatus> DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);
}

internal sealed class AdvancedBrowserService : IAdvancedBrowserService
{
    private readonly IInstagramConnectionService _connections;
    private readonly IAdvancedBrowserBridge _bridge;

    public AdvancedBrowserService(
        IInstagramConnectionService connections,
        IAdvancedBrowserBridge bridge)
    {
        _connections = connections;
        _bridge = bridge;
    }

    public async Task<AdvancedViewerStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var expectedPlatformUserId =
            await _connections.GetBoundPlatformUserIdAsync(principal, cancellationToken);
        if (string.IsNullOrWhiteSpace(expectedPlatformUserId))
        {
            throw new BusinessException("social.advanced_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.GetStatusAsync(
                ProfileId(principal),
                expectedPlatformUserId,
                cancellationToken));
        return PublicStatus(status);
    }

    public async Task<AdvancedViewerStatus> StartAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var official = await _connections.GetIdentityAsync(principal, cancellationToken);
        if (official is null ||
            string.IsNullOrWhiteSpace(official.Username) ||
            string.IsNullOrWhiteSpace(official.PlatformUserId))
        {
            throw new BusinessException("social.advanced_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.StartAsync(
                ProfileId(principal),
                official.Username,
                official.PlatformUserId,
                cancellationToken));
        return PublicStatus(status);
    }

    public Task<byte[]> GetFrameAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        return BridgeCallAsync(
            () => _bridge.GetFrameAsync(ProfileId(principal), cancellationToken));
    }

    public Task StreamFramesAsync(
        VitreumPrincipal principal,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        return BridgeCallAsync(
            () => _bridge.CopyStreamAsync(
                ProfileId(principal),
                destination,
                cancellationToken));
    }

    public async Task<AdvancedViewerStatus> SendInputAsync(
        VitreumPrincipal principal,
        AdvancedViewerInput input,
        CancellationToken cancellationToken = default)
    {
        ValidateInput(input);
        var status = await BridgeCallAsync(
            () => _bridge.SendInputAsync(
                ProfileId(principal),
                input,
                cancellationToken));
        return PublicStatus(status);
    }

    public async Task<AdvancedViewerStatus> StopAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var status = await BridgeCallAsync(
            () => _bridge.StopAsync(ProfileId(principal), cancellationToken));
        return PublicStatus(status);
    }

    public async Task<AdvancedViewerStatus> DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var expectedPlatformUserId =
            await _connections.GetBoundPlatformUserIdAsync(principal, cancellationToken);
        if (string.IsNullOrWhiteSpace(expectedPlatformUserId))
        {
            throw new BusinessException("social.advanced_official_required");
        }

        var status = await BridgeCallAsync(
            () => _bridge.DisconnectAsync(
                ProfileId(principal),
                expectedPlatformUserId,
                cancellationToken));
        return PublicStatus(status);
    }

    private static string ProfileId(VitreumPrincipal principal)
    {
        return $"tenant-{principal.TenantId:N}";
    }

    private static AdvancedViewerStatus PublicStatus(AdvancedBrowserBridgeStatus status)
    {
        return new AdvancedViewerStatus(
            status.State,
            status.ViewerActive,
            status.ProfileStored,
            status.ProjectionPath);
    }

    private static void ValidateInput(AdvancedViewerInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Kind) ||
            input.Kind.Length > 16 ||
            string.IsNullOrWhiteSpace(input.Phase) ||
            input.Phase.Length > 16 ||
            (input.Button?.Length ?? 0) > 16 ||
            (input.Key?.Length ?? 0) > 64 ||
            (input.Code?.Length ?? 0) > 64 ||
            (input.Text?.Length ?? 0) > 8)
        {
            throw new BusinessException("social.advanced_input_invalid");
        }
    }

    private static async Task<T> BridgeCallAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (AdvancedBrowserBridgeException exception)
        {
            throw new BusinessException(MapBridgeCode(exception.Code));
        }
        catch (HttpRequestException)
        {
            throw new BusinessException("social.advanced_unavailable");
        }
        catch (TaskCanceledException)
        {
            throw new BusinessException("social.advanced_unavailable");
        }
    }

    private static async Task BridgeCallAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (AdvancedBrowserBridgeException exception)
        {
            throw new BusinessException(MapBridgeCode(exception.Code));
        }
        catch (HttpRequestException)
        {
            throw new BusinessException("social.advanced_unavailable");
        }
        catch (TaskCanceledException)
        {
            throw new BusinessException("social.advanced_unavailable");
        }
    }

    private static string MapBridgeCode(string code)
    {
        return code switch
        {
            "runtime_busy" => "social.advanced_runtime_busy",
            "viewer_not_active" => "social.advanced_viewer_not_active",
            "input_invalid" => "social.advanced_input_invalid",
            "bridge_unconfigured" => "social.advanced_unavailable",
            _ => "social.advanced_unavailable"
        };
    }
}
