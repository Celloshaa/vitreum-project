using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(SocialTestModule))]
public sealed class VitreumBrowserTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Replace(
            ServiceDescriptor.Singleton<IVitreumBrowserBridge, FakeVitreumBrowserBridge>());
    }
}

internal sealed class FakeVitreumBrowserBridge : IVitreumBrowserBridge
{
    internal string? StartedProfileId { get; private set; }

    internal string? ExpectedUsername { get; private set; }

    internal string? ExpectedPlatformUserId { get; private set; }

    internal int? StartedWidth { get; private set; }

    internal int? StartedHeight { get; private set; }

    internal string? StatusExpectedPlatformUserId { get; private set; }

    internal int StopCalls { get; private set; }

    internal int DisconnectCalls { get; private set; }

    internal string? DisconnectExpectedPlatformUserId { get; private set; }

    internal int VisibilityCalls { get; private set; }

    internal string? VisibilityProfileId { get; private set; }

    internal string? VisibilityExpectedPlatformUserId { get; private set; }

    internal string? VisibilityValue { get; private set; }

    internal VitreumBrowserBridgeStatus VisibilityResult { get; set; } =
        new("challenge_required", true, true, null);

    internal VitreumBrowserBridgeStatus Current { get; set; } =
        new("not_started", false, false, null);

    internal int StartCalls { get; private set; }

    internal TaskCompletionSource<bool>? StartEntered { get; set; }

    internal TaskCompletionSource<bool>? StartGate { get; set; }

    public async Task<VitreumBrowserBridgeStatus> StartAsync(
        string profileId,
        string expectedUsername,
        string expectedPlatformUserId,
        int width,
        int height,
        CancellationToken cancellationToken = default)
    {
        StartCalls++;
        StartedProfileId = profileId;
        ExpectedUsername = expectedUsername;
        ExpectedPlatformUserId = expectedPlatformUserId;
        StartedWidth = width;
        StartedHeight = height;
        Current = new(
            "reauth_required",
            true,
            true,
            expectedUsername,
            "/vitreum-browser-projection/test");
        StartEntered?.TrySetResult(true);
        if (StartGate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }
        return Current;
    }

    public Task<VitreumBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        StatusExpectedPlatformUserId = expectedPlatformUserId;
        return Task.FromResult(Current);
    }

    public Task<VitreumBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        StopCalls++;
        Current = new("closed", false, true, ExpectedUsername);
        return Task.FromResult(Current);
    }

    public Task<VitreumBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        DisconnectCalls++;
        DisconnectExpectedPlatformUserId = expectedPlatformUserId;
        Current = new("not_started", false, true, ExpectedUsername);
        return Task.FromResult(Current);
    }

    public Task<VitreumBrowserBridgeStatus> SetVisibilityAsync(
        string profileId,
        string expectedPlatformUserId,
        string visibility,
        CancellationToken cancellationToken = default)
    {
        VisibilityCalls++;
        VisibilityProfileId = profileId;
        VisibilityExpectedPlatformUserId = expectedPlatformUserId;
        VisibilityValue = visibility;
        Current = VisibilityResult;
        return Task.FromResult(Current);
    }
}

[Collection("Social integration")]
public sealed class VitreumBrowserFlowTests : AbpIntegratedTest<VitreumBrowserTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task StartUsesOfficialIdentityAndTenantStableBrowserProfile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());

        var status = await browser.StartAsync(principal, 390, 844, cancellationToken);

        Assert.Equal("reauth_required", status.State);
        Assert.True(status.ViewerActive);
        Assert.True(status.ProfileStored);
        Assert.Equal($"tenant-{principal.TenantId:N}", bridge.StartedProfileId);
        Assert.Equal("vitreum_expected", bridge.ExpectedUsername);
        Assert.NotNull(bridge.ExpectedPlatformUserId);
        Assert.StartsWith("instagram-", bridge.ExpectedPlatformUserId);
        Assert.Equal(390, bridge.StartedWidth);
        Assert.Equal(844, bridge.StartedHeight);
    }

    [Fact]
    public async Task StartRequiresHealthyOfficialInstagramBinding()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();

        var exception = await Assert.ThrowsAsync<BusinessException>(
            () => browser.StartAsync(principal, 390, 844, cancellationToken));

        Assert.Equal("social.vitreum_browser_official_required", exception.Code);
    }

    [Fact]
    public async Task ViewerStatusAndStopStayBehindTheSameBridge()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());

        await browser.StartAsync(principal, 390, 844, cancellationToken);
        bridge.Current = new("challenge_required", true, true, "vitreum_expected");

        var status = await browser.GetStatusAsync(principal, cancellationToken);
        var stopped = await browser.StopAsync(principal, cancellationToken);

        Assert.Equal("challenge_required", status.State);
        Assert.Equal(bridge.ExpectedPlatformUserId, bridge.StatusExpectedPlatformUserId);
        Assert.Equal(1, bridge.StopCalls);
        Assert.Equal("closed", stopped.State);
        Assert.False(stopped.ViewerActive);
    }

    [Fact]
    public async Task DisconnectClearsTheBoundProfileLoginWithoutRemovingTheProfile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());

        await browser.StartAsync(principal, 390, 844, cancellationToken);
        var disconnected = await browser.DisconnectAsync(principal, cancellationToken);

        Assert.Equal(1, bridge.DisconnectCalls);
        Assert.Equal(bridge.ExpectedPlatformUserId, bridge.DisconnectExpectedPlatformUserId);
        Assert.Equal("not_started", disconnected.State);
        Assert.False(disconnected.ViewerActive);
        Assert.True(disconnected.ProfileStored);
    }

    [Fact]
    public async Task DisconnectRequiresHealthyOfficialInstagramBinding()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();

        var exception = await Assert.ThrowsAsync<BusinessException>(
            () => browser.DisconnectAsync(principal, cancellationToken));

        Assert.Equal("social.vitreum_browser_official_required", exception.Code);
    }

    [Fact]
    public async Task VisibilityUsesBoundOfficialIdentityAndReturnsBridgeStatus()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        await browser.StartAsync(principal, 390, 844, cancellationToken);
        bridge.VisibilityResult = new("challenge_required", true, true, "vitreum_expected");

        var status = await browser.SetVisibilityAsync(principal, "hidden", cancellationToken);

        Assert.Equal(1, bridge.VisibilityCalls);
        Assert.Equal($"tenant-{principal.TenantId:N}", bridge.VisibilityProfileId);
        Assert.Equal(bridge.ExpectedPlatformUserId, bridge.VisibilityExpectedPlatformUserId);
        Assert.Equal("hidden", bridge.VisibilityValue);
        Assert.Equal("challenge_required", status.State);
        Assert.True(status.ViewerActive);
    }

    [Fact]
    public async Task VisibilityRequiresHealthyOfficialInstagramBinding()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());

        var exception = await Assert.ThrowsAsync<BusinessException>(
            () => browser.SetVisibilityAsync(principal, "visible", cancellationToken));

        Assert.Equal("social.vitreum_browser_official_required", exception.Code);
        Assert.Equal(0, bridge.VisibilityCalls);
    }

    [Fact]
    public void ViewerStatusHasNoCredentialFieldsAndDisablesAuditing()
    {
        var names = typeof(VitreumBrowserStatus)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(names, name =>
            name.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("username", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("otp", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("challenge", StringComparison.OrdinalIgnoreCase));

        Assert.NotEmpty(
            typeof(VitreumBrowserController)
                .GetCustomAttributes(typeof(DisableAuditingAttribute), inherit: true));
    }

    [Fact]
    public async Task StartCompletesAndBindsItsLeaseWhenTheRequestTokenIsAborted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var identity = GetRequiredService<VitreumIdentityService>();
        var sessionId = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        var entered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        bridge.StartEntered = entered;
        bridge.StartGate = gate;
        var lease = new VitreumBrowserProjectionLease();
        var controller = CreateController(sessionId, lease);

        using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        var pending = controller.Start(
            new VitreumBrowserStartRequest(390, 844),
            requestCancellation.Token);
        await entered.Task.WaitAsync(cancellationToken);
        await requestCancellation.CancelAsync();
        gate.SetResult(true);

        var result = await pending.WaitAsync(cancellationToken);
        var status = Assert.IsType<VitreumBrowserStatus>(result.Value);
        Assert.True(status.ViewerActive);
        Assert.Equal("/vitreum-browser-projection/test", status.ProjectionPath);
        Assert.True(
            lease.Authorize(
                principal,
                sessionId,
                "/vitreum-browser-projection/test"));
    }

    [Fact]
    public async Task StatusClaimRecoversAnUnleasedActiveViewerAndRejectsAnotherSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var identity = GetRequiredService<VitreumIdentityService>();
        var firstSession = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        var secondSession = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        bridge.Current = new(
            "reauth_required",
            true,
            true,
            "vitreum_expected",
            "/vitreum-browser-projection/recovered");
        var lease = new VitreumBrowserProjectionLease();
        var first = CreateController(firstSession, lease);
        var second = CreateController(secondSession, lease);

        var recovered = await first.GetStatus(cancellationToken);
        Assert.Equal(
            "/vitreum-browser-projection/recovered",
            Assert.IsType<VitreumBrowserStatus>(recovered.Value).ProjectionPath);
        Assert.True(
            lease.Authorize(
                principal,
                firstSession,
                "/vitreum-browser-projection/recovered"));

        var conflict = await second.GetStatus(cancellationToken);
        var conflictResult = Assert.IsType<ObjectResult>(conflict.Result);
        Assert.Equal(StatusCodes.Status409Conflict, conflictResult.StatusCode);
        Assert.False(
            lease.Authorize(
                principal,
                secondSession,
                "/vitreum-browser-projection/recovered"));

        var startCallsBefore = bridge.StartCalls;
        var blockedStart = await second.Start(
            new VitreumBrowserStartRequest(390, 844),
            cancellationToken);
        var blockedResult = Assert.IsType<ObjectResult>(blockedStart.Result);
        Assert.Equal(StatusCodes.Status409Conflict, blockedResult.StatusCode);
        Assert.Equal(startCallsBefore, bridge.StartCalls);
    }

    [Fact]
    public async Task LogoutStopsTheBrowserAndRevokesItsProjectionLease()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var identity = GetRequiredService<VitreumIdentityService>();
        var sessionId = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        var lease = GetRequiredService<VitreumBrowserProjectionLease>();
        Assert.True(lease.Claim(principal, sessionId, "/vitreum-browser-projection/ending"));
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        http.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={sessionId:N}";
        var controller = new VitreumSessionController(
            identity,
            GetRequiredService<VitreumRequestSession>(),
            GetRequiredService<IEnumerable<IVitreumSessionEndHandler>>(),
            NullLogger<VitreumSessionController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };

        await controller.Logout(cancellationToken);

        Assert.Equal(1, bridge.StopCalls);
        Assert.False(
            lease.Authorize(
                principal,
                sessionId,
                "/vitreum-browser-projection/ending"));
        Assert.Null(await identity.ResolveSessionAsync(sessionId, cancellationToken));
    }

    private VitreumBrowserController CreateController(
        Guid sessionId,
        VitreumBrowserProjectionLease lease)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={sessionId:N}";
        return new VitreumBrowserController(
            GetRequiredService<IVitreumBrowserService>(),
            GetRequiredService<VitreumRequestSession>(),
            lease)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
    }

    private async Task<VitreumPrincipal> CreateConnectedPrincipalAsync(
        string username,
        CancellationToken cancellationToken)
    {
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());
        var principal = await identity.CreateUserAsync(cancellationToken);

        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        await connections.PrepareAsync(principal, cancellationToken);
        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, username, true);
        await connections.CompleteAsync(
            principal,
            profileId,
            accountId,
            cancellationToken);

        return principal;
    }
}
