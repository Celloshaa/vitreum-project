using System.Text.Json;

namespace Vitreum.Social;

internal sealed record VitreumBrowserViewerState(
    bool Applied,
    bool Active,
    int ViewerCount,
    bool TimerActive,
    int Revision,
    string Epoch);

internal sealed class VitreumBrowserViewerManager
{
    private const string InstagramLoginUrl = "https://www.instagram.com/accounts/login/";

    private readonly object _gate = new();
    private readonly IVitreumBrowserRuntime _runtime;
    private readonly Func<IVitreumBrowserRuntime> _runtimeFactory;
    private readonly Func<IVitreumBrowserRoute> _routeFactory;
    private readonly Func<int, IVitreumBrowserCdpViewer> _cdpFactory;
    private readonly IVitreumBrowserProjectionGateway? _projectionGateway;
    private readonly TimeSpan _idleTimeout;
    private readonly IVitreumBrowserClock _clock;
    private readonly IVitreumBrowserGraceScheduler _graceScheduler;
    private readonly IVitreumBrowserEventSink _eventSink;
    private readonly Dictionary<string, SemaphoreSlim> _profileLocks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ActiveViewer> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VitreumBrowserBridgeStatus> _terminal = new(StringComparer.Ordinal);

    internal VitreumBrowserViewerManager(
        Func<IVitreumBrowserRoute> routeFactory,
        IVitreumBrowserRuntime? runtime = null,
        Func<IVitreumBrowserRuntime>? runtimeFactory = null,
        Func<int, IVitreumBrowserCdpViewer>? cdpFactory = null,
        IVitreumBrowserProjectionGateway? projectionGateway = null,
        TimeSpan? idleTimeout = null,
        IVitreumBrowserClock? clock = null,
        IVitreumBrowserGraceScheduler? graceScheduler = null,
        IVitreumBrowserEventSink? eventSink = null)
    {
        ArgumentNullException.ThrowIfNull(routeFactory);
        if (idleTimeout is not null && idleTimeout.Value <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(idleTimeout), "idle_timeout_seconds must be positive");
        }

        if (runtimeFactory is null)
        {
            if (runtime is null)
            {
                throw new InvalidOperationException("runtime or runtime_factory is required");
            }

            runtimeFactory = () => runtime;
        }

        if (runtime is null)
        {
            runtime = runtimeFactory();
        }

        _runtime = runtime;
        _runtimeFactory = runtimeFactory;
        _routeFactory = routeFactory;
        _cdpFactory = cdpFactory ?? (port => new VitreumBrowserCdpViewer(port));
        _projectionGateway = projectionGateway;
        _idleTimeout = idleTimeout ?? TimeSpan.FromSeconds(300);
        _clock = clock ?? new SystemVitreumBrowserClock();
        _graceScheduler = graceScheduler ?? new SystemVitreumBrowserGraceScheduler();
        _eventSink = eventSink ?? new ConsoleVitreumBrowserEventSink();
    }

    internal async Task<VitreumBrowserBridgeStatus> StartAsync(
        string profileId,
        string? expectedUsername = null,
        string? expectedPlatformUserId = null,
        JsonElement? mode = null,
        JsonElement? deviceDescriptor = null,
        string? sourceId = null,
        CancellationToken cancellationToken = default)
    {
        string launchMode;
        try
        {
            launchMode = VitreumBrowserDeviceProfiles.ValidateLaunchMode(mode);
        }
        catch (VitreumBrowserDeviceProfileException exception)
        {
            throw new VitreumBrowserViewerException(
                "mode_invalid",
                "A valid browser launch mode is required",
                400,
                exception);
        }

        var safeProfileId = (profileId ?? string.Empty).Trim();
        var safeUsername = NullIfEmpty(expectedUsername?.Trim());
        var safePlatformUserId = NullIfEmpty(expectedPlatformUserId?.Trim());
        var safeSourceId = (sourceId ?? string.Empty).Trim();
        if (safeProfileId.Length == 0)
        {
            throw new VitreumBrowserViewerException("start_invalid", "Profile is required", 400);
        }

        var started = _clock.MonotonicSeconds;
        var correlationId = NewCorrelationId();
        var profileLock = await AcquireProfileLockAsync(safeProfileId, cancellationToken).ConfigureAwait(false);
        try
        {
            ActiveViewer? active;
            lock (_gate)
            {
                active = _sessions.GetValueOrDefault(safeProfileId);
            }

            if (active is not null)
            {
                if (!string.Equals(active.Mode, launchMode, StringComparison.Ordinal))
                {
                    throw new VitreumBrowserViewerException(
                        "mode_conflict",
                        "Stop the current browser session before switching launch modes",
                        409);
                }

                correlationId = string.IsNullOrEmpty(active.CorrelationId) ? correlationId : active.CorrelationId;
                if (safeSourceId.Length > 0)
                {
                    active.SourceId = safeSourceId;
                }

                Log("browser.activation.reused", correlationId, ("profileId", safeProfileId));
                if (!ActiveIdentityMatches(active, safeUsername, safePlatformUserId))
                {
                    active.VerifiedUsername = null;
                    active.VerifiedInstagramUserId = null;
                    try
                    {
                        await active.Cdp.ClearInstagramAuthAsync(cancellationToken: cancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                    }

                    return await FinishAsync(active, "wrong_account", cancellationToken).ConfigureAwait(false);
                }

                if (active.ViewerCount == 0)
                {
                    StartGraceTimer(active);
                }

                return await InspectAsync(active, cancellationToken).ConfigureAwait(false);
            }

            Log("browser.activation.start", correlationId, ("profileId", safeProfileId));
            VitreumBrowserDeviceProfile? transientProfile = null;
            if (string.Equals(launchMode, VitreumBrowserModes.MobileSecondLogin, StringComparison.Ordinal))
            {
                string derivation;
                try
                {
                    var normalized = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(deviceDescriptor);
                    transientProfile = normalized.Profile;
                    derivation = normalized.Derivation;
                }
                catch (VitreumBrowserDeviceProfileException exception)
                {
                    throw new VitreumBrowserViewerException(
                        "device_descriptor_invalid",
                        "Browser device details are invalid",
                        400,
                        exception);
                }

                Log(
                    "browser.device_profile.derived",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("derivation", derivation));
            }
            else if (!IsNullOrEmptyDescriptor(deviceDescriptor))
            {
                throw new VitreumBrowserViewerException(
                    "device_descriptor_invalid",
                    "Browser device details are not accepted for desktop mode",
                    400);
            }

            lock (_gate)
            {
                _terminal.Remove(safeProfileId);
            }

            IVitreumBrowserRoute? route = null;
            IVitreumBrowserRuntime? runtime = null;
            IVitreumBrowserCdpViewer? cdp = null;
            var projectionPath = string.Empty;
            var stage = "runtime_start";
            var stageStarted = started;
            try
            {
                route = _routeFactory();
                runtime = _runtimeFactory();
                var state = await runtime.Session.ActivateAsync(
                    safeProfileId,
                    route: route,
                    startUrl: "about:blank",
                    cancellationToken).ConfigureAwait(false);
                Log(
                    "browser.runtime.ready",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("durationMs", ElapsedMs(stageStarted)));
                stage = "browser_readiness";
                stageStarted = _clock.MonotonicSeconds;
                cdp = _cdpFactory(state.Browser.DebuggingPort);
                await cdp.WaitReadyAsync(cancellationToken).ConfigureAwait(false);
                Log(
                    "browser.readiness.ready",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("durationMs", ElapsedMs(stageStarted)));
                stage = "target_discovery";
                stageStarted = _clock.MonotonicSeconds;
                var targetId = await cdp.TargetIdAsync(cancellationToken).ConfigureAwait(false);
                Log(
                    "browser.target.discovered",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("durationMs", ElapsedMs(stageStarted)));
                stage = "projection_start";
                stageStarted = _clock.MonotonicSeconds;
                if (_projectionGateway is null)
                {
                    throw new VitreumBrowserViewerException(
                        "projection_unconfigured",
                        "The Instagram projection is not configured",
                        503);
                }

                projectionPath = await _projectionGateway.StartAsync(
                    state.Browser.DebuggingPort,
                    targetId,
                    safeProfileId,
                    launchMode,
                    transientProfile,
                    correlationId,
                    cancellationToken).ConfigureAwait(false);
                Log(
                    "browser.projection.started",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("durationMs", ElapsedMs(stageStarted)));
                stage = "navigation";
                stageStarted = _clock.MonotonicSeconds;
                await _projectionGateway.NavigateAsync(projectionPath, InstagramLoginUrl, cancellationToken)
                    .ConfigureAwait(false);
                await cdp.AwaitLoginSurfaceAsync(cancellationToken).ConfigureAwait(false);
                bool loginFormVisible;
                try
                {
                    loginFormVisible = await cdp.VisibleLoginFormAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (VitreumBrowserViewerException)
                {
                    loginFormVisible = false;
                }

                Log(
                    "browser.navigation.completed",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("destination", "instagram_login"),
                    ("loginFormVisible", loginFormVisible),
                    ("durationMs", ElapsedMs(stageStarted)));
            }
            catch (Exception exception)
            {
                Log(
                    "browser.activation.failed",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("stage", stage),
                    ("reason", ErrorReason(exception)),
                    ("durationMs", ElapsedMs(started)));
                if (projectionPath.Length > 0 && _projectionGateway is not null)
                {
                    try
                    {
                        await _projectionGateway.StopAsync(projectionPath, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                    }
                }

                if (runtime is not null)
                {
                    try
                    {
                        await runtime.StopAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                    }
                }
                else if (route is not null)
                {
                    try
                    {
                        route.Stop();
                    }
                    catch (Exception)
                    {
                    }
                }

                if (cdp is not null)
                {
                    await CloseCdpAsync(cdp).ConfigureAwait(false);
                }

                throw;
            }

            active = new ActiveViewer(
                safeProfileId,
                safeUsername,
                safePlatformUserId,
                cdp!,
                projectionPath,
                runtime!,
                route!,
                correlationId,
                safeSourceId,
                started,
                launchMode,
                transientProfile);
            lock (_gate)
            {
                _sessions[safeProfileId] = active;
            }

            StartGraceTimer(active);
            stage = "inspect";
            stageStarted = _clock.MonotonicSeconds;
            VitreumBrowserBridgeStatus payload;
            try
            {
                payload = await InspectAsync(active, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Log(
                    "browser.activation.failed",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("stage", stage),
                    ("reason", ErrorReason(exception)),
                    ("durationMs", ElapsedMs(started)));
                throw;
            }

            Log(
                "browser.activation.completed",
                correlationId,
                ("profileId", safeProfileId),
                ("state", payload.State),
                ("viewerActive", payload.ViewerActive),
                ("inspectDurationMs", ElapsedMs(stageStarted)),
                ("durationMs", ElapsedMs(started)));
            return payload;
        }
        finally
        {
            profileLock.Release();
        }
    }

    internal async Task<VitreumBrowserBridgeStatus> StatusAsync(
        string profileId,
        string? expectedPlatformUserId = null,
        string? sourceId = null,
        CancellationToken cancellationToken = default)
    {
        var safeProfileId = (profileId ?? string.Empty).Trim();
        var safePlatformUserId = NullIfEmpty(expectedPlatformUserId?.Trim());
        var safeSourceId = (sourceId ?? string.Empty).Trim();
        if (safeProfileId.Length == 0)
        {
            throw new VitreumBrowserViewerException("status_invalid", "Profile is required", 400);
        }

        var profileLock = await AcquireProfileLockAsync(safeProfileId, cancellationToken).ConfigureAwait(false);
        try
        {
            return await StatusLockedAsync(safeProfileId, safePlatformUserId, safeSourceId, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            profileLock.Release();
        }
    }

    internal async Task<VitreumBrowserViewerState> SetViewerStateAsync(
        string profileId,
        int viewerCount,
        int revision,
        string? epoch,
        string? projectionPath,
        CancellationToken cancellationToken = default)
    {
        var safeProfileId = (profileId ?? string.Empty).Trim();
        if (safeProfileId.Length == 0)
        {
            throw new VitreumBrowserViewerException("viewer_state_invalid", "Profile is required", 400);
        }

        if (viewerCount < 0)
        {
            throw new VitreumBrowserViewerException(
                "viewer_state_invalid",
                "Viewer count must be a non-negative integer",
                400);
        }

        if (revision < 1)
        {
            throw new VitreumBrowserViewerException(
                "viewer_state_invalid",
                "Revision must be a positive integer",
                400);
        }

        if (!IsValidEpoch(epoch))
        {
            throw new VitreumBrowserViewerException("viewer_state_invalid", "Epoch is invalid", 400);
        }

        if (string.IsNullOrEmpty(projectionPath) ||
            !projectionPath.StartsWith("/vitreum-browser-projection/", StringComparison.Ordinal) ||
            projectionPath.Length > 256)
        {
            throw new VitreumBrowserViewerException("viewer_state_invalid", "Projection path is invalid", 400);
        }

        var acceptedEpoch = epoch!;
        var profileLock = await AcquireProfileLockAsync(safeProfileId, cancellationToken).ConfigureAwait(false);
        try
        {
            ActiveViewer? active;
            lock (_gate)
            {
                active = _sessions.GetValueOrDefault(safeProfileId);
            }

            if (active is null)
            {
                return new VitreumBrowserViewerState(
                    Applied: true,
                    Active: false,
                    ViewerCount: viewerCount,
                    TimerActive: false,
                    Revision: revision,
                    Epoch: acceptedEpoch);
            }

            if (!string.Equals(active.ProjectionPath, projectionPath, StringComparison.Ordinal))
            {
                throw new VitreumBrowserViewerException(
                    "stale_projection_state",
                    "Viewer state targets a different projection",
                    409);
            }

            lock (_gate)
            {
                if (active.PresenceEpoch is null)
                {
                    active.PresenceEpoch = acceptedEpoch;
                    active.PresenceRevision = 0;
                }

                if (!string.Equals(active.PresenceEpoch, acceptedEpoch, StringComparison.Ordinal))
                {
                    throw new VitreumBrowserViewerException(
                        "stale_viewer_state",
                        "Viewer state epoch is stale",
                        409);
                }

                if (revision < active.PresenceRevision)
                {
                    throw new VitreumBrowserViewerException(
                        "stale_viewer_state",
                        "Viewer state revision is stale",
                        409);
                }

                if (revision == active.PresenceRevision)
                {
                    if (active.ViewerCount != viewerCount)
                    {
                        throw new VitreumBrowserViewerException(
                            "conflicting_viewer_state",
                            "Viewer state revision conflicts with the acknowledged state",
                            409);
                    }

                    return new VitreumBrowserViewerState(
                        Applied: true,
                        Active: true,
                        ViewerCount: active.ViewerCount,
                        TimerActive: active.GraceTimer is not null,
                        Revision: revision,
                        Epoch: active.PresenceEpoch!);
                }

                active.PresenceRevision = revision;
                active.ViewerCount = viewerCount;
            }

            if (viewerCount > 0)
            {
                CancelGraceTimer(active);
            }
            else
            {
                StartGraceTimer(active);
            }

            bool timerActive;
            int resolvedCount;
            lock (_gate)
            {
                timerActive = active.GraceTimer is not null;
                resolvedCount = active.ViewerCount;
            }

            Log(
                "browser.viewer.state_applied",
                active.CorrelationId,
                ("profileId", safeProfileId),
                ("viewerCount", resolvedCount),
                ("revision", revision),
                ("timerActive", timerActive));
            return new VitreumBrowserViewerState(
                Applied: true,
                Active: true,
                ViewerCount: resolvedCount,
                TimerActive: timerActive,
                Revision: revision,
                Epoch: acceptedEpoch);
        }
        finally
        {
            profileLock.Release();
        }
    }

    internal async Task<VitreumBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        var safeProfileId = (profileId ?? string.Empty).Trim();
        var correlationId = NewCorrelationId();
        var profileLock = await AcquireProfileLockAsync(safeProfileId, cancellationToken).ConfigureAwait(false);
        try
        {
            ActiveViewer? active;
            lock (_gate)
            {
                active = _sessions.GetValueOrDefault(safeProfileId);
            }

            if (active is null)
            {
                Log("browser.stop.noop", correlationId, ("profileId", safeProfileId));
                VitreumBrowserBridgeStatus? terminal;
                lock (_gate)
                {
                    terminal = _terminal.GetValueOrDefault(safeProfileId);
                }

                if (terminal is not null &&
                    !string.Equals(terminal.State, "authenticated", StringComparison.Ordinal))
                {
                    return terminal;
                }

                return StatusPayload(
                    safeProfileId,
                    expectedUsername: null,
                    state: "closed",
                    viewerActive: false,
                    profileReference: ProfileReference(safeProfileId));
            }

            correlationId = string.IsNullOrEmpty(active.CorrelationId) ? correlationId : active.CorrelationId;
            Log("browser.stop.start", correlationId, ("profileId", safeProfileId));
            if (!string.IsNullOrEmpty(active.VerifiedUsername))
            {
                if (await active.Cdp.HasInstagramSessionCookieAsync(cancellationToken).ConfigureAwait(false))
                {
                    return await FinishAsync(active, "authenticated", cancellationToken).ConfigureAwait(false);
                }

                active.VerifiedUsername = null;
            }

            return await FinishAsync(active, "closed", cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            profileLock.Release();
        }
    }

    internal async Task<VitreumBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        var safeProfileId = (profileId ?? string.Empty).Trim();
        var safePlatformUserId = (expectedPlatformUserId ?? string.Empty).Trim();
        if (safeProfileId.Length == 0 || safePlatformUserId.Length == 0)
        {
            throw new VitreumBrowserViewerException(
                "disconnect_invalid",
                "Profile and expected platform user ID are required",
                400);
        }

        var profileLock = await AcquireProfileLockAsync(safeProfileId, cancellationToken).ConfigureAwait(false);
        try
        {
            ActiveViewer? active;
            lock (_gate)
            {
                active = _sessions.GetValueOrDefault(safeProfileId);
            }

            if (active is not null)
            {
                var correlationId = string.IsNullOrEmpty(active.CorrelationId)
                    ? NewCorrelationId()
                    : active.CorrelationId;
                if (!ActiveIdentityMatches(active, expectedUsername: null, safePlatformUserId))
                {
                    Log(
                        "browser.deactivation.failed",
                        correlationId,
                        ("profileId", safeProfileId),
                        ("stage", "validate"),
                        ("reason", "wrong_account"));
                    throw new VitreumBrowserViewerException(
                        "wrong_account",
                        "The active browser profile belongs to a different Instagram account",
                        409);
                }

                Log("browser.deactivation.start", correlationId, ("profileId", safeProfileId));
                var payload = await FinishAsync(active, "closed", cancellationToken).ConfigureAwait(false);
                Log(
                    "browser.profile.preserved",
                    correlationId,
                    ("profileId", safeProfileId),
                    ("profileStored", ProfileStored(safeProfileId)));
                return payload;
            }

            var noopCorrelationId = NewCorrelationId();
            Log(
                "browser.deactivation.noop",
                noopCorrelationId,
                ("profileId", safeProfileId),
                ("reason", "no_active_viewer"));
            return StatusPayload(
                safeProfileId,
                expectedUsername: null,
                state: "closed",
                viewerActive: false,
                profileReference: ProfileReference(safeProfileId));
        }
        finally
        {
            profileLock.Release();
        }
    }

    internal async Task ShutdownAsync()
    {
        List<ActiveViewer> activeList;
        lock (_gate)
        {
            activeList = [.. _sessions.Values];
        }

        foreach (var active in activeList)
        {
            var profileLock = await AcquireProfileLockAsync(active.ProfileId, CancellationToken.None)
                .ConfigureAwait(false);
            try
            {
                ActiveViewer? current;
                lock (_gate)
                {
                    current = _sessions.GetValueOrDefault(active.ProfileId);
                }

                if (!ReferenceEquals(current, active))
                {
                    continue;
                }

                try
                {
                    if (!string.IsNullOrEmpty(active.VerifiedUsername) &&
                        await active.Cdp.HasInstagramSessionCookieAsync().ConfigureAwait(false))
                    {
                        await FinishAsync(active, "authenticated", CancellationToken.None).ConfigureAwait(false);
                    }
                    else
                    {
                        await FinishAsync(active, "closed", CancellationToken.None).ConfigureAwait(false);
                    }
                }
                catch (Exception exception)
                {
                    Log(
                        "browser.shutdown.failed",
                        active.CorrelationId,
                        ("profileId", active.ProfileId),
                        ("reason", ErrorReason(exception)));
                    lock (_gate)
                    {
                        _terminal.Remove(active.ProfileId);
                    }
                }
            }
            finally
            {
                profileLock.Release();
            }
        }

        var live = false;
        try
        {
            live = await _runtime.Session.GetStateAsync().ConfigureAwait(false) is not null;
        }
        catch (Exception)
        {
            live = false;
        }

        if (live)
        {
            try
            {
                await _runtime.StopAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Log(
                    "browser.shutdown.runtime_stop_failed",
                    NewCorrelationId(),
                    ("reason", ErrorReason(exception)));
                return;
            }

            Log("browser.shutdown.runtime_stopped", NewCorrelationId());
        }
    }

    private async Task<VitreumBrowserBridgeStatus> StatusLockedAsync(
        string profileId,
        string? expectedPlatformUserId,
        string sourceId,
        CancellationToken cancellationToken)
    {
        ActiveViewer? active;
        lock (_gate)
        {
            active = _sessions.GetValueOrDefault(profileId);
        }

        if (active is not null)
        {
            if (!ActiveIdentityMatches(active, expectedUsername: null, expectedPlatformUserId))
            {
                active.VerifiedUsername = null;
                active.VerifiedInstagramUserId = null;
                try
                {
                    await active.Cdp.ClearInstagramAuthAsync(cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (Exception)
                {
                }

                return await FinishAsync(active, "wrong_account", cancellationToken).ConfigureAwait(false);
            }

            if (sourceId.Length > 0)
            {
                active.SourceId = sourceId;
            }

            if (active.ViewerCount == 0)
            {
                StartGraceTimer(active);
            }

            return await InspectAsync(active, cancellationToken).ConfigureAwait(false);
        }

        VitreumBrowserBridgeStatus? terminal;
        lock (_gate)
        {
            terminal = _terminal.GetValueOrDefault(profileId);
        }

        if (terminal is not null)
        {
            if (!string.Equals(terminal.State, "authenticated", StringComparison.Ordinal))
            {
                return terminal;
            }

            if (expectedPlatformUserId is not null)
            {
                if (string.Equals(
                        terminal.VerifiedInstagramUserId,
                        expectedPlatformUserId,
                        StringComparison.Ordinal))
                {
                    return sourceId.Length > 0 ? terminal with { SourceId = sourceId } : terminal;
                }
            }
            else if (!profileId.EndsWith(".unverified", StringComparison.OrdinalIgnoreCase))
            {
                return terminal;
            }

            lock (_gate)
            {
                if (ReferenceEquals(_terminal.GetValueOrDefault(profileId), terminal))
                {
                    _terminal.Remove(profileId);
                }
            }
        }

        return StatusPayload(
            profileId,
            expectedUsername: null,
            state: "not_started",
            viewerActive: false,
            profileReference: ProfileReference(profileId));
    }

    private async Task<VitreumBrowserBridgeStatus> InspectAsync(
        ActiveViewer active,
        CancellationToken cancellationToken)
    {
        VitreumBrowserSessionState? browserState;
        try
        {
            browserState = await active.Runtime.Session.GetStateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await FinishAsync(active, "unavailable", cancellationToken).ConfigureAwait(false);
            throw new VitreumBrowserViewerException(
                "runtime_unavailable",
                "Browser runtime is unavailable",
                503,
                exception);
        }

        if (browserState is null)
        {
            return await FinishAsync(active, "closed", cancellationToken).ConfigureAwait(false);
        }

        var url = await active.Cdp.CurrentUrlAsync(cancellationToken).ConfigureAwait(false);
        var instagramIndex = url.IndexOf("instagram.com", StringComparison.Ordinal);
        var path = instagramIndex >= 0 ? url[(instagramIndex + "instagram.com".Length)..] : url;
        var hasSession = await active.Cdp.HasInstagramSessionCookieAsync(cancellationToken).ConfigureAwait(false);
        var visibleChallenge = await active.Cdp.VisibleChallengeAsync(cancellationToken).ConfigureAwait(false);
        if (path.Contains("/challenge/", StringComparison.Ordinal) ||
            path.Contains("/checkpoint/", StringComparison.Ordinal) ||
            path.Contains("/two_factor", StringComparison.Ordinal) ||
            visibleChallenge)
        {
            RecordState(active, "challenge_required");
            return StatusPayload(
                active.ProfileId,
                active.ExpectedUsername,
                "challenge_required",
                viewerActive: true,
                projectionPath: active.ProjectionPath);
        }

        var observedIdentity = await active.Cdp.AuthenticatedIdentityAsync(cancellationToken).ConfigureAwait(false);
        if (hasSession && observedIdentity is not null)
        {
            var observedInstagramUserId = observedIdentity.InstagramUserId.Trim();
            var observedUsername = observedIdentity.Username.Trim();
            if (observedInstagramUserId.Length == 0 || observedUsername.Length == 0)
            {
                return StatusPayload(
                    active.ProfileId,
                    active.ExpectedUsername,
                    "viewer_active",
                    viewerActive: true,
                    projectionPath: active.ProjectionPath,
                    sourceId: NullIfEmpty(active.SourceId));
            }

            if (!ObservedIdentityMatches(active, observedUsername, observedInstagramUserId))
            {
                active.VerifiedUsername = null;
                active.VerifiedInstagramUserId = null;
                try
                {
                    await active.Cdp.ClearInstagramAuthAsync(cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (Exception)
                {
                }

                return await FinishAsync(active, "wrong_account", cancellationToken).ConfigureAwait(false);
            }

            active.VerifiedUsername = observedUsername;
            active.VerifiedInstagramUserId = observedInstagramUserId;
            active.ProfileReference = ProfileReference(active.ProfileId, active.Runtime);
            return await FinishAsync(active, "authenticated", cancellationToken).ConfigureAwait(false);
        }

        if (await active.Cdp.VisibleLoginFormAsync(cancellationToken).ConfigureAwait(false) && !hasSession)
        {
            RecordState(active, "reauth_required");
            return StatusPayload(
                active.ProfileId,
                active.ExpectedUsername,
                "reauth_required",
                viewerActive: true,
                projectionPath: active.ProjectionPath,
                sourceId: NullIfEmpty(active.SourceId));
        }

        RecordState(active, "viewer_active");
        return StatusPayload(
            active.ProfileId,
            active.ExpectedUsername,
            "viewer_active",
            viewerActive: true,
            projectionPath: active.ProjectionPath,
            sourceId: NullIfEmpty(active.SourceId));
    }

    private async Task<VitreumBrowserBridgeStatus> FinishAsync(
        ActiveViewer active,
        string state,
        CancellationToken cancellationToken)
    {
        CancelGraceTimer(active);
        var finishStarted = _clock.MonotonicSeconds;
        lock (_gate)
        {
            if (ReferenceEquals(_sessions.GetValueOrDefault(active.ProfileId), active))
            {
                _sessions.Remove(active.ProfileId);
            }
        }

        active.DeviceProfile = null;
        Log("browser.session.closing", active.CorrelationId, ("profileId", active.ProfileId), ("state", state));
        if (_projectionGateway is not null)
        {
            var projectionStarted = _clock.MonotonicSeconds;
            try
            {
                await _projectionGateway.StopAsync(active.ProjectionPath, cancellationToken).ConfigureAwait(false);
                Log(
                    "browser.projection.stopped",
                    active.CorrelationId,
                    ("profileId", active.ProfileId),
                    ("durationMs", ElapsedMs(projectionStarted)));
            }
            catch (Exception exception)
            {
                Log(
                    "browser.projection.stop_failed",
                    active.CorrelationId,
                    ("profileId", active.ProfileId),
                    ("reason", ErrorReason(exception)),
                    ("durationMs", ElapsedMs(projectionStarted)));
            }
        }

        var runtimeStarted = _clock.MonotonicSeconds;
        try
        {
            await active.Runtime.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Log(
                "browser.runtime.stop_failed",
                active.CorrelationId,
                ("profileId", active.ProfileId),
                ("reason", ErrorReason(exception)),
                ("durationMs", ElapsedMs(runtimeStarted)),
                ("totalDurationMs", ElapsedMs(finishStarted)));
            await CloseCdpAsync(active.Cdp).ConfigureAwait(false);
            lock (_gate)
            {
                _terminal.Remove(active.ProfileId);
            }

            throw new VitreumBrowserViewerException(
                "profile_state_unavailable",
                "Browser profile state could not be stored. Please try again.",
                503,
                exception);
        }

        await CloseCdpAsync(active.Cdp).ConfigureAwait(false);
        Log(
            "browser.runtime.stopped",
            active.CorrelationId,
            ("profileId", active.ProfileId),
            ("durationMs", ElapsedMs(runtimeStarted)));
        var profileReference = active.ProfileReference;
        if (string.Equals(state, "authenticated", StringComparison.Ordinal))
        {
            var verifiedInstagramUserId = active.VerifiedInstagramUserId;
            var verifiedUsername = active.VerifiedUsername;
            if (string.IsNullOrEmpty(verifiedInstagramUserId) ||
                string.IsNullOrEmpty(verifiedUsername))
            {
                Log(
                    "browser.identity.missing",
                    active.CorrelationId,
                    ("profileId", active.ProfileId),
                    ("durationMs", ElapsedMs(finishStarted)));
                lock (_gate)
                {
                    _terminal.Remove(active.ProfileId);
                }

                throw new VitreumBrowserViewerException(
                    "identity_unverified",
                    "Verified Instagram identity is unavailable",
                    503);
            }

            try
            {
                profileReference = active.Runtime.Controller.PromotePendingProfile(
                    active.ProfileId,
                    verifiedInstagramUserId);
            }
            catch (Exception exception)
            {
                Log(
                    "browser.profile.promotion_failed",
                    active.CorrelationId,
                    ("profileId", active.ProfileId),
                    ("reason", ErrorReason(exception)),
                    ("durationMs", ElapsedMs(finishStarted)));
                lock (_gate)
                {
                    _terminal.Remove(active.ProfileId);
                }

                throw new VitreumBrowserViewerException(
                    "profile_state_unavailable",
                    "Browser profile state could not be stored. Please try again.",
                    503,
                    exception);
            }

            Log(
                "browser.profile.promoted",
                active.CorrelationId,
                ("profileId", active.ProfileId),
                ("durationMs", ElapsedMs(finishStarted)));
        }

        var authenticated = string.Equals(state, "authenticated", StringComparison.Ordinal);
        var payload = StatusPayload(
            active.ProfileId,
            active.ExpectedUsername,
            state,
            viewerActive: false,
            verifiedInstagramUserId: authenticated ? active.VerifiedInstagramUserId : null,
            verifiedUsername: authenticated ? active.VerifiedUsername : null,
            profileReference: authenticated ? profileReference : null,
            sourceId: NullIfEmpty(active.SourceId));
        Log(
            "browser.session.closed",
            active.CorrelationId,
            ("profileId", active.ProfileId),
            ("state", state),
            ("profileStored", payload.ProfileStored),
            ("durationMs", ElapsedMs(finishStarted)),
            ("totalDurationMs", ElapsedMs(active.StartedMonotonic)));
        lock (_gate)
        {
            _terminal[active.ProfileId] = payload;
            if (authenticated &&
                !string.IsNullOrEmpty(profileReference) &&
                profileReference.Contains('/'))
            {
                var canonicalProfileId = ReplaceFirst(profileReference, '/', '.');
                if (!string.Equals(canonicalProfileId, active.ProfileId, StringComparison.Ordinal))
                {
                    _terminal[canonicalProfileId] = payload;
                }
            }
        }

        return payload;
    }

    private void StartGraceTimer(ActiveViewer active)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_sessions.GetValueOrDefault(active.ProfileId), active))
            {
                return;
            }

            if (active.ViewerCount > 0)
            {
                return;
            }

            if (active.GraceTimer is not null)
            {
                return;
            }

            IVitreumBrowserGraceTimer? timer = null;
            timer = _graceScheduler.Start(_idleTimeout, async () =>
            {
                var profileLock = await AcquireProfileLockAsync(active.ProfileId, CancellationToken.None)
                    .ConfigureAwait(false);
                try
                {
                    lock (_gate)
                    {
                        var current = _sessions.GetValueOrDefault(active.ProfileId);
                        if (!ReferenceEquals(current, active) ||
                            timer is null ||
                            !ReferenceEquals(active.GraceTimer, timer))
                        {
                            return;
                        }

                        active.GraceTimer = null;
                    }

                    Log(
                        "browser.viewer.idle_timeout.expired",
                        active.CorrelationId,
                        ("profileId", active.ProfileId));
                    try
                    {
                        await FinishAsync(active, "closed", CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (Exception exception)
                    {
                        Log(
                            "browser.viewer.idle_timeout.failed",
                            active.CorrelationId,
                            ("profileId", active.ProfileId),
                            ("reason", ErrorReason(exception)));
                    }
                }
                finally
                {
                    profileLock.Release();
                }
            });
            active.GraceTimer = timer;
        }
    }

    private void CancelGraceTimer(ActiveViewer active)
    {
        IVitreumBrowserGraceTimer? timer;
        lock (_gate)
        {
            timer = active.GraceTimer;
            active.GraceTimer = null;
        }

        timer?.Cancel();
    }

    private async Task<SemaphoreSlim> AcquireProfileLockAsync(string profileId, CancellationToken cancellationToken)
    {
        var profileLock = ProfileLock(profileId);
        await profileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        return profileLock;
    }

    private SemaphoreSlim ProfileLock(string profileId)
    {
        lock (_gate)
        {
            if (!_profileLocks.TryGetValue(profileId, out var profileLock))
            {
                profileLock = new SemaphoreSlim(1, 1);
                _profileLocks[profileId] = profileLock;
            }

            return profileLock;
        }
    }

    private void RecordState(ActiveViewer active, string state)
    {
        if (string.Equals(active.LastObservedState, state, StringComparison.Ordinal))
        {
            return;
        }

        active.LastObservedState = state;
        Log(
            "browser.viewer.state",
            active.CorrelationId,
            ("profileId", active.ProfileId),
            ("state", state),
            ("sinceStartMs", ElapsedMs(active.StartedMonotonic)));
    }

    private bool ProfileStored(string profileId)
    {
        try
        {
            return _runtime.Controller.ProfileExists(profileId);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private string? ProfileReference(string profileId, IVitreumBrowserRuntime? runtime = null)
    {
        try
        {
            var value = (runtime ?? _runtime).Controller.ProfileReference(profileId);
            return NullIfEmpty(value?.Trim());
        }
        catch (Exception)
        {
            return null;
        }
    }

    private VitreumBrowserBridgeStatus StatusPayload(
        string profileId,
        string? expectedUsername,
        string state,
        bool viewerActive,
        string? projectionPath = null,
        string? verifiedInstagramUserId = null,
        string? verifiedUsername = null,
        string? profileReference = null,
        string? sourceId = null)
    {
        var stored = ProfileStored(profileId);
        if (!stored && !string.IsNullOrEmpty(profileReference))
        {
            stored = ProfileStored(ReplaceFirst(profileReference, '/', '.'));
        }

        return new VitreumBrowserBridgeStatus(
            State: state,
            ViewerActive: viewerActive,
            ProfileStored: stored,
            ExpectedUsername: expectedUsername,
            ProjectionPath: viewerActive ? projectionPath : null,
            VerifiedInstagramUserId: verifiedInstagramUserId,
            VerifiedUsername: verifiedUsername,
            ProfileReference: profileReference,
            SourceId: sourceId);
    }

    private static bool ActiveIdentityMatches(
        ActiveViewer active,
        string? expectedUsername,
        string? expectedPlatformUserId)
    {
        if (!string.IsNullOrEmpty(expectedPlatformUserId))
        {
            if (!string.IsNullOrEmpty(active.ExpectedPlatformUserId))
            {
                return string.Equals(active.ExpectedPlatformUserId, expectedPlatformUserId, StringComparison.Ordinal);
            }

            return string.Equals(
                active.VerifiedInstagramUserId,
                expectedPlatformUserId,
                StringComparison.Ordinal);
        }

        if (!string.IsNullOrEmpty(expectedUsername) && !string.IsNullOrEmpty(active.ExpectedUsername))
        {
            return string.Equals(
                NormalizedUsername(expectedUsername),
                NormalizedUsername(active.ExpectedUsername),
                StringComparison.Ordinal);
        }

        return true;
    }

    private static bool ObservedIdentityMatches(
        ActiveViewer active,
        string observedUsername,
        string observedInstagramUserId)
    {
        if (!string.IsNullOrEmpty(active.ExpectedPlatformUserId))
        {
            return string.Equals(
                observedInstagramUserId,
                active.ExpectedPlatformUserId,
                StringComparison.Ordinal);
        }

        if (!string.IsNullOrEmpty(active.ExpectedUsername))
        {
            return string.Equals(
                NormalizedUsername(observedUsername),
                NormalizedUsername(active.ExpectedUsername),
                StringComparison.Ordinal);
        }

        return true;
    }

    private static string NormalizedUsername(string value)
    {
        return value.Trim().TrimStart('@').ToLowerInvariant();
    }

    private static bool IsNullOrEmptyDescriptor(JsonElement? value)
    {
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        return value.Value.ValueKind == JsonValueKind.Object && !value.Value.EnumerateObject().Any();
    }

    private static bool IsValidEpoch(string? epoch)
    {
        if (epoch is null || epoch.Length is < 16 or > 64)
        {
            return false;
        }

        foreach (var character in epoch)
        {
            if (!((character >= '0' && character <= '9') || (character >= 'a' && character <= 'f')))
            {
                return false;
            }
        }

        return true;
    }

    private static string ReplaceFirst(string value, char oldValue, char newValue)
    {
        var index = value.IndexOf(oldValue);
        return index < 0
            ? value
            : string.Concat(value.AsSpan(0, index), newValue.ToString(), value.AsSpan(index + 1));
    }

    private static string? NullIfEmpty(string? value)
    {
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static string NewCorrelationId()
    {
        return Guid.NewGuid().ToString("N");
    }

    private static string ErrorReason(Exception exception)
    {
        if (exception is VitreumBrowserViewerException viewerException)
        {
            return viewerException.Code;
        }

        var message = exception.Message;
        if (message.Length is > 0 and <= 64 &&
            message.All(character => char.IsLetterOrDigit(character) || character is '_' or '.' or '-'))
        {
            return message;
        }

        return exception.GetType().Name;
    }

    private double ElapsedMs(double started)
    {
        return Math.Round((_clock.MonotonicSeconds - started) * 1000, 1);
    }

    private void Log(string eventName, string correlationId, params (string Key, object? Value)[] fields)
    {
        var entries = new List<KeyValuePair<string, object?>>(fields.Length);
        foreach (var field in fields)
        {
            entries.Add(new KeyValuePair<string, object?>(field.Key, field.Value));
        }

        _eventSink.Write(DateTimeOffset.UtcNow, eventName, correlationId, entries);
    }

    private static async Task CloseCdpAsync(IVitreumBrowserCdpViewer cdp)
    {
        try
        {
            await cdp.CloseAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
        finally
        {
            (cdp as IDisposable)?.Dispose();
        }
    }

    private sealed class ActiveViewer
    {
        internal ActiveViewer(
            string profileId,
            string? expectedUsername,
            string? expectedPlatformUserId,
            IVitreumBrowserCdpViewer cdp,
            string projectionPath,
            IVitreumBrowserRuntime runtime,
            IVitreumBrowserRoute route,
            string correlationId,
            string sourceId,
            double startedMonotonic,
            string mode,
            VitreumBrowserDeviceProfile? deviceProfile)
        {
            ProfileId = profileId;
            ExpectedUsername = expectedUsername;
            ExpectedPlatformUserId = expectedPlatformUserId;
            Cdp = cdp;
            ProjectionPath = projectionPath;
            Runtime = runtime;
            Route = route;
            CorrelationId = correlationId;
            SourceId = sourceId;
            StartedMonotonic = startedMonotonic;
            Mode = mode;
            DeviceProfile = deviceProfile;
        }

        internal string ProfileId { get; }

        internal string? ExpectedUsername { get; }

        internal string? ExpectedPlatformUserId { get; }

        internal IVitreumBrowserCdpViewer Cdp { get; }

        internal string ProjectionPath { get; }

        internal IVitreumBrowserRuntime Runtime { get; }

        internal IVitreumBrowserRoute Route { get; }

        internal string? VerifiedUsername { get; set; }

        internal string? VerifiedInstagramUserId { get; set; }

        internal string? ProfileReference { get; set; }

        internal string CorrelationId { get; }

        internal string SourceId { get; set; }

        internal double StartedMonotonic { get; }

        internal string? LastObservedState { get; set; }

        internal int ViewerCount { get; set; }

        internal IVitreumBrowserGraceTimer? GraceTimer { get; set; }

        internal string? PresenceEpoch { get; set; }

        internal int PresenceRevision { get; set; }

        internal string Mode { get; }

        internal VitreumBrowserDeviceProfile? DeviceProfile { get; set; }
    }
}
