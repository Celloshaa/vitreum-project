using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Vitreum.AI;
using Vitreum.Admin;
using Vitreum.Host;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

internal sealed class DashboardAdvancedBrowserProbe : IAdvancedBrowserService
{
    public int StatusCalls { get; private set; }
    public VitreumPrincipal? LastPrincipal { get; private set; }

    public void Reset()
    {
        StatusCalls = 0;
        LastPrincipal = null;
    }

    public Task<AdvancedViewerStatus> GetStatusAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default)
    {
        StatusCalls++;
        LastPrincipal = principal;
        return Task.FromResult(new AdvancedViewerStatus("ready", false, true, "/owner-projection"));
    }

    public Task<AdvancedViewerStatus> StartAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<byte[]> GetFrameAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task StreamFramesAsync(VitreumPrincipal principal, Stream destination, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<AdvancedViewerStatus> SendInputAsync(VitreumPrincipal principal, AdvancedViewerInput input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<AdvancedViewerStatus> StopAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

[Collection("Social integration")]
public sealed class PlatformOwnerDashboardTests : AbpIntegratedTest<DashboardReadTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task OwnerApiDeniesOrdinaryUsersAndReadsCrossTenantControlPlaneWithoutBrowserFanout()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var owner = await identity.CreateUserAsync(cancellationToken);
        var ordinary = await identity.CreateUserAsync(cancellationToken);
        var target = await identity.CreateUserAsync(cancellationToken);
        Assert.NotEqual(owner.TenantId, target.TenantId);
        await EnsurePlatformOwnerGrantAsync(owner.UserId, cancellationToken);
        var ownerSession = await identity.StartSessionAsync(owner.UserId, cancellationToken);
        var ordinarySession = await identity.StartSessionAsync(ordinary.UserId, cancellationToken);

        var connections = GetRequiredService<IInstagramConnectionService>();
        var provider = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());
        var profileId = $"owner-profile-{Guid.NewGuid():N}";
        var accountId = $"owner-account-{Guid.NewGuid():N}";
        var platformUserId = $"owner-platform-{Guid.NewGuid():N}";
        provider.ProfileIdToCreate = profileId;
        await connections.PrepareAsync(target, cancellationToken);
        provider.Accounts[(profileId, accountId)] = new InstagramConnectedAccount(accountId, platformUserId, "owner_target", true);
        await connections.CompleteAsync(target, profileId, accountId, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var customerId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        using (var seedUow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var contexts = GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>();
            var db = await contexts.GetDbContextAsync();
            db.Customers.Add(new AdminCustomer(customerId, target.TenantId, "zernio", "owner-customer", now.AddDays(-3)));
            var conversation = new AdminConversation(conversationId, target.TenantId, customerId, "owner-conversation", now.AddDays(-2));
            conversation.ScheduleAi(0, now.AddMinutes(-20));
            var revision = conversation.ClaimPendingAi(now.AddMinutes(-19), TimeSpan.FromMinutes(5));
            conversation.RetryAi(revision, now.AddMinutes(-18), TimeSpan.FromMinutes(10));
            db.Conversations.Add(conversation);
            db.FollowUps.Add(new AdminFollowUp(Guid.NewGuid(), target.TenantId, customerId, conversationId, "owner-followup", now.AddMinutes(-10), "owner follow-up due"));
            db.Messages.Add(new AdminMessage(
                Guid.NewGuid(), target.TenantId, conversationId, customerId, "owner-message", "owner-event", "owner-command", 0,
                "inbound", "customer", "Owner customer message", now.AddMinutes(-8), "webhook"));
            db.SocialActivities.Add(new AdminSocialActivity(Guid.NewGuid())
            {
                TenantId = target.TenantId,
                AccountBindingId = Guid.NewGuid(),
                CustomerId = customerId,
                DeliveryId = $"owner-delivery-{Guid.NewGuid():N}",
                Kind = SocialActivityKind.Comment,
                ResourceId = "owner-comment",
                Text = "Owner social activity",
                OccurredAt = now.AddMinutes(-7)
            });
            db.RelationshipFacts.Add(new RelationshipFact(
                Guid.NewGuid(), target.TenantId, customerId, "owner_fact", "owner-value", "test", 0.9, now.AddDays(-1), 1));
            await db.SaveChangesAsync(cancellationToken);
            await seedUow.CompleteAsync(cancellationToken);
        }

        var controller = CreateController();
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        var unauthorized = await controller.GetOverview(cancellationToken);
        Assert.IsType<UnauthorizedResult>(unauthorized.Result);

        var ordinaryHttp = new DefaultHttpContext();
        ordinaryHttp.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={ordinarySession:N}";
        controller.ControllerContext = new ControllerContext { HttpContext = ordinaryHttp };
        var forbidden = await controller.GetOverview(cancellationToken);
        Assert.IsType<ForbidResult>(forbidden.Result);

        var browserProbe = Assert.IsType<DashboardAdvancedBrowserProbe>(GetRequiredService<IAdvancedBrowserService>());
        browserProbe.Reset();
        var ownerHttp = new DefaultHttpContext();
        ownerHttp.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={ownerSession:N}";
        controller.ControllerContext = new ControllerContext { HttpContext = ownerHttp };
        var overviewResult = await controller.GetOverview(cancellationToken);
        var overview = Assert.IsType<PlatformOwnerOverviewResponse>(Assert.IsType<OkObjectResult>(overviewResult.Result).Value);
        Assert.Contains(overview.Instagram.Accounts, account => account.TenantId == target.TenantId && account.Connected);
        Assert.Contains(overview.Attention, item => item.TenantId == target.TenantId && item.CustomerId == customerId && item.Kind == "ai_retry");
        Assert.Equal(0, browserProbe.StatusCalls);
        Assert.Equal("no-store", ownerHttp.Response.Headers.CacheControl.ToString());

        var customerResult = await controller.GetCustomer360(target.TenantId, customerId, cancellationToken);
        var customer = Assert.IsType<PlatformOwnerCustomer360>(Assert.IsType<OkObjectResult>(customerResult.Result).Value);
        Assert.Equal(customerId, customer.Customer.CustomerId);
        Assert.Contains(customer.RecentMessages, message => message.CommandIdentity == "owner-command" && message.ProviderEventId == "owner-event");
        Assert.Contains(customer.RecentSocialActivity, activity => activity.DeliveryId.StartsWith("owner-delivery-", StringComparison.Ordinal));
        Assert.Contains(customer.ActiveRelationshipFacts, fact => fact.FactKey == "owner_fact");

        var operationsResult = await controller.GetOperations(100, cancellationToken);
        var operations = Assert.IsType<PlatformOwnerOperationsResponse>(Assert.IsType<OkObjectResult>(operationsResult.Result).Value);
        Assert.Contains(operations.Attention, item => item.TenantId == target.TenantId && item.Kind == "ai_retry");
        Assert.Contains(operations.Attention, item => item.TenantId == target.TenantId && item.Kind == "followup_due");

        controller.ControllerContext = new ControllerContext { HttpContext = ordinaryHttp };
        var deniedBrowser = await controller.GetBrowserStatus(target.UserId, cancellationToken);
        Assert.IsType<ForbidResult>(deniedBrowser.Result);
        Assert.Equal(0, browserProbe.StatusCalls);

        controller.ControllerContext = new ControllerContext { HttpContext = ownerHttp };
        var browserResult = await controller.GetBrowserStatus(target.UserId, cancellationToken);
        var browser = Assert.IsType<PlatformOwnerBrowserStatus>(Assert.IsType<OkObjectResult>(browserResult.Result).Value);
        Assert.Equal("ready", browser.State);
        Assert.Equal(target.UserId, browser.UserId);
        Assert.Equal(target.TenantId, browser.TenantId);
        Assert.Equal(1, browserProbe.StatusCalls);
        Assert.Equal(target, browserProbe.LastPrincipal);
    }

    private async Task EnsurePlatformOwnerGrantAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();
        if (await db.CapabilityGrants.AnyAsync(
                grant => grant.UserId == userId && grant.Capability == VitreumCapability.PlatformOwner,
                cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        db.CapabilityGrants.Add(new UserCapabilityGrant(
            Guid.NewGuid(),
            userId,
            VitreumCapability.PlatformOwner,
            now,
            userId,
            "test-fixture"));
        db.CapabilityAudits.Add(new UserCapabilityAudit(
            Guid.NewGuid(),
            userId,
            VitreumCapability.PlatformOwner,
            "grant",
            now,
            userId,
            "test-fixture"));
        await db.SaveChangesAsync(cancellationToken);
    }

    private PlatformOwnerDashboardController CreateController() => new(
        GetRequiredService<VitreumRequestSession>(),
        GetRequiredService<VitreumIdentityService>(),
        GetRequiredService<PlatformOwnerIdentityReadService>(),
        GetRequiredService<PlatformOwnerAdminReadService>(),
        GetRequiredService<PlatformOwnerSocialReadService>(),
        GetRequiredService<AiUsageReadService>());
}
