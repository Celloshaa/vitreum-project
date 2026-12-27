using Volo.Abp;
using Vitreum.Identity;

namespace Vitreum.Social;

public interface IVitreumBrowserService
{
    Task<VitreumBrowserStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> CheckAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> StartAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> StartAsync(
        VitreumPrincipal principal,
        VitreumBrowserDeviceDescriptor? deviceDescriptor,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> StopAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserStatus> DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);
}

internal sealed class VitreumBrowserService(
    IAdvancedProfileService advancedProfiles,
    IVitreumBrowserBridge bridge) : IVitreumBrowserService
{
    public async Task<VitreumBrowserStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var context = await advancedProfiles.GetContextAsync(principal, cancellationToken);
        return ReadOnlyStatus(context.Status);
    }

    public async Task<VitreumBrowserStatus> CheckAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var context = await advancedProfiles.GetContextAsync(principal, cancellationToken);
        var target = ResolveTarget(principal, context);
        var sourceId = Guid.NewGuid().ToString("N");
        var status = await BridgeCallAsync(
            () => bridge.GetStatusAsync(
                target.ProfileId,
                target.Selected?.VerifiedInstagramUserId,
                sourceId,
                cancellationToken));
        var snapshot = await RecordNativeCheckAsync(
            principal,
            context,
            target,
            status,
            sourceId,
            cancellationToken);
        return PublicStatus(status, snapshot);
    }

    public Task<VitreumBrowserStatus> StartAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        return StartAsync(principal, null, cancellationToken);
    }

    public async Task<VitreumBrowserStatus> StartAsync(
        VitreumPrincipal principal,
        VitreumBrowserDeviceDescriptor? deviceDescriptor,
        CancellationToken cancellationToken = default)
    {
        VitreumBrowserDeviceDescriptorValidator.Validate(deviceDescriptor);
        var context = await advancedProfiles.GetContextAsync(principal, cancellationToken);
        var target = ResolveTarget(principal, context);
        var sourceId = Guid.NewGuid().ToString("N");
        var status = await BridgeCallAsync(
            () => bridge.StartAsync(
                target.ProfileId,
                ExpectedUsername(context, target),
                target.Selected?.VerifiedInstagramUserId,
                VitreumBrowserModes.MobileSecondLogin,
                deviceDescriptor,
                sourceId,
                cancellationToken));
        var snapshot = await RecordNativeCheckAsync(
            principal,
            context,
            target,
            status,
            sourceId,
            cancellationToken);
        return PublicStatus(status, snapshot);
    }

    public async Task<VitreumBrowserStatus> StopAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var context = await advancedProfiles.GetContextAsync(principal, cancellationToken);
        var target = ResolveTarget(principal, context);
        var status = await BridgeCallAsync(
            () => bridge.StopAsync(target.ProfileId, cancellationToken));
        return PublicStatus(status, context.Status);
    }

    public async Task<VitreumBrowserStatus> DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var context = await advancedProfiles.GetContextAsync(principal, cancellationToken);
        var target = ResolveTarget(principal, context);
        VitreumBrowserBridgeStatus? status = null;
        try
        {
            status = await BridgeCallAsync(
                () => bridge.StopAsync(target.ProfileId, cancellationToken));
        }
        catch (BusinessException)
        {
            // Deactivation is local metadata and must not be blocked by runtime availability.
        }

        var snapshot = await advancedProfiles.DeactivateAsync(principal, cancellationToken);
        return PublicStatus(
            status ?? new VitreumBrowserBridgeStatus(
                "closed",
                false,
                snapshot.HasProfile,
                snapshot.DisplayName),
            snapshot);
    }

    private async Task<AdvancedStatusSnapshot> RecordNativeCheckAsync(
        VitreumPrincipal principal,
        AdvancedBrowserContext context,
        BrowserProfileTarget target,
        VitreumBrowserBridgeStatus status,
        string sourceId,
        CancellationToken cancellationToken)
    {
        var nativeState = status.State switch
        {
            "authenticated" => "authenticated",
            "wrong_account" => "wrong_account",
            "challenge_required" => "challenge",
            "reauth_required" => "reauth_required",
            "expired" => "expired",
            "logged_out" => "logged_out",
            "temporary_unknown" or "unavailable" => "temporary_unknown",
            _ => null
        };
        if (nativeState is null)
        {
            return context.Status;
        }

        return await advancedProfiles.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                status.SourceId ?? sourceId,
                nativeState,
                nativeState,
                null,
                status.ProfileReference,
                status.VerifiedInstagramUserId,
                status.VerifiedUsername,
                context.SelectedProfile?.Id,
                target.Pending),
            cancellationToken);
    }

    private static BrowserProfileTarget ResolveTarget(
        VitreumPrincipal principal,
        AdvancedBrowserContext context)
    {
        var selected = context.SelectedProfile;
        if (selected is not null &&
            !AdvancedProfileService.IsMismatch(selected, context.Connection))
        {
            return new BrowserProfileTarget(
                CanonicalWireProfileId(principal.UserId, selected.VerifiedInstagramUserId),
                selected,
                Pending: false);
        }

        return new BrowserProfileTarget(
            PendingWireProfileId(principal.UserId),
            Selected: null,
            Pending: true);
    }

    private static string? ExpectedUsername(
        AdvancedBrowserContext context,
        BrowserProfileTarget target)
    {
        return target.Selected?.Username ??
               (context.Connection is { ProvedConnected: true } connection
                   ? connection.Username
                   : null);
    }

    private static string CanonicalWireProfileId(Guid userId, string verifiedInstagramUserId) =>
        $"{userId:N}.account_{verifiedInstagramUserId}";

    private static string PendingWireProfileId(Guid userId) =>
        $"{userId:N}.unverified";

    private static VitreumBrowserStatus PublicStatus(
        VitreumBrowserBridgeStatus status,
        AdvancedStatusSnapshot snapshot)
    {
        return new VitreumBrowserStatus(
            status.State,
            status.ViewerActive,
            status.ProfileStored,
            status.ProjectionPath,
            snapshot.State,
            snapshot.Message,
            snapshot.Active,
            snapshot.HasProfile,
            snapshot.DisplayName);
    }

    private static VitreumBrowserStatus ReadOnlyStatus(AdvancedStatusSnapshot snapshot)
    {
        return new VitreumBrowserStatus(
            "not_started",
            false,
            snapshot.HasProfile,
            null,
            snapshot.State,
            snapshot.Message,
            snapshot.Active,
            snapshot.HasProfile,
            snapshot.DisplayName);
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

    private sealed record BrowserProfileTarget(
        string ProfileId,
        AdvancedProfile? Selected,
        bool Pending);
}
