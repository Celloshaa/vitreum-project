using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Vitreum.Admin;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(SocialTestModule), typeof(VitreumAdminModule))]
public sealed class DashboardReadTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Replace(
            ServiceDescriptor.Singleton<IInstagramOperatingPlane, DashboardOperatingPlaneProbe>());
        context.Services.Replace(
            ServiceDescriptor.Singleton<IAdvancedBrowserService, DashboardAdvancedBrowserProbe>());
    }
}

internal sealed class DashboardOperatingPlaneProbe : IInstagramOperatingPlane
{
    private static readonly InstagramResource[] SamplePosts =
        [new InstagramResource("post-1", "published", "A real post", null)];

    public int ReadCalls { get; private set; }
    public int ListPostsCalls { get; private set; }
    public bool FailListPosts { get; set; }

    public Task<InstagramProviderResult> ReadAsync(
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default)
    {
        ReadCalls++;
        if (request is MetricCatalog)
        {
            return Task.FromResult(new InstagramProviderResult(
                "getMetricsCatalog",
                new InstagramProviderGetMetricsCatalogResponse
                {
                    Data = [],
                    Pagination = new InstagramProviderGetMetricsCatalogResponsePagination
                    {
                        NextCursor = null,
                        HasMore = false
                    }
                }));
        }

        throw new InvalidOperationException($"Unexpected dashboard read {request.GetType().Name}.");
    }

    public Task<SocialPage<InstagramResource>> ListPostsAsync(
        SocialPageRequest page,
        CancellationToken cancellationToken = default)
    {
        ListPostsCalls++;
        if (FailListPosts)
        {
            throw new SocialProviderException("dashboard_posts_unavailable");
        }

        return Task.FromResult(new SocialPage<InstagramResource>(SamplePosts, null));
    }

    public Task<InstagramWriteResult> ExecuteAsync(string commandIdentity, InstagramCommand command, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<InstagramWriteResult> ResolveCommandAsync(string commandIdentity, string resourceId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<InstagramWriteResult> PublishAsync(string commandIdentity, InstagramPost post, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

[Collection("Social integration")]
public sealed class CustomerDashboardReadTests : AbpIntegratedTest<DashboardReadTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task DisconnectedInstagramDoesNotCallOperatingPlane()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GetRequiredService<VitreumIdentityService>().CreateUserAsync(ct);
        var reader = GetRequiredService<CustomerInstagramDashboardReadService>();
        var probe = Assert.IsType<DashboardOperatingPlaneProbe>(GetRequiredService<IInstagramOperatingPlane>());

        var snapshot = await reader.GetAsync(principal, ct);

        Assert.Equal("disconnected", snapshot.State);
        Assert.Equal("disconnected", snapshot.ConnectionState);
        Assert.Null(snapshot.Metrics);
        Assert.Null(snapshot.RecentContent);
        Assert.Equal(0, probe.ReadCalls);
        Assert.Equal(0, probe.ListPostsCalls);
    }

    [Fact]
    public async Task ConnectedInstagramReturnsTypedContentAndKeepsUnavailableMetricsNull()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(ct);
        var reader = GetRequiredService<CustomerInstagramDashboardReadService>();
        var probe = Assert.IsType<DashboardOperatingPlaneProbe>(GetRequiredService<IInstagramOperatingPlane>());

        var snapshot = await reader.GetAsync(principal, ct);

        Assert.Equal("connected", snapshot.State);
        Assert.Equal("connected", snapshot.ConnectionState);
        Assert.False(snapshot.RequiresReconnect);
        Assert.Equal("dashboard_user", snapshot.Username);
        Assert.Null(snapshot.Metrics);
        var content = Assert.Single(snapshot.RecentContent!);
        Assert.Equal("post-1", content.Id);
        Assert.Equal(1, probe.ReadCalls);
        Assert.Equal(1, probe.ListPostsCalls);
    }

    [Fact]
    public async Task ConnectedInstagramCanReturnPartialWithoutFabricatingMissingContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedPrincipalAsync(ct);
        var reader = GetRequiredService<CustomerInstagramDashboardReadService>();
        var probe = Assert.IsType<DashboardOperatingPlaneProbe>(GetRequiredService<IInstagramOperatingPlane>());
        probe.FailListPosts = true;

        var snapshot = await reader.GetAsync(principal, ct);

        Assert.Equal("partial", snapshot.State);
        Assert.Equal("connected", snapshot.ConnectionState);
        Assert.Null(snapshot.RecentContent);
        Assert.Null(snapshot.Metrics);
        Assert.Equal("dashboard_posts_unavailable", snapshot.ErrorCode);
    }

    [Fact]
    public async Task AdminSummaryIsTenantSafeAndReportsRealLocalAttentionCounts()
    {
        var ct = TestContext.Current.CancellationToken;
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();
        var conversationA = Guid.NewGuid();

        var unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        using (var seedUow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var contexts = GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>();
            var db = await contexts.GetDbContextAsync();
            db.Customers.Add(new AdminCustomer(customerA, tenantA, "zernio", "customer-a", now.AddDays(-2)));
            db.Customers.Add(new AdminCustomer(customerB, tenantB, "zernio", "customer-b", now.AddDays(-2)));
            var conversation = new AdminConversation(conversationA, tenantA, customerA, "conversation-a", now.AddDays(-1));
            conversation.SetOwnership("human");
            db.Conversations.Add(conversation);
            db.Conversations.Add(new AdminConversation(Guid.NewGuid(), tenantB, customerB, "conversation-b", now));
            db.FollowUps.Add(new AdminFollowUp(Guid.NewGuid(), tenantA, customerA, conversationA, "follow-a", now.AddHours(-1), "needs reply"));
            db.FollowUps.Add(new AdminFollowUp(Guid.NewGuid(), tenantB, customerB, null, "follow-b", now.AddHours(-1), "other tenant"));
            db.Messages.Add(new AdminMessage(
                Guid.NewGuid(), tenantA, conversationA, customerA, "provider-message", null, null, 1,
                "inbound", "customer", "Need help", now.AddMinutes(-5), "webhook"));
            await db.SaveChangesAsync(ct);
            await seedUow.CompleteAsync(ct);
        }

        CustomerAdminDashboardSummary summary;
        using (var readUow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            summary = await GetRequiredService<CustomerAdminDashboardReadService>().GetAsync(tenantA, now, ct);
            await readUow.CompleteAsync(ct);
        }

        Assert.Equal(1L, summary.CustomerCount);
        Assert.Equal(1L, summary.ConversationCount);
        Assert.Equal(0L, summary.AiOwnedConversationCount);
        Assert.Equal(1L, summary.HumanOwnedConversationCount);
        Assert.Equal(1L, summary.PendingFollowUpCount);
        Assert.Equal(1L, summary.DueFollowUpCount);
        var followUp = Assert.Single(summary.NextFollowUps);
        Assert.True(followUp.Overdue);
        var activity = Assert.Single(summary.RecentActivity);
        Assert.Equal("message_inbound", activity.Kind);
        Assert.Equal("Need help", activity.Text);
    }

    private async Task<VitreumPrincipal> CreateConnectedPrincipalAsync(CancellationToken cancellationToken)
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
        fake.Accounts[(profileId, accountId)] = new InstagramConnectedAccount(accountId, platformUserId, "dashboard_user", true);
        await connections.CompleteAsync(principal, profileId, accountId, cancellationToken);
        return principal;
    }
}
