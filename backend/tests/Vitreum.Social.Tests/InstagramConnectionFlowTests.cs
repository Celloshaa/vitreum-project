using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(VitreumSocialModule), typeof(AbpAutofacModule))]
public sealed class SocialTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings__Default is required for Social integration tests.");
        }

        Configure<AbpDbConnectionOptions>(options =>
        {
            options.ConnectionStrings.Default = connectionString;
        });

        context.Services.Replace(
            ServiceDescriptor.Singleton<IInstagramProviderConnectionPort, FakeInstagramProvider>());
        context.Services.Replace(
            ServiceDescriptor.Singleton(new ZernioWebhookContract("test-webhook-secret")));
    }
}

internal sealed record FakeConnectRequest(
    string ProfileId,
    string RedirectUrl,
    string? ReconnectAccountId,
    string? ExpectedPlatformUserId);

internal sealed class FakeInstagramProvider : IInstagramProviderConnectionPort
{
    internal Dictionary<(string ProfileId, string AccountId), InstagramConnectedAccount> Accounts { get; } = [];

    internal List<FakeConnectRequest> ConnectRequests { get; } = [];

    internal List<string> DisconnectRequests { get; } = [];

    internal string ProfileIdToCreate { get; set; } = $"profile-{Guid.NewGuid():N}";

    internal string? CreateProfileFailureCode { get; set; }

    internal int CreateProfileCalls { get; private set; }

    internal string? LastProfileName { get; private set; }

    internal string? LastProfileIdempotencyKey { get; private set; }

    internal Dictionary<string, InstagramConnectionSession> Sessions { get; } = [];
    internal List<string> SessionWrites { get; } = [];
    public InstagramConnectionSession StartInstagramConnection(string profileId, string redirectUrl, string? reconnectAccountId,
        string? expectedPlatformUserId, InstagramConnectionOptions options)
    {
        var url = GetInstagramAuthorizationUrl(profileId, redirectUrl, reconnectAccountId, expectedPlatformUserId);
        var session = new InstagramConnectionSession($"conn-{Guid.NewGuid():N}", profileId, "awaiting_authorization", url,
            [], [], null, null, "2026-12-14T00:00:00Z", "2026-12-14T03:00:00Z");
        Sessions[session.Id] = session;
        return session;
    }
    public InstagramConnectionSession ReadInstagramConnection(string profileId, string connectionId)
    {
        var session = Sessions[connectionId];
        if (session.ProfileId != profileId) throw new SocialProviderException("connection_scope_mismatch");
        return session;
    }
    public InstagramConnectionSession SelectInstagramConnection(string profileId, string connectionId, IReadOnlyList<string> optionIds)
    {
        var session = ReadInstagramConnection(profileId, connectionId);
        SessionWrites.Add(connectionId);
        return session;
    }
    public InstagramConnectionSession SubmitInstagramConnectionCode(string profileId, string connectionId, string code, string state)
    {
        var session = ReadInstagramConnection(profileId, connectionId);
        SessionWrites.Add(connectionId);
        return session;
    }

    public string CreateProfile(string name, string idempotencyKey)
    {
        if (CreateProfileFailureCode is not null)
        {
            throw new SocialProviderException(CreateProfileFailureCode);
        }

        CreateProfileCalls++;
        LastProfileName = name;
        LastProfileIdempotencyKey = idempotencyKey;
        return ProfileIdToCreate;
    }

    public string GetInstagramAuthorizationUrl(
        string profileId,
        string redirectUrl,
        string? reconnectAccountId,
        string? expectedPlatformUserId)
    {
        ConnectRequests.Add(new FakeConnectRequest(
            profileId,
            redirectUrl,
            reconnectAccountId,
            expectedPlatformUserId));

        return "https://zernio.com/connect/test";
    }

    public InstagramConnectedAccount? GetInstagramAccount(string profileId, string accountId)
    {
        return Accounts.GetValueOrDefault((profileId, accountId));
    }

    public void DisconnectAccount(string accountId)
    {
        DisconnectRequests.Add(accountId);
    }
}

[Collection("Social integration")]
public sealed class InstagramConnectionFlowTests : AbpIntegratedTest<SocialTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task SessionWritesAreTenantScopedAndBindingRequiresProviderConfirmedHealthyIdentity()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());
        var owner = await identity.CreateUserAsync(ct);
        var other = await identity.CreateUserAsync(ct);
        fake.ProfileIdToCreate = $"profile-owner-{Guid.NewGuid():N}";
        var prepared = await connections.PrepareAsync(owner, ct);
        var session = fake.Sessions[prepared.ConnectionId!];
        fake.ProfileIdToCreate = $"profile-other-{Guid.NewGuid():N}";
        await connections.PrepareAsync(other, ct);
        await Assert.ThrowsAsync<BusinessException>(() => connections.SelectSessionAsync(other, session.Id, new(["option"]), ct));
        await Assert.ThrowsAsync<BusinessException>(() => connections.SubmitSessionCodeAsync(other, session.Id, new("test-code", "test-state"), ct));
        Assert.Empty(fake.SessionWrites);
        await connections.GetSessionAsync(owner, session.Id, ct);
        await connections.SelectSessionAsync(owner, session.Id, new(["option"]), ct);
        await connections.SubmitSessionCodeAsync(owner, session.Id, new("test-code", "test-state"), ct);
        Assert.Equal(2, fake.SessionWrites.Count);
        await Assert.ThrowsAsync<BusinessException>(() => connections.BindSessionAsync(owner, session.Id, "account", ct));
        fake.Sessions[session.Id] = session with { Status = "connected", AccountIds = ["account"] };
        await Assert.ThrowsAsync<BusinessException>(() => connections.BindSessionAsync(owner, session.Id, "unlisted", ct));
        fake.Accounts[(session.ProfileId, "account")] = new("account", "expected-user", "vitreum_test", true);
        Assert.Equal("connected", (await connections.BindSessionAsync(owner, session.Id, "account", ct)).State);
    }

    [Fact]
    public async Task FirstConnectBindsOnlyVerifiedHealthyAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        var prepared = await connections.PrepareAsync(principal, cancellationToken);

        Assert.Equal("https://zernio.com/connect/test", prepared.AuthorizationUrl);
        Assert.Equal(1, fake.CreateProfileCalls);
        Assert.Equal($"Vitreum {principal.TenantId:N}", fake.LastProfileName);
        Assert.Equal($"vitreum-profile:{principal.TenantId:N}", fake.LastProfileIdempotencyKey);
        var firstConnect = Assert.Single(fake.ConnectRequests);
        Assert.Equal(profileId, firstConnect.ProfileId);
        Assert.Equal("https://vitreum-dev.7x0.ir/instagram/callback", firstConnect.RedirectUrl);
        Assert.Null(firstConnect.ReconnectAccountId);
        Assert.Null(firstConnect.ExpectedPlatformUserId);

        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "vitreum_test", true);

        var connected = await connections.CompleteAsync(
            principal,
            profileId,
            accountId,
            cancellationToken);

        Assert.Equal("connected", connected.State);
        Assert.Equal("vitreum_test", connected.Username);

        var currentTenant = GetRequiredService<ICurrentTenant>();
        var unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var dbProvider = GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>();
            var db = await dbProvider.GetDbContextAsync();
            var binding = await db.InstagramAccounts.SingleAsync(cancellationToken);

            Assert.Equal(profileId, binding.ProviderProfileId);
            Assert.Equal(accountId, binding.ProviderAccountId);
            Assert.Equal(platformUserId, binding.PlatformUserId);
            Assert.True(binding.Connected);
            Assert.Empty(await db.ConnectAttempts.ToListAsync(cancellationToken));

            await uow.CompleteAsync(cancellationToken);
        }

        var status = await connections.GetStatusAsync(principal, cancellationToken);
        Assert.Equal("connected", status.State);
        Assert.Equal("vitreum_test", status.Username);

        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "renamed_handle", false);

        status = await connections.GetStatusAsync(principal, cancellationToken);
        Assert.Equal("needs_reconnect", status.State);
        Assert.Null(status.Username);
    }

    [Fact]
    public async Task ExistingHealthyAccountCanBeRecoveredWithoutProviderMutation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "vitreum_1", true);

        var recovered = await connections.RecoverExistingAsync(
            principal,
            profileId,
            accountId,
            platformUserId,
            cancellationToken);

        Assert.Equal("connected", recovered.State);
        Assert.Equal("vitreum_1", recovered.Username);
        Assert.Equal(0, fake.CreateProfileCalls);
        Assert.Empty(fake.ConnectRequests);
        Assert.Empty(fake.DisconnectRequests);

        var currentTenant = GetRequiredService<ICurrentTenant>();
        var unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var dbProvider = GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>();
            var db = await dbProvider.GetDbContextAsync();
            var binding = await db.InstagramAccounts.SingleAsync(cancellationToken);

            Assert.Equal(profileId, binding.ProviderProfileId);
            Assert.Equal(accountId, binding.ProviderAccountId);
            Assert.Equal(platformUserId, binding.PlatformUserId);
            Assert.True(binding.Connected);
            Assert.Empty(await db.ConnectAttempts.ToListAsync(cancellationToken));
            await uow.CompleteAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task RecoveryRejectsWrongStablePlatformIdentity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "vitreum_1", true);

        var mismatch = await Assert.ThrowsAsync<BusinessException>(() =>
            connections.RecoverExistingAsync(
                principal,
                profileId,
                accountId,
                $"wrong-{Guid.NewGuid():N}",
                cancellationToken));

        Assert.Equal("social.account_mismatch", mismatch.Code);
        Assert.Equal(0, fake.CreateProfileCalls);
        Assert.Empty(fake.ConnectRequests);
        Assert.Empty(fake.DisconnectRequests);
    }

    [Fact]
    public async Task RecoveryRebindsChangedProviderAccountForSameStableIdentity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        var firstProfileId = $"profile-{Guid.NewGuid():N}";
        var firstAccountId = $"account-{Guid.NewGuid():N}";
        fake.Accounts[(firstProfileId, firstAccountId)] =
            new InstagramConnectedAccount(firstAccountId, platformUserId, "vitreum_1", true);
        await connections.RecoverExistingAsync(
            principal,
            firstProfileId,
            firstAccountId,
            platformUserId,
            cancellationToken);

        fake.Accounts.Remove((firstProfileId, firstAccountId));
        var secondProfileId = $"profile-{Guid.NewGuid():N}";
        var secondAccountId = $"account-{Guid.NewGuid():N}";
        fake.Accounts[(secondProfileId, secondAccountId)] =
            new InstagramConnectedAccount(secondAccountId, platformUserId, "vitreum_1_renamed", true);

        var recovered = await connections.RecoverExistingAsync(
            principal,
            secondProfileId,
            secondAccountId,
            platformUserId,
            cancellationToken);

        Assert.Equal("connected", recovered.State);
        Assert.Equal("vitreum_1_renamed", recovered.Username);
        Assert.Equal(0, fake.CreateProfileCalls);
        Assert.Empty(fake.ConnectRequests);
        Assert.Empty(fake.DisconnectRequests);

        var currentTenant = GetRequiredService<ICurrentTenant>();
        var unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var dbProvider = GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>();
            var db = await dbProvider.GetDbContextAsync();
            var binding = await db.InstagramAccounts.SingleAsync(cancellationToken);

            Assert.Equal(secondProfileId, binding.ProviderProfileId);
            Assert.Equal(secondAccountId, binding.ProviderAccountId);
            Assert.Equal(platformUserId, binding.PlatformUserId);
            Assert.True(binding.Connected);
            await uow.CompleteAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task RecoveryCannotBindProviderIdentityAcrossTenants()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "vitreum_1", true);

        var first = await identity.CreateUserAsync(cancellationToken);
        await connections.RecoverExistingAsync(
            first,
            profileId,
            accountId,
            platformUserId,
            cancellationToken);

        var second = await identity.CreateUserAsync(cancellationToken);
        var conflict = await Assert.ThrowsAsync<BusinessException>(() =>
            connections.RecoverExistingAsync(
                second,
                profileId,
                accountId,
                platformUserId,
                cancellationToken));

        Assert.Equal("social.account_already_bound", conflict.Code);
        Assert.Equal(0, fake.CreateProfileCalls);
        Assert.Empty(fake.ConnectRequests);
        Assert.Empty(fake.DisconnectRequests);
    }

    [Fact]
    public async Task ReconnectUsesCanonicalAccountAndStablePlatformIdentity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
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
            new InstagramConnectedAccount(accountId, platformUserId, "first_handle", true);
        await connections.CompleteAsync(principal, profileId, accountId, cancellationToken);

        await connections.PrepareAsync(principal, cancellationToken);

        Assert.Equal(1, fake.CreateProfileCalls);
        var reconnect = fake.ConnectRequests[^1];
        Assert.Equal(accountId, reconnect.ReconnectAccountId);
        Assert.Equal(platformUserId, reconnect.ExpectedPlatformUserId);

        var wrongAccount = await Assert.ThrowsAsync<BusinessException>(() =>
            connections.CompleteAsync(
                principal,
                profileId,
                $"wrong-{Guid.NewGuid():N}",
                cancellationToken));

        Assert.Equal("social.account_mismatch", wrongAccount.Code);
    }

    [Fact]
    public async Task MissingOldProviderAccountFallsBackToStablePlatformIdentity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var oldAccountId = $"account-{Guid.NewGuid():N}";
        var newAccountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        await connections.PrepareAsync(principal, cancellationToken);
        fake.Accounts[(profileId, oldAccountId)] =
            new InstagramConnectedAccount(oldAccountId, platformUserId, "same_person", true);
        await connections.CompleteAsync(
            principal,
            profileId,
            oldAccountId,
            cancellationToken);

        fake.Accounts.Remove((profileId, oldAccountId));
        await connections.PrepareAsync(principal, cancellationToken);

        var reconnect = fake.ConnectRequests[^1];
        Assert.Null(reconnect.ReconnectAccountId);
        Assert.Equal(platformUserId, reconnect.ExpectedPlatformUserId);

        fake.Accounts[(profileId, newAccountId)] =
            new InstagramConnectedAccount(newAccountId, platformUserId, "renamed_person", true);

        var connected = await connections.CompleteAsync(
            principal,
            profileId,
            newAccountId,
            cancellationToken);

        Assert.Equal("connected", connected.State);
        Assert.Equal("renamed_person", connected.Username);
    }

    [Fact]
    public async Task ProviderIdentityCannotBindAcrossTenants()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var first = await identity.CreateUserAsync(cancellationToken);
        var firstProfile = $"profile-{Guid.NewGuid():N}";
        var firstAccount = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = firstProfile;

        await connections.PrepareAsync(first, cancellationToken);
        fake.Accounts[(firstProfile, firstAccount)] =
            new InstagramConnectedAccount(firstAccount, platformUserId, "first", true);
        await connections.CompleteAsync(first, firstProfile, firstAccount, cancellationToken);

        var second = await identity.CreateUserAsync(cancellationToken);
        var secondProfile = $"profile-{Guid.NewGuid():N}";
        var secondAccount = $"account-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = secondProfile;

        await connections.PrepareAsync(second, cancellationToken);
        fake.Accounts[(secondProfile, secondAccount)] =
            new InstagramConnectedAccount(secondAccount, platformUserId, "same_identity", true);

        var conflict = await Assert.ThrowsAsync<BusinessException>(() =>
            connections.CompleteAsync(
                second,
                secondProfile,
                secondAccount,
                cancellationToken));

        Assert.Equal("social.account_already_bound", conflict.Code);
    }

    [Fact]
    public async Task DisconnectDoesNotDeleteProductIdentityOrSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var sessionId = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        await connections.PrepareAsync(principal, cancellationToken);
        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "connected_user", true);
        await connections.CompleteAsync(principal, profileId, accountId, cancellationToken);

        await connections.DisconnectAsync(principal, cancellationToken);

        Assert.Equal(accountId, Assert.Single(fake.DisconnectRequests));
        var resolvedSession = await identity.ResolveSessionAsync(sessionId, cancellationToken);
        Assert.True(resolvedSession.HasValue);
        Assert.Equal(principal, resolvedSession.Value);

        var currentTenant = GetRequiredService<ICurrentTenant>();
        using (currentTenant.Change(principal.TenantId))
        {
            var persistedUser = await identity.GetUserForCurrentTenantAsync(
                principal.UserId,
                cancellationToken);
            Assert.True(persistedUser.HasValue);
            Assert.Equal(principal, persistedUser.Value);
        }

        var status = await connections.GetStatusAsync(principal, cancellationToken);
        Assert.Equal("disconnected", status.State);
        Assert.Null(status.Username);
    }

    [Fact]
    public async Task DisconnectAllowsConnectingDifferentInstagramAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var firstAccountId = $"account-{Guid.NewGuid():N}";
        var secondAccountId = $"account-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        await connections.PrepareAsync(principal, cancellationToken);
        fake.Accounts[(profileId, firstAccountId)] =
            new InstagramConnectedAccount(firstAccountId, $"instagram-{Guid.NewGuid():N}", "first_handle", true);
        await connections.CompleteAsync(principal, profileId, firstAccountId, cancellationToken);

        await connections.DisconnectAsync(principal, cancellationToken);
        await connections.PrepareAsync(principal, cancellationToken);

        var attempt = fake.ConnectRequests[^1];
        Assert.Null(attempt.ReconnectAccountId);
        Assert.Null(attempt.ExpectedPlatformUserId);

        fake.Accounts[(profileId, secondAccountId)] =
            new InstagramConnectedAccount(secondAccountId, $"instagram-{Guid.NewGuid():N}", "second_handle", true);
        var connected = await connections.CompleteAsync(principal, profileId, secondAccountId, cancellationToken);

        Assert.Equal("connected", connected.State);
        Assert.Equal("second_handle", connected.Username);
    }

    [Fact]
    public async Task PendingAttemptClearsStaleIdentityAfterDisconnect()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var firstAccountId = $"account-{Guid.NewGuid():N}";
        var secondAccountId = $"account-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        await connections.PrepareAsync(principal, cancellationToken);
        fake.Accounts[(profileId, firstAccountId)] =
            new InstagramConnectedAccount(firstAccountId, $"instagram-{Guid.NewGuid():N}", "first_handle", true);
        await connections.CompleteAsync(principal, profileId, firstAccountId, cancellationToken);

        await connections.PrepareAsync(principal, cancellationToken);
        await connections.DisconnectAsync(principal, cancellationToken);
        await connections.PrepareAsync(principal, cancellationToken);

        var attempt = fake.ConnectRequests[^1];
        Assert.Equal(profileId, attempt.ProfileId);
        Assert.Null(attempt.ReconnectAccountId);
        Assert.Null(attempt.ExpectedPlatformUserId);

        fake.Accounts[(profileId, secondAccountId)] =
            new InstagramConnectedAccount(secondAccountId, $"instagram-{Guid.NewGuid():N}", "second_handle", true);
        var connected = await connections.CompleteAsync(principal, profileId, secondAccountId, cancellationToken);

        Assert.Equal("connected", connected.State);
        Assert.Equal("second_handle", connected.Username);
    }

    [Fact]
    public async Task ProviderFailuresBecomeStableSocialErrors()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());

        var principal = await identity.CreateUserAsync(cancellationToken);
        fake.CreateProfileFailureCode = "provider_billing_required";

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            connections.PrepareAsync(principal, cancellationToken));

        Assert.Equal("social.provider_billing_required", error.Code);
    }

    [Fact]
    public void EnvironmentContractUsesConfiguredHttpsOriginWithoutDomainHardcoding()
    {
        var futureDomain = BuildConfiguration(
            "production",
            "https://future-vitreum.example");

        Assert.Equal(
            "https://future-vitreum.example/instagram/callback",
            InstagramConnectionEnvironment.FromConfiguration(futureDomain).CallbackUrl);

        var development = BuildConfiguration(
            "development",
            "https://another-dev-host.example");

        Assert.Equal(
            "https://another-dev-host.example/instagram/callback",
            InstagramConnectionEnvironment.FromConfiguration(development).CallbackUrl);

        foreach (var invalid in new[]
                 {
                     "",
                     "http://future-vitreum.example",
                     "https://future-vitreum.example/app",
                     "https://future-vitreum.example?x=1",
                     "not-a-url"
                 })
        {
            Assert.Throws<InvalidOperationException>(() =>
                InstagramConnectionEnvironment.FromConfiguration(
                    BuildConfiguration("production", invalid)));
        }
    }

    [Fact]
    public async Task InitialSocialMigrationIsApplied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            """SELECT COUNT(*) FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204174500_InitialSocial'""";

        var count = Assert.IsType<long>(await command.ExecuteScalarAsync(cancellationToken));
        Assert.Equal(1L, count);
    }

    private static IConfiguration BuildConfiguration(string environment, string publicBase)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VITREUM_ENVIRONMENT"] = environment,
                ["ZERNIO_PUBLIC_BASE"] = publicBase
            })
            .Build();
    }
}
