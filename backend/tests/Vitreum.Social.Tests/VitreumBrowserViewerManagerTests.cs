using System.Text.Json;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class VitreumBrowserViewerManagerTests
{
    private const string Alice = "alice";
    private const string PlatformAlice = "42";
    private const string PendingUser = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string PendingProfile = PendingUser + ".unverified";
    private const string PendingPromotedProfile = PendingUser + ".account_23634762195";
    private const string PendingReference = PendingUser + "/account_23634762195";
    private const string HexEpochA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HexEpochB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private static readonly string[] ActivationEvents =
    [
        "browser.activation.start",
        "browser.device_profile.derived",
        "browser.runtime.ready",
        "browser.readiness.ready",
        "browser.target.discovered",
        "browser.projection.started",
        "browser.navigation.completed",
        "browser.viewer.state",
        "browser.activation.completed",
    ];
    private static readonly string[] PromotionEvents =
    [
        "browser.activation.start",
        "browser.device_profile.derived",
        "browser.runtime.ready",
        "browser.readiness.ready",
        "browser.target.discovered",
        "browser.projection.started",
        "browser.navigation.completed",
        "browser.session.closing",
        "browser.projection.stopped",
        "browser.runtime.stopped",
        "browser.profile.promoted",
        "browser.session.closed",
        "browser.activation.completed",
    ];
    private static readonly string[] LifecycleEvents =
    [
        "browser.activation.start",
        "browser.device_profile.derived",
        "browser.runtime.ready",
        "browser.readiness.ready",
        "browser.target.discovered",
        "browser.projection.started",
        "browser.navigation.completed",
        "browser.viewer.state",
        "browser.activation.completed",
        "browser.stop.start",
        "browser.session.closing",
        "browser.projection.stopped",
        "browser.runtime.stopped",
        "browser.session.closed",
    ];

    [Fact]
    public async Task ManagerProbesRuntimeAndStartsIndependentProfiles()
    {
        var harness = new Harness();
        Assert.Single(harness.Pool.Created);
        Assert.Equal(0, harness.Pool.Created[0].FakeSession.ActivateCalls);

        var cdpA = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdpA);
        var payloadA = await harness.Manager.StartAsync(
            "profile-a",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            sourceId: "src-a",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, harness.Pool.Created.Count);
        Assert.Equal("viewer_active", payloadA.State);
        Assert.True(payloadA.ViewerActive);
        Assert.False(payloadA.ProfileStored);
        Assert.Equal(Alice, payloadA.ExpectedUsername);
        Assert.Equal(harness.Gateway!.ProjectionPath, payloadA.ProjectionPath);
        Assert.Null(payloadA.ProfileReference);
        var runtimeA = harness.Pool.Created[1];
        Assert.Equal(1, runtimeA.FakeSession.ActivateCalls);
        Assert.Equal("profile-a", runtimeA.FakeSession.LastProfileId);
        Assert.Equal("about:blank", runtimeA.FakeSession.LastStartUrl);
        Assert.NotNull(runtimeA.FakeSession.LastRoute);
        Assert.Equal(1, cdpA.WaitReadyCalls);
        Assert.Equal(1, cdpA.TargetCalls);
        Assert.Equal(1, cdpA.AwaitLoginCalls);
        var start = Assert.Single(harness.Gateway!.Starts);
        Assert.Equal(9222, start.Port);
        Assert.Equal("target-1", start.TargetId);
        Assert.Equal("profile-a", start.ProfileId);
        Assert.Equal("mobile_second_login", start.Mode);
        Assert.NotNull(start.DeviceProfile);
        Assert.Equal("mobile_second_login", start.DeviceProfile!.Mode);
        Assert.Equal(412, start.DeviceProfile.Viewport.Width);
        Assert.Equal(915, start.DeviceProfile.Viewport.Height);
        Assert.Equal("Pixel 7a", start.DeviceProfile.UserAgentMetadata.Model);
        Assert.Matches("^[0-9a-f]{32}$", start.CorrelationId);

        Assert.Equal(
            ActivationEvents,
            harness.Sink.Events.Select(item => item.Name));

        var cdpB = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdpB);
        var payloadB = await harness.Manager.StartAsync(
            "profile-b",
            "bob",
            null,
            Mode("desktop"),
            deviceDescriptor: Json(new Dictionary<string, object?>()),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(3, harness.Pool.Created.Count);
        Assert.Equal("viewer_active", payloadB.State);
        var desktopStart = harness.Gateway!.Starts[1];
        Assert.Equal("desktop", desktopStart.Mode);
        Assert.Null(desktopStart.DeviceProfile);
        Assert.NotSame(runtimeA, harness.Pool.Created[2]);

        var stopped = await harness.Manager.StopAsync("profile-a", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", stopped.State);
        Assert.Equal(1, runtimeA.StopCalls);
        Assert.Equal(0, harness.Pool.Created[2].StopCalls);
        var statusB = await harness.Manager.StatusAsync("profile-b", sourceId: "src-b", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", statusB.State);
        Assert.Equal("src-b", statusB.SourceId);
    }

    [Fact]
    public async Task StartReusesActiveSessionAndHandlesModeConflictAndWrongIdentity()
    {
        var harness = new Harness();
        var cdp = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdp);
        var first = await harness.Manager.StartAsync(
            "profile-reuse",
            "Alice",
            PlatformAlice,
            Mode("mobile_second_login"),
            sourceId: "src-1",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", first.State);
        Assert.Equal(2, harness.Pool.Created.Count);
        var correlationId = harness.Sink.Events[0].CorrelationId;

        var reused = await harness.Manager.StartAsync(
            "profile-reuse",
            "Alice",
            PlatformAlice,
            Mode("mobile_second_login"),
            sourceId: "src-2",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", reused.State);
        Assert.Equal("src-2", reused.SourceId);
        Assert.Equal(2, harness.Pool.Created.Count);
        Assert.Single(harness.Gateway!.Starts);
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.activation.reused");
        Assert.All(
            harness.Sink.Events.Where(item => item.Name == "browser.activation.reused"),
            item => Assert.Equal(correlationId, item.CorrelationId));

        var conflict = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.StartAsync(
                "profile-reuse",
                "Alice",
                PlatformAlice,
                Mode("desktop"),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("mode_conflict", conflict.Code);
        Assert.Equal(409, conflict.Status);

        var wrong = await harness.Manager.StartAsync(
            "profile-reuse",
            "Bob",
            null,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("wrong_account", wrong.State);
        Assert.False(wrong.ViewerActive);
        Assert.Equal(1, cdp.ClearAuthCalls);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal("Alice", wrong.ExpectedUsername);
        Assert.Single(harness.Gateway!.Stops);

        var terminal = await harness.Manager.StatusAsync("profile-reuse", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("wrong_account", terminal.State);
        Assert.False(terminal.ViewerActive);
    }

    [Fact]
    public async Task StartValidatesModeDeviceDescriptorAndProfile()
    {
        var harness = new Harness();

        var missingMode = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.StartAsync("profile-a", Alice, PlatformAlice, mode: null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("mode_invalid", missingMode.Code);
        Assert.Equal(400, missingMode.Status);

        var invalidMode = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.StartAsync("profile-a", Alice, PlatformAlice, Mode("headless"), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("mode_invalid", invalidMode.Code);

        var desktopDescriptor = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.StartAsync(
                "profile-a",
                Alice,
                PlatformAlice,
                Mode("desktop"),
                deviceDescriptor: Json(new { userAgent = "x" }),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("device_descriptor_invalid", desktopDescriptor.Code);
        Assert.Equal(400, desktopDescriptor.Status);

        var mobileDescriptor = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.StartAsync(
                "profile-a",
                Alice,
                PlatformAlice,
                Mode("mobile_second_login"),
                deviceDescriptor: Json(new { unexpected = true }),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("device_descriptor_invalid", mobileDescriptor.Code);

        var emptyProfile = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.StartAsync("   ", Alice, PlatformAlice, Mode("mobile_second_login"), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("start_invalid", emptyProfile.Code);
        Assert.Equal(400, emptyProfile.Status);

        Assert.Single(harness.Pool.Created);

        harness.Cdps.Enqueue(new FakeCdpViewer());
        var desktopNull = await harness.Manager.StartAsync(
            "profile-d1",
            "bob",
            null,
            Mode("desktop"),
            deviceDescriptor: null,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", desktopNull.State);

        harness.Cdps.Enqueue(new FakeCdpViewer());
        var desktopEmpty = await harness.Manager.StartAsync(
            "profile-d2",
            "bob",
            null,
            Mode("desktop"),
            deviceDescriptor: Json(new Dictionary<string, object?>()),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", desktopEmpty.State);
        Assert.Equal(3, harness.Pool.Created.Count);
    }

    [Fact]
    public async Task StartVerifiesIdentityPromotesPendingProfileAndReusesTerminal()
    {
        var harness = new Harness();
        var cdp = new FakeCdpViewer
        {
            HasSession = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity("23634762195", "Alice", "meta"),
        };
        harness.Cdps.Enqueue(cdp);
        var payload = await harness.Manager.StartAsync(
            PendingProfile,
            Alice,
            "23634762195",
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("authenticated", payload.State);
        Assert.False(payload.ViewerActive);
        Assert.True(payload.ProfileStored);
        Assert.Equal("23634762195", payload.VerifiedInstagramUserId);
        Assert.Equal("Alice", payload.VerifiedUsername);
        Assert.Equal(PendingReference, payload.ProfileReference);
        Assert.Null(payload.ProjectionPath);
        Assert.Single(harness.Controller.PromoteCalls);
        Assert.Equal(PendingProfile, harness.Controller.PromoteCalls[0].ProfileId);
        Assert.Equal("23634762195", harness.Controller.PromoteCalls[0].InstagramUserId);
        Assert.Equal(1, cdp.IdentityCalls);
        Assert.Equal(1, cdp.CloseCalls);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Single(harness.Gateway!.Stops);
        Assert.Equal(
            PromotionEvents,
            harness.Sink.Events.Select(item => item.Name));

        var terminal = await harness.Manager.StatusAsync(
            PendingPromotedProfile,
            "23634762195",
            "src-terminal",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("authenticated", terminal.State);
        Assert.Equal("src-terminal", terminal.SourceId);
        Assert.Equal("23634762195", terminal.VerifiedInstagramUserId);
        Assert.Equal(1, cdp.IdentityCalls);
        Assert.Empty(harness.Gateway!.Starts.Skip(1));

        var mismatched = await harness.Manager.StatusAsync(PendingPromotedProfile, "999", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("not_started", mismatched.State);
        Assert.True(mismatched.ProfileStored);
        Assert.Equal(1, cdp.IdentityCalls);

        var afterPop = await harness.Manager.StatusAsync(PendingPromotedProfile, "23634762195", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("not_started", afterPop.State);

        var restarted = new Harness(harness.Controller);
        var restartedStatus = await restarted.Manager.StatusAsync(
            PendingPromotedProfile,
            "23634762195",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("not_started", restartedStatus.State);
        Assert.True(restartedStatus.ProfileStored);
    }

    [Fact]
    public async Task StatusUnverifiedProfileWithoutExpectedIdentityPopsAuthenticatedTerminal()
    {
        var harness = new Harness();
        var cdp = new FakeCdpViewer
        {
            HasSession = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity("23634762195", "Alice", "meta"),
        };
        harness.Cdps.Enqueue(cdp);
        var payload = await harness.Manager.StartAsync(
            PendingProfile,
            Alice,
            "23634762195",
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("authenticated", payload.State);

        var status = await harness.Manager.StatusAsync(PendingProfile, expectedPlatformUserId: null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("not_started", status.State);
        Assert.False(status.ProfileStored);
        Assert.Equal(1, cdp.IdentityCalls);
    }

    [Fact]
    public async Task ActiveStatusMismatchClearsAuthAndFinishesWrongAccount()
    {
        var harness = new Harness();
        var cdp = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdp);
        var started = await harness.Manager.StartAsync(
            "profile-status",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", started.State);

        var wrong = await harness.Manager.StatusAsync("profile-status", expectedPlatformUserId: "999", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("wrong_account", wrong.State);
        Assert.False(wrong.ViewerActive);
        Assert.Equal(1, cdp.ClearAuthCalls);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal("wrong_account", (await harness.Manager.StatusAsync("profile-status", cancellationToken: TestContext.Current.CancellationToken)).State);
    }

    [Fact]
    public async Task InspectHandlesChallengeReauthViewerActiveAndMissingIdentityFields()
    {
        var harness = new Harness();

        var challengePath = new FakeCdpViewer
        {
            HasSession = true,
            CurrentUrl = "https://www.instagram.com/challenge/123/",
        };
        harness.Cdps.Enqueue(challengePath);
        var pathStatus = await harness.Manager.StartAsync(
            "profile-challenge-path",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            sourceId: "src-hidden",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("challenge_required", pathStatus.State);
        Assert.True(pathStatus.ViewerActive);
        Assert.Null(pathStatus.SourceId);
        Assert.Equal(0, challengePath.IdentityCalls);

        var visibleChallenge = new FakeCdpViewer
        {
            HasSession = true,
            VisibleChallenge = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity(PlatformAlice, Alice, string.Empty),
        };
        harness.Cdps.Enqueue(visibleChallenge);
        var visibleStatus = await harness.Manager.StartAsync(
            "profile-challenge-visible",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("challenge_required", visibleStatus.State);
        Assert.Equal(0, visibleChallenge.IdentityCalls);

        var reauth = new FakeCdpViewer { HasSession = false, LoginFormVisible = true };
        harness.Cdps.Enqueue(reauth);
        var reauthStatus = await harness.Manager.StartAsync(
            "profile-reauth",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("reauth_required", reauthStatus.State);
        Assert.True(reauthStatus.ViewerActive);
        var closed = await harness.Manager.StopAsync("profile-reauth", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", closed.State);

        var viewer = new FakeCdpViewer { HasSession = false, LoginFormVisible = false };
        harness.Cdps.Enqueue(viewer);
        var viewerStatus = await harness.Manager.StartAsync(
            "profile-viewer",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", viewerStatus.State);
        viewer.CurrentUrl = "https://www.instagram.com/two_factor/";
        var twoFactor = await harness.Manager.StatusAsync("profile-viewer", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("challenge_required", twoFactor.State);
        viewer.CurrentUrl = "https://www.instagram.com/checkpoint/";
        Assert.Equal("challenge_required", (await harness.Manager.StatusAsync("profile-viewer", cancellationToken: TestContext.Current.CancellationToken)).State);

        var missingFields = new FakeCdpViewer
        {
            HasSession = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity("77", string.Empty, string.Empty),
        };
        harness.Cdps.Enqueue(missingFields);
        var missingStatus = await harness.Manager.StartAsync(
            "profile-missing-fields",
            Alice,
            "77",
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", missingStatus.State);
        Assert.True(missingStatus.ViewerActive);

        var domOnly = new FakeCdpViewer { HasSession = true, ObservedIdentity = null };
        harness.Cdps.Enqueue(domOnly);
        var domStatus = await harness.Manager.StartAsync(
            "profile-dom-only",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("viewer_active", domStatus.State);
    }

    [Fact]
    public async Task IdentityNormalizationWrongAccountAndPlatformMismatch()
    {
        var harness = new Harness();
        var normalized = new FakeCdpViewer
        {
            HasSession = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity(PlatformAlice, "alice", string.Empty),
        };
        harness.Cdps.Enqueue(normalized);
        var matched = await harness.Manager.StartAsync(
            "profile-normalized",
            "@ALICE",
            null,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("authenticated", matched.State);
        Assert.Equal("alice", matched.VerifiedUsername);

        var wrongUsername = new FakeCdpViewer
        {
            HasSession = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity(PlatformAlice, "bob", string.Empty),
        };
        harness.Cdps.Enqueue(wrongUsername);
        var mismatch = await harness.Manager.StartAsync(
            "profile-wrong-name",
            "alice",
            null,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("wrong_account", mismatch.State);
        Assert.Equal(1, wrongUsername.ClearAuthCalls);

        var wrongPlatform = new FakeCdpViewer
        {
            HasSession = true,
            ObservedIdentity = new VitreumBrowserObservedIdentity("99", "alice", string.Empty),
        };
        harness.Cdps.Enqueue(wrongPlatform);
        var platformMismatch = await harness.Manager.StartAsync(
            "profile-wrong-platform",
            "alice",
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("wrong_account", platformMismatch.State);
        Assert.Equal(1, wrongPlatform.ClearAuthCalls);
    }

    [Fact]
    public async Task StopClosesActiveAndReturnsTerminalOrClosedForInactive()
    {
        var harness = new Harness();
        harness.Controller.MarkStored("profile-stop");
        var cdp = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdp);
        await harness.Manager.StartAsync(
            "profile-stop",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Single(harness.Scheduler.Timers);
        var timer = harness.Scheduler.Timers[0];

        var stopped = await harness.Manager.StopAsync("profile-stop", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("closed", stopped.State);
        Assert.False(stopped.ViewerActive);
        Assert.True(stopped.ProfileStored);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal(1, cdp.CloseCalls);
        Assert.Single(harness.Gateway!.Stops);
        Assert.True(timer.IsStopped);
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.stop.start");
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.session.closed");

        var repeated = await harness.Manager.StopAsync("profile-stop", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", repeated.State);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal(1, harness.Sink.Events.Count(item => item.Name == "browser.stop.noop"));

        var unknown = await harness.Manager.StopAsync("profile-unknown", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", unknown.State);
        Assert.False(unknown.ProfileStored);
        Assert.Equal(2, harness.Sink.Events.Count(item => item.Name == "browser.stop.noop"));
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
    }

    [Fact]
    public async Task DisconnectValidatesAndPreservesProfileWithoutClearingAuth()
    {
        var harness = new Harness();
        var emptyProfile = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.DisconnectAsync("  ", PlatformAlice, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("disconnect_invalid", emptyProfile.Code);
        Assert.Equal(400, emptyProfile.Status);
        var emptyId = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.DisconnectAsync("profile-d", " ", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("disconnect_invalid", emptyId.Code);

        harness.Controller.MarkStored("profile-d");
        var cdp = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdp);
        await harness.Manager.StartAsync(
            "profile-d",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);

        var wrong = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.DisconnectAsync("profile-d", "999", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("wrong_account", wrong.Code);
        Assert.Equal(409, wrong.Status);
        Assert.Contains(
            harness.Sink.Events,
            item => item.Name == "browser.deactivation.failed" &&
                Equals(item.Fields["stage"], "validate") &&
                Equals(item.Fields["reason"], "wrong_account"));
        Assert.Equal(0, harness.Pool.Created[1].StopCalls);

        var closed = await harness.Manager.DisconnectAsync("profile-d", PlatformAlice, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", closed.State);
        Assert.False(closed.ViewerActive);
        Assert.True(closed.ProfileStored);
        Assert.Equal(0, cdp.ClearAuthCalls);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Single(harness.Gateway!.Stops);
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.deactivation.start");
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.profile.preserved");

        var noActive = await harness.Manager.DisconnectAsync("profile-d", PlatformAlice, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", noActive.State);
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.deactivation.noop");
    }

    [Fact]
    public async Task GraceTimerSchedulesOnceRestartsOnZeroAndExpiresToClosed()
    {
        var harness = new Harness();
        var cdp = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdp);
        await harness.Manager.StartAsync(
            "profile-grace",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);

        var firstTimer = Assert.Single(harness.Scheduler.Timers);
        Assert.Equal(TimeSpan.FromSeconds(300), firstTimer.Delay);
        Assert.False(firstTimer.IsStopped);

        await harness.Manager.StatusAsync("profile-grace", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Single(harness.Scheduler.Timers);

        var active = await harness.Manager.SetViewerStateAsync(
            "profile-grace",
            1,
            1,
            HexEpochA,
            harness.Gateway!.ProjectionPath,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(active.Applied);
        Assert.True(active.Active);
        Assert.Equal(1, active.ViewerCount);
        Assert.False(active.TimerActive);
        Assert.Equal(1, active.Revision);
        Assert.Equal(HexEpochA, active.Epoch);
        Assert.True(firstTimer.IsStopped);

        var idle = await harness.Manager.SetViewerStateAsync(
            "profile-grace",
            0,
            2,
            HexEpochA,
            harness.Gateway!.ProjectionPath,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(idle.TimerActive);
        Assert.Equal(2, harness.Scheduler.Timers.Count);
        var secondTimer = harness.Scheduler.Timers[1];
        Assert.False(secondTimer.IsStopped);

        await harness.Manager.StatusAsync("profile-grace", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, harness.Scheduler.Timers.Count);

        await secondTimer.FireAsync();

        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.viewer.idle_timeout.expired");
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal(1, cdp.CloseCalls);
        Assert.Single(harness.Gateway!.Stops);
        var afterExpiry = await harness.Manager.StatusAsync("profile-grace", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("closed", afterExpiry.State);
        Assert.False(afterExpiry.ViewerActive);
        Assert.Equal(2, harness.Scheduler.Timers.Count);

        harness.Cdps.Enqueue(new FakeCdpViewer());
        await harness.Manager.StartAsync(
            "profile-grace-stop",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        var explicitTimer = harness.Scheduler.Timers[2];
        await harness.Manager.StopAsync("profile-grace-stop", cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(explicitTimer.IsStopped);
    }

    [Fact]
    public async Task ViewerStateValidatesStaleConflictAndInvalidFields()
    {
        var harness = new Harness();
        var validPath = "/vitreum-browser-projection/" + new string('z', 64);
        var inactive = await harness.Manager.SetViewerStateAsync(
            "profile-inactive",
            2,
            5,
            HexEpochA,
            validPath,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(inactive.Applied);
        Assert.False(inactive.Active);
        Assert.Equal(2, inactive.ViewerCount);
        Assert.False(inactive.TimerActive);
        Assert.Equal(5, inactive.Revision);
        Assert.Equal(HexEpochA, inactive.Epoch);
        Assert.Empty(harness.Scheduler.Timers);

        harness.Cdps.Enqueue(new FakeCdpViewer());
        await harness.Manager.StartAsync(
            "profile-state",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        var projectionPath = harness.Gateway!.ProjectionPath;
        var accepted = await harness.Manager.SetViewerStateAsync(
            "profile-state",
            0,
            1,
            HexEpochA,
            projectionPath,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(accepted.TimerActive);

        var staleProjection = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync(
                "profile-state",
                1,
                2,
                HexEpochA,
                "/vitreum-browser-projection/" + new string('q', 32),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("stale_projection_state", staleProjection.Code);
        Assert.Equal(409, staleProjection.Status);

        var staleEpoch = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync(
                "profile-state",
                1,
                2,
                HexEpochB,
                projectionPath,
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("stale_viewer_state", staleEpoch.Code);

        await harness.Manager.SetViewerStateAsync("profile-state", 1, 2, HexEpochA, projectionPath, cancellationToken: TestContext.Current.CancellationToken);

        var staleRevision = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("profile-state", 0, 1, HexEpochA, projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("stale_viewer_state", staleRevision.Code);

        var conflict = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("profile-state", 0, 2, HexEpochA, projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("conflicting_viewer_state", conflict.Code);
        Assert.Equal(409, conflict.Status);

        var emptyProfile = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("", 1, 1, HexEpochA, projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("viewer_state_invalid", emptyProfile.Code);
        var negativeCount = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("profile-state", -1, 3, HexEpochA, projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("viewer_state_invalid", negativeCount.Code);
        Assert.Equal("Viewer count must be a non-negative integer", negativeCount.Message);
        var zeroRevision = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("profile-state", 1, 0, HexEpochA, projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("viewer_state_invalid", zeroRevision.Code);
        Assert.Equal("Revision must be a positive integer", zeroRevision.Message);
        var invalidEpoch = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("profile-state", 1, 3, "ABCD", projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("viewer_state_invalid", invalidEpoch.Code);
        Assert.Equal("Epoch is invalid", invalidEpoch.Message);
        var invalidPath = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync("profile-state", 1, 3, HexEpochA, "bad", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("viewer_state_invalid", invalidPath.Code);
        Assert.Equal("Projection path is invalid", invalidPath.Message);
        var longPath = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => harness.Manager.SetViewerStateAsync(
                "profile-state",
                1,
                3,
                HexEpochA,
                "/vitreum-browser-projection/" + new string('y', 240),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("viewer_state_invalid", longPath.Code);

        var acknowledged = await harness.Manager.SetViewerStateAsync(
            "profile-state",
            1,
            2,
            HexEpochA,
            projectionPath,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(acknowledged.Applied);
        Assert.Equal(1, acknowledged.ViewerCount);
    }

    [Fact]
    public async Task ShutdownFinishesSessionsStopsProbeRuntimeAndCleansUpActivationFailures()
    {
        var harness = new Harness();
        harness.Cdps.Enqueue(new FakeCdpViewer());
        harness.Cdps.Enqueue(new FakeCdpViewer());
        await harness.Manager.StartAsync(
            "profile-shutdown-a",
            Alice,
            PlatformAlice,
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        await harness.Manager.StartAsync(
            "profile-shutdown-b",
            Alice,
            "43",
            Mode("mobile_second_login"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, harness.Pool.Created[1].FakeSession.ActivateCalls);
        Assert.Equal(1, harness.Pool.Created[2].FakeSession.ActivateCalls);

        await harness.Manager.ShutdownAsync();
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal(1, harness.Pool.Created[2].StopCalls);
        Assert.Equal(0, harness.Pool.Created[0].StopCalls);
        Assert.Equal(2, harness.Gateway!.Stops.Count);

        await harness.Manager.ShutdownAsync();
        Assert.Equal(1, harness.Pool.Created[1].StopCalls);
        Assert.Equal(1, harness.Pool.Created[2].StopCalls);
        Assert.Equal(0, harness.Pool.Created[0].StopCalls);

        harness.Pool.Created[0].FakeSession.State = new VitreumBrowserSessionState(
            new VitreumBrowserState("probe", "/profiles/probe", 9222, false, null, "started"),
            null);
        await harness.Manager.ShutdownAsync();
        Assert.Equal(1, harness.Pool.Created[0].StopCalls);
        Assert.Contains(harness.Sink.Events, item => item.Name == "browser.shutdown.runtime_stopped");
        await harness.Manager.ShutdownAsync();
        Assert.Equal(1, harness.Pool.Created[0].StopCalls);

        var readinessFailure = new Harness();
        var failingCdp = new FakeCdpViewer
        {
            WaitReadyException = new VitreumBrowserViewerException("cdp_not_ready", "not ready", 503),
        };
        readinessFailure.Cdps.Enqueue(failingCdp);
        var readinessError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => readinessFailure.Manager.StartAsync(
                "profile-fail-ready",
                Alice,
                PlatformAlice,
                Mode("mobile_second_login"),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("cdp_not_ready", readinessError.Code);
        Assert.Equal(1, readinessFailure.Pool.Created[1].StopCalls);
        Assert.Equal(1, failingCdp.CloseCalls);
        Assert.Empty(readinessFailure.Gateway!.Stops);
        Assert.Contains(
            readinessFailure.Sink.Events,
            item => item.Name == "browser.activation.failed" &&
                Equals(item.Fields["stage"], "browser_readiness"));
        Assert.Equal("not_started", (await readinessFailure.Manager.StatusAsync("profile-fail-ready", cancellationToken: TestContext.Current.CancellationToken)).State);

        var navigationFailure = new Harness();
        navigationFailure.Gateway!.NavigateException =
            new VitreumBrowserViewerException("projection_unavailable", "unavailable", 503);
        var navigationCdp = new FakeCdpViewer();
        navigationFailure.Cdps.Enqueue(navigationCdp);
        var navigationError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => navigationFailure.Manager.StartAsync(
                "profile-fail-navigation",
                Alice,
                PlatformAlice,
                Mode("mobile_second_login"),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("projection_unavailable", navigationError.Code);
        Assert.Single(navigationFailure.Gateway.Stops);
        Assert.Equal(navigationFailure.Gateway.ProjectionPath, navigationFailure.Gateway.Stops[0]);
        Assert.Equal(1, navigationFailure.Pool.Created[1].StopCalls);
        Assert.Equal(1, navigationCdp.CloseCalls);
        Assert.Contains(
            navigationFailure.Sink.Events,
            item => item.Name == "browser.activation.failed" &&
                Equals(item.Fields["stage"], "navigation"));

        var unconfigured = new Harness(withProjection: false);
        var unconfiguredCdp = new FakeCdpViewer();
        unconfigured.Cdps.Enqueue(unconfiguredCdp);
        var unconfiguredError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => unconfigured.Manager.StartAsync(
                "profile-no-projection",
                Alice,
                PlatformAlice,
                Mode("mobile_second_login"),
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("projection_unconfigured", unconfiguredError.Code);
        Assert.Equal(503, unconfiguredError.Status);
        Assert.Equal(1, unconfigured.Pool.Created[1].StopCalls);
        Assert.Equal(1, unconfiguredCdp.CloseCalls);
        Assert.Equal(
            "not_started",
            (await unconfigured.Manager.StatusAsync("profile-no-projection", cancellationToken: TestContext.Current.CancellationToken)).State);
    }

    [Fact]
    public async Task RouterAuthorizesLazilyValidatesAndMapsManagerErrors()
    {
        var unconfigured = new VitreumBrowserBridgeRouter(
            () => throw new InvalidOperationException("must not construct"),
            () => null);
        var unconfiguredResponse = await unconfigured.StartAsync("secret", null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(503, unconfiguredResponse.StatusCode);
        Assert.Equal("bridge_unconfigured", DetailCode(unconfiguredResponse.Body));

        var emptySecret = new VitreumBrowserBridgeRouter(
            () => throw new InvalidOperationException("must not construct"),
            () => "   ");
        Assert.Equal(503, (await emptySecret.StatusAsync("secret", "profile", null, null, cancellationToken: TestContext.Current.CancellationToken)).StatusCode);

        const string secret = "bridge-secret";
        var harness = new Harness();
        var factoryCalls = 0;
        var router = new VitreumBrowserBridgeRouter(
            () =>
            {
                factoryCalls++;
                return harness.Manager;
            },
            () => secret);

        var unauthorizedMissing = await router.StartAsync(null, Json(new { profileId = "p" }), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(401, unauthorizedMissing.StatusCode);
        Assert.Equal("bridge_unauthorized", DetailCode(unauthorizedMissing.Body));
        var unauthorizedWrong = await router.StartAsync("wrong", Json(new { profileId = "p" }), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(401, unauthorizedWrong.StatusCode);
        Assert.Equal("bridge_unauthorized", DetailCode(unauthorizedWrong.Body));
        Assert.Equal(0, factoryCalls);

        var invalidBodies = new JsonElement?[]
        {
            null,
            Json(new { }),
            Json(new { profileId = string.Empty }),
            Json(new { profileId = new string('a', 97) }),
            Json(new { profileId = "p", expectedUsername = new string('a', 129) }),
            Json(new { profileId = "p", expectedPlatformUserId = new string('a', 257) }),
            Json(new { profileId = "p", sourceId = new string('a', 129) }),
        };
        foreach (var body in invalidBodies)
        {
            var invalidResponse = await router.StartAsync(secret, body, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(422, invalidResponse.StatusCode);
            Assert.Equal("request_validation_error", DetailArrayType(invalidResponse.Body));
        }

        Assert.Equal(0, factoryCalls);

        var invalidViewerStates = new JsonElement?[]
        {
            null,
            Json(new { viewerCount = true, revision = 1, epoch = HexEpochA, projectionPath = "/vitreum-browser-projection/" + new string('p', 32) }),
            Json(new { viewerCount = 1.5, revision = 1, epoch = HexEpochA, projectionPath = "/vitreum-browser-projection/" + new string('p', 32) }),
            Json(new { viewerCount = "1", revision = 1, epoch = HexEpochA, projectionPath = "/vitreum-browser-projection/" + new string('p', 32) }),
            Json(new { viewerCount = -1, revision = 1, epoch = HexEpochA, projectionPath = "/vitreum-browser-projection/" + new string('p', 32) }),
            Json(new { viewerCount = 1, revision = 0, epoch = HexEpochA, projectionPath = "/vitreum-browser-projection/" + new string('p', 32) }),
            Json(new { viewerCount = 1, revision = 1, epoch = "ABCD", projectionPath = "/vitreum-browser-projection/" + new string('p', 32) }),
            Json(new { viewerCount = 1, revision = 1, epoch = HexEpochA, projectionPath = "/wrong/" + new string('p', 32) }),
            Json(new { viewerCount = 1, revision = 1, epoch = HexEpochA, projectionPath = "/vitreum-browser-projection/short" }),
        };
        foreach (var body in invalidViewerStates)
        {
            var invalidResponse = await router.ViewerStateAsync(secret, "profile", body, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(422, invalidResponse.StatusCode);
            Assert.Equal("request_validation_error", DetailArrayType(invalidResponse.Body));
        }

        Assert.Equal(422, (await router.DisconnectAsync(secret, "profile", null, cancellationToken: TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(
            422,
            (await router.DisconnectAsync(secret, "profile", Json(new { expectedPlatformUserId = string.Empty }), cancellationToken: TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(0, factoryCalls);

        harness.Cdps.Enqueue(new FakeCdpViewer());
        var started = await router.StartAsync(
            secret,
            Json(new
            {
                profileId = "profile-router",
                expectedUsername = Alice,
                expectedPlatformUserId = PlatformAlice,
                mode = "mobile_second_login",
                sourceId = "src-router",
            }),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(200, started.StatusCode);
        Assert.Equal(1, factoryCalls);
        var startedStatus = Assert.IsType<VitreumBrowserBridgeStatus>(started.Body);
        Assert.Equal("viewer_active", startedStatus.State);
        Assert.Equal("src-router", startedStatus.SourceId);

        var status = await router.StatusAsync(secret, "profile-router", PlatformAlice, "src-updated", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(200, status.StatusCode);
        var statusBody = Assert.IsType<VitreumBrowserBridgeStatus>(status.Body);
        Assert.Equal("viewer_active", statusBody.State);
        Assert.Equal("src-updated", statusBody.SourceId);

        var viewerState = await router.ViewerStateAsync(
            secret,
            "profile-router",
            Json(new
            {
                viewerCount = 1,
                revision = 1,
                epoch = HexEpochA,
                projectionPath = harness.Gateway!.ProjectionPath,
            }),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(200, viewerState.StatusCode);
        var viewerStateBody = Assert.IsType<VitreumBrowserViewerState>(viewerState.Body);
        Assert.True(viewerStateBody.Applied);
        Assert.True(viewerStateBody.Active);
        Assert.False(viewerStateBody.TimerActive);

        var stopped = await router.StopAsync(secret, "profile-router", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(200, stopped.StatusCode);
        Assert.Equal("closed", Assert.IsType<VitreumBrowserBridgeStatus>(stopped.Body).State);

        var disconnected = await router.DisconnectAsync(
            secret,
            "profile-router",
            Json(new { expectedPlatformUserId = PlatformAlice }),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(200, disconnected.StatusCode);
        Assert.Equal("closed", Assert.IsType<VitreumBrowserBridgeStatus>(disconnected.Body).State);

        var modeError = await router.StartAsync(
            secret,
            Json(new
            {
                profileId = "profile-router",
                expectedUsername = Alice,
                expectedPlatformUserId = PlatformAlice,
                mode = "invalid-mode",
            }),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(400, modeError.StatusCode);
        Assert.Equal("mode_invalid", DetailCode(modeError.Body));
        Assert.Equal("A valid browser launch mode is required", DetailMessage(modeError.Body));

        var blankProfile = await router.StartAsync(
            secret,
            Json(new
            {
                profileId = " ",
                expectedUsername = Alice,
                expectedPlatformUserId = PlatformAlice,
                mode = "mobile_second_login",
            }),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(400, blankProfile.StatusCode);
        Assert.Equal("start_invalid", DetailCode(blankProfile.Body));
        Assert.Equal(1, factoryCalls);

        harness.Pool.Created[0].FakeSession.State = new VitreumBrowserSessionState(
            new VitreumBrowserState("probe", "/profiles/probe", 9222, false, null, "started"),
            null);
        await router.ShutdownAsync();
        await router.ShutdownAsync();
        Assert.Equal(1, harness.Pool.Created[0].StopCalls);

        var afterShutdown = await router.StatusAsync(secret, "profile-restarted", null, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(200, afterShutdown.StatusCode);
        Assert.Equal(2, factoryCalls);
    }

    [Fact]
    public async Task LifecycleLogsPreserveOrderAndNeverLeakSensitiveValues()
    {
        var harness = new Harness();
        var cdp = new FakeCdpViewer();
        harness.Cdps.Enqueue(cdp);
        await harness.Manager.StartAsync(
            "profile-log",
            "hidden-user",
            "987654321",
            Mode("mobile_second_login"),
            sourceId: "src-secret",
            cancellationToken: TestContext.Current.CancellationToken);
        await harness.Manager.StopAsync("profile-log", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            LifecycleEvents,
            harness.Sink.Events.Select(item => item.Name));
        var correlationIds = harness.Sink.Events.Select(item => item.CorrelationId).Distinct().ToList();
        var correlationId = Assert.Single(correlationIds);
        Assert.Matches("^[0-9a-f]{32}$", correlationId);
        var output = JsonSerializer.Serialize(harness.Sink.Events);
        Assert.DoesNotContain("hidden-user", output, StringComparison.Ordinal);
        Assert.DoesNotContain("987654321", output, StringComparison.Ordinal);
        Assert.DoesNotContain("src-secret", output, StringComparison.Ordinal);
        Assert.DoesNotContain("instagram.com", output, StringComparison.OrdinalIgnoreCase);
        var completed = harness.Sink.Events.Single(item => item.Name == "browser.activation.completed");
        Assert.Equal("viewer_active", Assert.IsType<string>(completed.Fields["state"]));
        Assert.True(Assert.IsType<bool>(completed.Fields["viewerActive"]));
    }

    private static JsonElement Json(object value)
    {
        return JsonSerializer.SerializeToElement(value, WebJson);
    }

    private static JsonElement Mode(string mode)
    {
        return JsonSerializer.SerializeToElement(mode);
    }

    private static string? DetailCode(object? body)
    {
        var element = ToElement(body);
        return element.GetProperty("detail").GetProperty("code").GetString();
    }

    private static string? DetailMessage(object? body)
    {
        var element = ToElement(body);
        return element.GetProperty("detail").GetProperty("message").GetString();
    }

    private static string? DetailArrayType(object? body)
    {
        var element = ToElement(body);
        return element.GetProperty("detail")[0].GetProperty("type").GetString();
    }

    private static JsonElement ToElement(object? body)
    {
        return JsonSerializer.SerializeToElement(body, WebJson);
    }

    private sealed class Harness
    {
        internal Harness(FakeProfileController? controller = null, bool withProjection = true)
        {
            Controller = controller ?? new FakeProfileController();
            Pool = new RuntimePool(Controller);
            Gateway = withProjection ? new FakeProjectionGateway() : null;
            Manager = new VitreumBrowserViewerManager(
                () => new FakeRoute(),
                runtimeFactory: () => Pool.Create(),
                cdpFactory: port =>
                {
                    Ports.Add(port);
                    return Cdps.Count > 0 ? Cdps.Dequeue() : new FakeCdpViewer();
                },
                projectionGateway: Gateway,
                idleTimeout: TimeSpan.FromSeconds(300),
                clock: Clock,
                graceScheduler: Scheduler,
                eventSink: Sink);
        }

        internal FakeProfileController Controller { get; }

        internal RuntimePool Pool { get; }

        internal FakeProjectionGateway? Gateway { get; }

        internal ManualClock Clock { get; } = new();

        internal ManualGraceScheduler Scheduler { get; } = new();

        internal CollectingEventSink Sink { get; } = new();

        internal Queue<FakeCdpViewer> Cdps { get; } = new();

        internal List<int> Ports { get; } = [];

        internal VitreumBrowserViewerManager Manager { get; }
    }

    private sealed class FakeProfileController : IVitreumBrowserProfileController
    {
        private readonly HashSet<string> _stored = new(StringComparer.Ordinal);

        internal List<(string ProfileId, string InstagramUserId)> PromoteCalls { get; } = [];

        public string ProfilesRoot => "/fake-profiles";

        public string ProfileDir(string profileId)
        {
            return Path.Combine(ProfilesRoot, profileId);
        }

        public string ProfileReference(string profileId)
        {
            var index = profileId.LastIndexOf('.');
            if (index > 0)
            {
                var suffix = profileId[(index + 1)..];
                if (suffix == "unverified" || suffix.StartsWith("account_", StringComparison.Ordinal))
                {
                    return string.Concat(profileId.AsSpan(0, index), "/", suffix);
                }
            }

            return profileId;
        }

        public bool ProfileExists(string profileId)
        {
            return _stored.Contains(profileId);
        }

        public string PromotePendingProfile(string profileId, string verifiedInstagramUserId)
        {
            if (!profileId.EndsWith(".unverified", StringComparison.Ordinal))
            {
                return ProfileReference(profileId);
            }

            PromoteCalls.Add((profileId, verifiedInstagramUserId));
            var user = profileId[..^".unverified".Length];
            _stored.Remove(profileId);
            var canonical = $"{user}.account_{verifiedInstagramUserId}";
            _stored.Add(canonical);
            return $"{user}/account_{verifiedInstagramUserId}";
        }

        internal void MarkStored(string profileId)
        {
            _stored.Add(profileId);
        }
    }

    private sealed class RuntimePool
    {
        internal RuntimePool(FakeProfileController controller)
        {
            Controller = controller;
        }

        internal FakeProfileController Controller { get; }

        internal List<FakeViewerRuntime> Created { get; } = [];

        internal FakeViewerRuntime Create()
        {
            var runtime = new FakeViewerRuntime(Controller);
            Created.Add(runtime);
            return runtime;
        }
    }

    private sealed class FakeViewerRuntime : IVitreumBrowserRuntime
    {
        internal FakeViewerRuntime(FakeProfileController controller)
        {
            Controller = controller;
            FakeSession = new FakeViewerSession();
        }

        public IVitreumBrowserProfileController Controller { get; }

        public IVitreumBrowserSession Session => FakeSession;

        internal FakeViewerSession FakeSession { get; }

        internal int StopCalls { get; private set; }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            StopCalls++;
            return Session.StopAsync(cancellationToken);
        }
    }

    private sealed class FakeViewerSession : IVitreumBrowserSession
    {
        internal VitreumBrowserSessionState? State { get; set; }

        internal int ActivateCalls { get; private set; }

        internal int StopCalls { get; private set; }

        internal string? LastProfileId { get; private set; }

        internal string? LastStartUrl { get; private set; }

        internal IVitreumBrowserRoute? LastRoute { get; private set; }

        internal int DebuggingPort { get; set; } = 9222;

        public Task<VitreumBrowserSessionState?> GetStateAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(State);
        }

        public Task<VitreumBrowserSessionState> ActivateAsync(
            string profileId,
            IVitreumBrowserRoute? route = null,
            string startUrl = "about:blank",
            CancellationToken cancellationToken = default)
        {
            ActivateCalls++;
            LastProfileId = profileId;
            LastRoute = route;
            LastStartUrl = startUrl;
            var state = new VitreumBrowserSessionState(
                new VitreumBrowserState(
                    profileId,
                    "/fake-profiles/" + profileId,
                    DebuggingPort,
                    ProxyEnabled: false,
                    ProxyServer: null,
                    StartedAt: "2026-12-27T00:00:00Z"),
                RouteEndpoint: "socks5://127.0.0.1:10808");
            State = state;
            return Task.FromResult(state);
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            StopCalls++;
            State = null;
            LastRoute?.Stop();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRoute : IVitreumBrowserRoute
    {
        internal int StartCalls { get; private set; }

        internal int StopCalls { get; private set; }

        internal bool Alive { get; private set; }

        public Task<string> StartAsync(CancellationToken cancellationToken = default)
        {
            StartCalls++;
            Alive = true;
            return Task.FromResult("socks5://127.0.0.1:10808");
        }

        public void Stop()
        {
            StopCalls++;
            Alive = false;
        }

        public Task<bool> IsAliveAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Alive);
        }
    }

    private sealed class FakeProjectionGateway : IVitreumBrowserProjectionGateway
    {
        internal string ProjectionPath { get; set; } = "/vitreum-browser-projection/" + new string('p', 32);

        internal Exception? StartException { get; set; }

        internal Exception? NavigateException { get; set; }

        internal Exception? StopException { get; set; }

        internal List<(int Port, string TargetId, string ProfileId, string Mode, VitreumBrowserDeviceProfile? DeviceProfile, string CorrelationId)> Starts { get; } = [];

        internal List<(string ProjectionPath, string Url)> Navigations { get; } = [];

        internal List<string?> Stops { get; } = [];

        public Task<string> StartAsync(
            int debuggingPort,
            string targetId,
            string profileId,
            string mode,
            VitreumBrowserDeviceProfile? deviceProfile = null,
            string correlationId = "",
            CancellationToken cancellationToken = default)
        {
            Starts.Add((debuggingPort, targetId, profileId, mode, deviceProfile, correlationId));
            if (StartException is not null)
            {
                return Task.FromException<string>(StartException);
            }

            return Task.FromResult(ProjectionPath);
        }

        public Task NavigateAsync(
            string projectionPath,
            string url,
            CancellationToken cancellationToken = default)
        {
            Navigations.Add((projectionPath, url));
            if (NavigateException is not null)
            {
                return Task.FromException(NavigateException);
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(
            string? projectionPath = null,
            CancellationToken cancellationToken = default)
        {
            Stops.Add(projectionPath);
            if (StopException is not null)
            {
                return Task.FromException(StopException);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FakeCdpViewer : IVitreumBrowserCdpViewer
    {
        internal string CurrentUrl { get; set; } = "https://www.instagram.com/";

        internal bool HasSession { get; set; }

        internal bool VisibleChallenge { get; set; }

        internal bool LoginFormVisible { get; set; }

        internal VitreumBrowserObservedIdentity? ObservedIdentity { get; set; }

        internal Exception? WaitReadyException { get; set; }

        internal Exception? ClearException { get; set; }

        internal int WaitReadyCalls { get; private set; }

        internal int TargetCalls { get; private set; }

        internal int AwaitLoginCalls { get; private set; }

        internal int CurrentUrlCalls { get; private set; }

        internal int SessionCookieCalls { get; private set; }

        internal int ChallengeCalls { get; private set; }

        internal int LoginFormCalls { get; private set; }

        internal int IdentityCalls { get; private set; }

        internal int ClearAuthCalls { get; private set; }

        internal int CloseCalls { get; private set; }

        public Task WaitReadyAsync(CancellationToken cancellationToken = default)
        {
            WaitReadyCalls++;
            return WaitReadyException is not null
                ? Task.FromException(WaitReadyException)
                : Task.CompletedTask;
        }

        public Task<string> TargetIdAsync(CancellationToken cancellationToken = default)
        {
            TargetCalls++;
            return Task.FromResult("target-1");
        }

        public Task AwaitLoginSurfaceAsync(CancellationToken cancellationToken = default)
        {
            AwaitLoginCalls++;
            return Task.CompletedTask;
        }

        public Task<string> CurrentUrlAsync(CancellationToken cancellationToken = default)
        {
            CurrentUrlCalls++;
            return Task.FromResult(CurrentUrl);
        }

        public Task<bool> HasInstagramSessionCookieAsync(CancellationToken cancellationToken = default)
        {
            SessionCookieCalls++;
            return Task.FromResult(HasSession);
        }

        public Task<bool> VisibleLoginFormAsync(CancellationToken cancellationToken = default)
        {
            LoginFormCalls++;
            return Task.FromResult(LoginFormVisible);
        }

        public Task<bool> VisibleChallengeAsync(CancellationToken cancellationToken = default)
        {
            ChallengeCalls++;
            return Task.FromResult(VisibleChallenge);
        }

        public Task<VitreumBrowserObservedIdentity?> AuthenticatedIdentityAsync(
            CancellationToken cancellationToken = default)
        {
            IdentityCalls++;
            return Task.FromResult(ObservedIdentity);
        }

        public Task ClearInstagramAuthAsync(
            bool strict = false,
            CancellationToken cancellationToken = default)
        {
            ClearAuthCalls++;
            return ClearException is not null
                ? Task.FromException(ClearException)
                : Task.CompletedTask;
        }

        public Task CloseAsync()
        {
            CloseCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class ManualClock : IVitreumBrowserClock
    {
        public double MonotonicSeconds { get; private set; }
    }

    private sealed class ManualGraceScheduler : IVitreumBrowserGraceScheduler
    {
        internal List<ManualGraceTimer> Timers { get; } = [];

        public IVitreumBrowserGraceTimer Start(TimeSpan delay, Func<Task> callback)
        {
            var timer = new ManualGraceTimer(delay, callback);
            Timers.Add(timer);
            return timer;
        }
    }

    private sealed class ManualGraceTimer : IVitreumBrowserGraceTimer
    {
        private readonly Func<Task> _callback;

        internal ManualGraceTimer(TimeSpan delay, Func<Task> callback)
        {
            Delay = delay;
            _callback = callback;
        }

        internal TimeSpan Delay { get; }

        public bool IsStopped { get; private set; }

        public void Cancel()
        {
            IsStopped = true;
        }

        internal async Task FireAsync()
        {
            if (IsStopped)
            {
                return;
            }

            await _callback();
        }
    }

    private sealed class CollectingEventSink : IVitreumBrowserEventSink
    {
        internal List<RecordedEvent> Events { get; } = [];

        public void Write(
            DateTimeOffset timestamp,
            string eventName,
            string correlationId,
            IReadOnlyList<KeyValuePair<string, object?>> fields)
        {
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var field in fields)
            {
                values[field.Key] = field.Value;
            }

            Events.Add(new RecordedEvent(eventName, correlationId, values));
        }

        internal sealed record RecordedEvent(
            string Name,
            string CorrelationId,
            IReadOnlyDictionary<string, object?> Fields);
    }
}
