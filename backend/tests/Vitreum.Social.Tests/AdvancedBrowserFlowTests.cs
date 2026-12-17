using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(SocialTestModule))]
public sealed class AdvancedSocialTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Replace(
            ServiceDescriptor.Singleton<IAdvancedBrowserBridge, FakeAdvancedBrowserBridge>());
    }
}

internal sealed class FakeAdvancedBrowserBridge : IAdvancedBrowserBridge
{
    internal string? StartedProfileId { get; private set; }

    internal string? ExpectedUsername { get; private set; }

    internal string? ExpectedPlatformUserId { get; private set; }

    internal string? StatusExpectedPlatformUserId { get; private set; }

    internal AdvancedViewerInput? LastInput { get; private set; }

    internal int StopCalls { get; private set; }

    internal int DisconnectCalls { get; private set; }

    internal string? DisconnectExpectedPlatformUserId { get; private set; }

    internal AdvancedBrowserBridgeStatus Current { get; set; } =
        new("not_started", false, false, null);

    public Task<AdvancedBrowserBridgeStatus> StartAsync(
        string profileId,
        string expectedUsername,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        StartedProfileId = profileId;
        ExpectedUsername = expectedUsername;
        ExpectedPlatformUserId = expectedPlatformUserId;
        Current = new("reauth_required", true, true, expectedUsername);
        return Task.FromResult(Current);
    }

    public Task<AdvancedBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        StatusExpectedPlatformUserId = expectedPlatformUserId;
        return Task.FromResult(Current);
    }

    public Task<byte[]> GetFrameAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Encoding.UTF8.GetBytes("viewer-frame"));
    }

    public async Task CopyStreamAsync(
        string profileId,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        var bytes = Encoding.UTF8.GetBytes("viewer-stream");
        await destination.WriteAsync(bytes, cancellationToken);
    }

    public Task<AdvancedBrowserBridgeStatus> SendInputAsync(
        string profileId,
        AdvancedViewerInput input,
        CancellationToken cancellationToken = default)
    {
        LastInput = input;
        return Task.FromResult(Current);
    }

    public Task<AdvancedBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        StopCalls++;
        Current = new("closed", false, true, ExpectedUsername);
        return Task.FromResult(Current);
    }

    public Task<AdvancedBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        DisconnectCalls++;
        DisconnectExpectedPlatformUserId = expectedPlatformUserId;
        Current = new("not_started", false, true, ExpectedUsername);
        return Task.FromResult(Current);
    }
}

[Collection("Social integration")]
public sealed class AdvancedBrowserFlowTests : AbpIntegratedTest<AdvancedSocialTestModule>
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
        var advanced = GetRequiredService<IAdvancedBrowserService>();
        var bridge = Assert.IsType<FakeAdvancedBrowserBridge>(
            GetRequiredService<IAdvancedBrowserBridge>());

        var status = await advanced.StartAsync(principal, cancellationToken);

        Assert.Equal("reauth_required", status.State);
        Assert.True(status.ViewerActive);
        Assert.True(status.ProfileStored);
        Assert.Equal($"tenant-{principal.TenantId:N}", bridge.StartedProfileId);
        Assert.Equal("vitreum_expected", bridge.ExpectedUsername);
        Assert.NotNull(bridge.ExpectedPlatformUserId);
        Assert.StartsWith("instagram-", bridge.ExpectedPlatformUserId);
    }

    [Fact]
    public async Task StartRequiresHealthyOfficialInstagramBinding()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var advanced = GetRequiredService<IAdvancedBrowserService>();

        var exception = await Assert.ThrowsAsync<BusinessException>(
            () => advanced.StartAsync(principal, cancellationToken));

        Assert.Equal("social.advanced_official_required", exception.Code);
    }

    [Fact]
    public async Task ViewerStateFrameInputAndStopStayBehindTheSameBridge()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(
            "vitreum_expected",
            cancellationToken);
        var advanced = GetRequiredService<IAdvancedBrowserService>();
        var bridge = Assert.IsType<FakeAdvancedBrowserBridge>(
            GetRequiredService<IAdvancedBrowserBridge>());

        await advanced.StartAsync(principal, cancellationToken);
        bridge.Current = new("challenge_required", true, true, "vitreum_expected");

        var status = await advanced.GetStatusAsync(principal, cancellationToken);
        var frame = await advanced.GetFrameAsync(principal, cancellationToken);
        await using var streamed = new MemoryStream();
        await advanced.StreamFramesAsync(principal, streamed, cancellationToken);
        var input = new AdvancedViewerInput(
            "key",
            "down",
            Key: "a",
            Code: "KeyA",
            Text: "a");
        await advanced.SendInputAsync(principal, input, cancellationToken);
        var stopped = await advanced.StopAsync(principal, cancellationToken);

        Assert.Equal("challenge_required", status.State);
        Assert.Equal(bridge.ExpectedPlatformUserId, bridge.StatusExpectedPlatformUserId);
        Assert.Equal("viewer-frame", Encoding.UTF8.GetString(frame));
        Assert.Equal("viewer-stream", Encoding.UTF8.GetString(streamed.ToArray()));
        Assert.Equal(input, bridge.LastInput);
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
        var advanced = GetRequiredService<IAdvancedBrowserService>();
        var bridge = Assert.IsType<FakeAdvancedBrowserBridge>(
            GetRequiredService<IAdvancedBrowserBridge>());

        await advanced.StartAsync(principal, cancellationToken);
        var disconnected = await advanced.DisconnectAsync(principal, cancellationToken);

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
        var advanced = GetRequiredService<IAdvancedBrowserService>();

        var exception = await Assert.ThrowsAsync<BusinessException>(
            () => advanced.DisconnectAsync(principal, cancellationToken));

        Assert.Equal("social.advanced_official_required", exception.Code);
    }

    [Fact]
    public void ViewerApiHasNoCredentialFieldsAndDisablesAuditing()
    {
        var names = typeof(AdvancedViewerInput)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(names, name =>
            name.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("username", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("otp", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("challenge", StringComparison.OrdinalIgnoreCase));

        Assert.NotEmpty(
            typeof(AdvancedBrowserController)
                .GetCustomAttributes(typeof(DisableAuditingAttribute), inherit: true));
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
