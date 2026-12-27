using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Autofac;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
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

    internal string? StatusProfileId { get; private set; }

    internal string? StatusExpectedPlatformUserId { get; private set; }

    internal string? SourceId { get; private set; }

    internal string? StatusSourceId { get; private set; }

    internal int StopCalls { get; private set; }

    internal int DisconnectCalls { get; private set; }

    internal string? DisconnectExpectedPlatformUserId { get; private set; }

    internal VitreumBrowserBridgeStatus Current { get; set; } =
        new("not_started", false, false, null);

    internal VitreumBrowserBridgeStatus StartResponse { get; set; } =
        new("reauth_required", true, true, null, "/vitreum-browser-projection/test");

    internal int StartCalls { get; private set; }

    internal int StatusCalls { get; private set; }

    internal TaskCompletionSource<bool>? StartEntered { get; set; }

    internal TaskCompletionSource<bool>? StartGate { get; set; }

    public async Task<VitreumBrowserBridgeStatus> StartAsync(
        string profileId,
        string? expectedUsername,
        string? expectedPlatformUserId,
        string mode,
        VitreumBrowserDeviceDescriptor? deviceDescriptor = null,
        string? sourceId = null,
        CancellationToken cancellationToken = default)
    {
        StartCalls++;
        StartedProfileId = profileId;
        ExpectedUsername = expectedUsername;
        ExpectedPlatformUserId = expectedPlatformUserId;
        SourceId = sourceId;
        StartEntered?.TrySetResult(true);
        if (StartGate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }
        return StartResponse;
    }

    public Task<VitreumBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string? expectedPlatformUserId = null,
        string? sourceId = null,
        CancellationToken cancellationToken = default)
    {
        StatusCalls++;
        StatusProfileId = profileId;
        StatusExpectedPlatformUserId = expectedPlatformUserId;
        StatusSourceId = sourceId;
        return Task.FromResult(Current);
    }

    public Task<VitreumBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        StopCalls++;
        Current = new("closed", false, true, null);
        return Task.FromResult(Current);
    }

    public Task<VitreumBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        DisconnectCalls++;
        DisconnectExpectedPlatformUserId = expectedPlatformUserId;
        Current = new("closed", false, true, null);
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
    public async Task StartWorksWithoutConnectedInstagramAndUsesPendingProfile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());

        var status = await browser.StartAsync(principal, cancellationToken);

        Assert.Equal("reauth_required", status.State);
        Assert.True(status.ViewerActive);
        Assert.True(status.ProfileStored);
        Assert.Equal($"{principal.UserId:N}.unverified", bridge.StartedProfileId);
        Assert.Null(bridge.ExpectedUsername);
        Assert.Null(bridge.ExpectedPlatformUserId);
        Assert.False(string.IsNullOrWhiteSpace(bridge.SourceId));
        Assert.Equal("unchecked", status.AdvancedState);
        Assert.False(status.Active);
        Assert.False(status.HasProfile);
        Assert.Equal(AdvancedStatusMessages.Unchecked, status.Message);
    }

    [Fact]
    public async Task FirstSuccessfulLoginCreatesActiveProfileAndUsesCanonicalProfileNext()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        const string nativeId = "23634762195";
        var reference = $"{principal.UserId:N}/account_{nativeId}";
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "vitreum_expected",
            null,
            nativeId,
            "vitreum_expected",
            reference,
            "start-check");

        var status = await browser.StartAsync(principal, cancellationToken);

        Assert.Equal($"{principal.UserId:N}.unverified", bridge.StartedProfileId);
        Assert.Equal("vitreum_expected", bridge.ExpectedUsername);
        Assert.Null(bridge.ExpectedPlatformUserId);
        Assert.Equal("authenticated", status.State);
        Assert.Equal("active", status.AdvancedState);
        Assert.True(status.Active);
        Assert.True(status.HasProfile);
        Assert.Equal("vitreum_expected", status.DisplayName);
        Assert.Null(status.Message);

        bridge.Current = new(
            "authenticated",
            false,
            true,
            null,
            null,
            nativeId,
            "vitreum_expected",
            reference);
        var checkedStatus = await browser.CheckAsync(principal, cancellationToken);

        Assert.Equal($"{principal.UserId:N}.account_{nativeId}", bridge.StatusProfileId);
        Assert.Equal(nativeId, bridge.StatusExpectedPlatformUserId);
        Assert.False(string.IsNullOrWhiteSpace(bridge.StatusSourceId));
        Assert.Equal("active", checkedStatus.AdvancedState);
        Assert.True(checkedStatus.Active);
    }

    [Fact]
    public async Task MismatchDeactivatesAdvancedButKeepsInstagramConnection()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "provider_account",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        const string nativeId = "23634762195";
        await MapNativeIdentityAsync(principal, "provider-native-other", cancellationToken);
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "browser_account",
            null,
            nativeId,
            "browser_account",
            $"{principal.UserId:N}/account_{nativeId}",
            "first-login");

        var status = await browser.StartAsync(principal, cancellationToken);
        var instagram = await GetRequiredService<IInstagramConnectionService>()
            .GetStatusAsync(principal, cancellationToken);

        Assert.Equal("mismatch", status.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.Mismatch, status.Message);
        Assert.False(status.Active);
        Assert.True(status.HasProfile);
        Assert.Equal("browser_account", status.DisplayName);
        Assert.Equal("connected", instagram.State);
        Assert.Equal("provider_account", instagram.Username);
    }

    [Fact]
    public async Task DeactivationStopsRuntimeAndRetainsSavedProfileAndProvider()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        const string nativeId = "23634762195";
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "vitreum_expected",
            null,
            nativeId,
            "vitreum_expected",
            $"{principal.UserId:N}/account_{nativeId}",
            "first-login");
        await browser.StartAsync(principal, cancellationToken);

        var disconnected = await browser.DisconnectAsync(principal, cancellationToken);
        var instagram = await GetRequiredService<IInstagramConnectionService>()
            .GetStatusAsync(principal, cancellationToken);

        Assert.Equal(1, bridge.StopCalls);
        Assert.Equal(0, bridge.DisconnectCalls);
        Assert.Equal("closed", disconnected.State);
        Assert.False(disconnected.ViewerActive);
        Assert.True(disconnected.ProfileStored);
        Assert.Equal("inactive", disconnected.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.Inactive, disconnected.Message);
        Assert.False(disconnected.Active);
        Assert.True(disconnected.HasProfile);
        Assert.Equal("vitreum_expected", disconnected.DisplayName);
        Assert.Equal("connected", instagram.State);
    }

    [Fact]
    public async Task ProviderDisconnectDoesNotResetManuallyInactiveAdvanced()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        const string nativeId = "23634762195";
        var reference = $"{principal.UserId:N}/account_{nativeId}";
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "vitreum_expected",
            null,
            nativeId,
            "vitreum_expected",
            reference,
            "first-login");
        await browser.StartAsync(principal, cancellationToken);
        await browser.DisconnectAsync(principal, cancellationToken);
        await connections.DisconnectAsync(principal, cancellationToken);
        bridge.Current = new(
            "not_started",
            false,
            true,
            null,
            null,
            nativeId,
            "vitreum_expected",
            reference);

        var instagram = await connections.GetStatusAsync(principal, cancellationToken);
        var advanced = await browser.GetStatusAsync(principal, cancellationToken);

        Assert.Equal(0, bridge.StatusCalls);
        Assert.Equal("disconnected", instagram.State);
        Assert.Equal(AdvancedStatusMessages.AccountInactive, instagram.Message);
        Assert.Equal("inactive", advanced.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.Inactive, advanced.Message);
        Assert.False(advanced.Active);
        Assert.True(advanced.HasProfile);
    }

    [Fact]
    public async Task ProviderDisconnectKeepsActiveAdvancedIndependent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        const string nativeId = "23634762195";
        var reference = $"{principal.UserId:N}/account_{nativeId}";
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "vitreum_expected",
            null,
            nativeId,
            "vitreum_expected",
            reference,
            "first-login");
        var started = await browser.StartAsync(principal, cancellationToken);
        await connections.DisconnectAsync(principal, cancellationToken);
        bridge.Current = new(
            "authenticated",
            false,
            true,
            null,
            null,
            nativeId,
            "vitreum_expected",
            reference);

        var instagram = await connections.GetStatusAsync(principal, cancellationToken);
        var advanced = await browser.GetStatusAsync(principal, cancellationToken);

        Assert.Equal("active", started.AdvancedState);
        Assert.Equal(0, bridge.StatusCalls);
        Assert.Equal("disconnected", instagram.State);
        Assert.Equal(AdvancedStatusMessages.AccountInactive, instagram.Message);
        Assert.Equal("active", advanced.AdvancedState);
        Assert.Null(advanced.Message);
        Assert.True(advanced.Active);
        Assert.True(advanced.HasProfile);
        Assert.Equal("vitreum_expected", advanced.DisplayName);
    }

    [Fact]
    public async Task WrongAccountWithoutConnectedAccountUsesSelectedProfileRecovery()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        const string nativeId = "23634762195";
        var reference = $"{principal.UserId:N}/account_{nativeId}";
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "selected_account",
            null,
            nativeId,
            "selected_account",
            reference,
            "first-login");
        await browser.StartAsync(principal, cancellationToken);
        bridge.Current = new(
            "wrong_account",
            false,
            true,
            null,
            null,
            nativeId,
            "selected_account",
            reference,
            "wrong-selected-check");

        var wrong = await browser.CheckAsync(principal, cancellationToken);

        Assert.Equal("wrong_account", wrong.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.WrongAccountSelected, wrong.Message);
        Assert.False(wrong.Active);
        Assert.True(wrong.HasProfile);
        Assert.Equal("selected_account", wrong.DisplayName);
        Assert.Equal($"{principal.UserId:N}.account_{nativeId}", bridge.StatusProfileId);
    }

    [Fact]
    public async Task NativeWrongAccountAndGenericReauthReasonsPersist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());
        var advanced = GetRequiredService<IAdvancedProfileService>();
        const string nativeId = "23634762195";
        var reference = $"{principal.UserId:N}/account_{nativeId}";
        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "vitreum_expected",
            null,
            nativeId,
            "vitreum_expected",
            reference,
            "first-login");
        await browser.StartAsync(principal, cancellationToken);
        bridge.Current = new(
            "wrong_account",
            false,
            true,
            null,
            null,
            nativeId,
            "vitreum_expected",
            reference,
            "wrong-account-check");

        var wrong = await browser.CheckAsync(principal, cancellationToken);

        Assert.Equal("wrong_account", wrong.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.WrongAccountConnected, wrong.Message);
        Assert.Equal("wrong_account", wrong.State);
        Assert.False(wrong.Active);
        var wrongContext = await advanced.GetContextAsync(principal, cancellationToken);
        Assert.Equal(AdvancedCheckStates.WrongAccount, wrongContext.SelectedProfile!.CheckState);
        Assert.Equal("wrong_account", wrongContext.SelectedProfile.CheckReason);
        Assert.Equal("wrong-account-check", wrongContext.SelectedProfile.CheckSourceId);
        Assert.NotNull(wrongContext.SelectedProfile.CheckedAt);

        bridge.StartResponse = new(
            "authenticated",
            false,
            true,
            "vitreum_expected",
            null,
            nativeId,
            "vitreum_expected",
            reference,
            "recovery-check");
        await browser.StartAsync(principal, cancellationToken);
        bridge.Current = new(
            "reauth_required",
            true,
            true,
            null,
            "/vitreum-browser-projection/test",
            null,
            null,
            null,
            "reauth-check");

        var reauth = await browser.CheckAsync(principal, cancellationToken);

        Assert.Equal("temporary_unknown", reauth.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.ReauthRequired, reauth.Message);
        Assert.False(reauth.Active);
        var reauthContext = await advanced.GetContextAsync(principal, cancellationToken);
        Assert.Equal(AdvancedCheckStates.TemporaryUnknown, reauthContext.SelectedProfile!.CheckState);
        Assert.Equal("reauth_required", reauthContext.SelectedProfile.CheckReason);
        Assert.Equal("reauth-check", reauthContext.SelectedProfile.CheckSourceId);
        Assert.NotNull(reauthContext.SelectedProfile.CheckedAt);
    }

    [Fact]
    public async Task NativeChecksAreIdempotentRejectStaleEvidenceAndHonorSelectionGuard()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var advanced = GetRequiredService<IAdvancedProfileService>();
        var early = DateTimeOffset.UtcNow.AddMinutes(-5);
        var late = DateTimeOffset.UtcNow.AddMinutes(-1);

        var initial = await advanced.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                "check-1",
                "authenticated",
                "valid",
                early,
                null,
                "23634762195",
                "expected_account",
                null,
                true),
            cancellationToken);
        var selectedId = (await advanced.GetContextAsync(principal, cancellationToken))
            .SelectedProfile!.Id;

        var duplicate = await advanced.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                "check-1",
                "challenge",
                "challenge_required",
                late,
                null,
                "23634762195",
                "expected_account",
                selectedId,
                false),
            cancellationToken);
        var challenged = await advanced.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                "check-2",
                "challenge",
                "challenge_required",
                late,
                null,
                "23634762195",
                "expected_account",
                selectedId,
                false),
            cancellationToken);
        var stale = await advanced.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                "check-3",
                "wrong_account",
                "wrong_account",
                early,
                null,
                "23634762195",
                "expected_account",
                selectedId,
                false),
            cancellationToken);
        var rejectedSwitch = await advanced.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                "check-4",
                "authenticated",
                "valid",
                late.AddMinutes(1),
                $"{principal.UserId:N}/account_999",
                "999",
                "other_account",
                Guid.NewGuid(),
                false),
            cancellationToken);
        var switched = await advanced.RecordNativeCheckAsync(
            principal,
            new AdvancedNativeCheck(
                "check-5",
                "authenticated",
                "valid",
                late.AddMinutes(2),
                $"{principal.UserId:N}/account_999",
                "999",
                "other_account",
                selectedId,
                true),
            cancellationToken);

        Assert.True(initial.Active);
        Assert.Equal("active", duplicate.State);
        Assert.Equal("challenge", challenged.State);
        Assert.Equal("challenge", stale.State);
        Assert.Equal("challenge", rejectedSwitch.State);
        Assert.Equal("active", switched.State);
        Assert.Equal("999", switched.VerifiedInstagramUserId);
        Assert.Equal("other_account", switched.DisplayName);
    }

    [Fact]
    public async Task ProviderConnectionDoesNotInferInstagramNativeIdentity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var binding = await GetBindingAsync(principal, cancellationToken);

        Assert.Equal(ProviderApiKeyDefaults.Provider, binding.NativeIdentityNamespace);
        Assert.Null(binding.VerifiedNativeAccountId);
        Assert.False(string.IsNullOrWhiteSpace(binding.PlatformUserId));
    }

    [Fact]
    public async Task ReadOnlyStatusUsesPersistedEvidenceWithoutProbingTheBrowser()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var browser = GetRequiredService<IVitreumBrowserService>();
        var bridge = Assert.IsType<FakeVitreumBrowserBridge>(
            GetRequiredService<IVitreumBrowserBridge>());

        var status = await browser.GetStatusAsync(principal, cancellationToken);

        Assert.Equal(0, bridge.StatusCalls);
        Assert.Equal("not_started", status.State);
        Assert.False(status.ViewerActive);
        Assert.Equal("unchecked", status.AdvancedState);
        Assert.Equal(AdvancedStatusMessages.Unchecked, status.Message);
        Assert.False(status.Active);
        Assert.False(status.HasProfile);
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
        var pending = controller.Start(null, requestCancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        await requestCancellation.CancelAsync();
        gate.SetResult(true);

        var result = await pending.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        var status = Assert.IsType<VitreumBrowserStatus>(result.Value);
        Assert.True(status.ViewerActive);
        Assert.Equal("/vitreum-browser-projection/test", status.ProjectionPath);
        Assert.True(
            lease.Authorize(
                principal,
                "/vitreum-browser-projection/test"));
    }

    [Fact]
    public async Task MultipleTabsShareOneProjectionAndStartIdempotently()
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
            "/vitreum-browser-projection/shared");
        var lease = new VitreumBrowserProjectionLease();
        var first = CreateController(firstSession, lease);
        var second = CreateController(secondSession, lease);

        var firstStatus = await first.GetStatus(cancellationToken);
        var secondStatus = await second.GetStatus(cancellationToken);

        Assert.Null(Assert.IsType<VitreumBrowserStatus>(firstStatus.Value).ProjectionPath);
        Assert.Null(Assert.IsType<VitreumBrowserStatus>(secondStatus.Value).ProjectionPath);
        Assert.Equal(0, bridge.StatusCalls);

        firstStatus = await first.Check(cancellationToken);
        secondStatus = await second.Check(cancellationToken);

        Assert.Equal(
            "/vitreum-browser-projection/shared",
            Assert.IsType<VitreumBrowserStatus>(firstStatus.Value).ProjectionPath);
        Assert.Equal(
            "/vitreum-browser-projection/shared",
            Assert.IsType<VitreumBrowserStatus>(secondStatus.Value).ProjectionPath);
        Assert.True(lease.Authorize(principal, "/vitreum-browser-projection/shared"));

        var startCallsBefore = bridge.StartCalls;
        var sharedStart = await second.Start(null, cancellationToken);
        var started = Assert.IsType<VitreumBrowserStatus>(sharedStart.Value);
        Assert.True(started.ViewerActive);
        Assert.Equal(startCallsBefore + 1, bridge.StartCalls);
        Assert.True(lease.Authorize(principal, "/vitreum-browser-projection/test"));

        var stopped = await first.Stop(cancellationToken);
        var stoppedStatus = Assert.IsType<VitreumBrowserStatus>(stopped.Value);
        Assert.False(stoppedStatus.ViewerActive);
        Assert.Equal(1, bridge.StopCalls);
        Assert.False(lease.Authorize(principal, "/vitreum-browser-projection/shared"));
        Assert.False(lease.Authorize(principal, "/vitreum-browser-projection/test"));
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
        lease.Claim(principal, "/vitreum-browser-projection/ending");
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

    private async Task MapNativeIdentityAsync(
        VitreumPrincipal principal,
        string nativeId,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(principal.TenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(
            requiresNew: true,
            isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>()
            .GetDbContextAsync();
        var binding = await db.AccountBindings.SingleAsync(
            account => account.TenantId == principal.TenantId &&
                       account.OwnerUserId == principal.UserId,
            cancellationToken);
        binding.RecordVerifiedNativeIdentity(ProviderApiKeyDefaults.Platform, nativeId);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private async Task<AccountBinding> GetBindingAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(principal.TenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(isTransactional: false);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>()
            .GetDbContextAsync();
        var binding = await db.AccountBindings.AsNoTracking().SingleAsync(
            account => account.TenantId == principal.TenantId &&
                       account.OwnerUserId == principal.UserId,
            cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return binding;
    }
}
