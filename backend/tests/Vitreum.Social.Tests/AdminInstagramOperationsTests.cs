using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Vitreum.Admin;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(SocialTestModule), typeof(VitreumAdminModule))]
public sealed class InstagramAdminTestModule : AbpModule { }

[Collection("Social integration")]
public sealed class AdminInstagramOperationsTests : AbpIntegratedTest<InstagramAdminTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task InvitationsUseAuthenticatedTenantAndStableCommandIdentity()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramConnectionsController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var request = new InstagramConnectionInvitationRequest(Guid.NewGuid(), InstagramConnectionLogin.Facebook, 14, true);
        Assert.IsType<UnauthorizedResult>((await controller.CreateInvitation(request, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.CreateInvitation(request, ct)).Result).StatusCode);
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.IsType<BadRequestResult>((await controller.CreateInvitation(request with { ExpiresInDays = 0 }, ct)).Result);
        var receipt = (await controller.CreateInvitation(request, ct)).Value!;
        Assert.Equal("resource", receipt.Id);
        Assert.Equal(new CreateConnectionInvitation(InstagramConnectionLogin.Facebook, 14, true), probe.Command);
        var key = probe.CommandIdentity;
        await controller.CreateInvitation(request, ct);
        Assert.Equal(key, probe.CommandIdentity);
        probe.Result = new("getConnectionInvite", new InstagramProviderConnectInvite { Id = "invite", Status = new("pending"), InviteUrl = "https://zernio.com/invite/fictional" });
        Assert.Equal("invite", (await controller.InvitationDetails("invite", ct)).Value!.Id);
        Assert.Equal(new ConnectionInvitation("invite"), probe.Read);
        probe.Result = new("listConnectionInvites", new InstagramProviderListConnectionInvitesResponse
        { Data = [new() { Id = "other-platform", Platform = "linkedin" }], Pagination = new() { NextCursor = "next", HasMore = true } });
        var page = (await controller.Invitations("cursor", 7, ct)).Value!;
        Assert.Empty(page.Items);
        Assert.Equal("next", page.NextCursor);
        Assert.Equal(new SocialPageRequest("cursor", 7), probe.Page);
        await controller.RevokeInvitation("invite", new(request.RequestId), ct);
        Assert.Equal(new RevokeConnectionInvitation("invite"), probe.Command);
        Assert.NotEqual(key, probe.CommandIdentity);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
    }

    [Fact]
    public async Task ConnectionReadsUseOnlyTheAuthenticatedTenantAndTypedQueries()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramConnectionsController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        Assert.IsType<UnauthorizedResult>((await controller.Current(ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.Current(ct)).Result).StatusCode);
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.IsType<BadRequestResult>((await controller.List(limit: 101, cancellationToken: ct)).Result);
        Assert.IsType<BadRequestResult>((await controller.Health(status: "unknown", cancellationToken: ct)).Result);
        Assert.Null(probe.Read);
        probe.Result = new("getAccount", new InstagramProviderAccount { Id = "own", Username = "shop", Status = new("connected"), PlatformStatus = new("active"), Permissions = ["instagram_basic"] });
        Assert.Equal("shop", (await controller.Current(ct)).Value!.Username);
        Assert.Equal(new AccountConnection(), probe.Read);
        probe.Result = new("listAccounts", new InstagramProviderListAccountsResponse { Data = [], Pagination = new() { NextCursor = "next", HasMore = true } });
        Assert.Equal("next", (await controller.List("parked", "shop", true, true, "cursor", 7, ct)).Value!.NextCursor);
        Assert.Equal(new AccountConnections("parked", "shop", true, true), probe.Read);
        Assert.Equal(new SocialPageRequest("cursor", 7), probe.Page);
        probe.Result = new("listAccountHealth", new InstagramProviderListAccountHealthResponse { Data = [], Pagination = new() { NextCursor = "next", HasMore = true }, Summary = new() { Total = 1000, Precision = new("atLeast") } });
        var health = (await controller.Health("error", true, cancellationToken: ct)).Value!;
        Assert.Equal("atLeast", health.Summary!.Precision);
        Assert.Equal("next", health.NextCursor);
        Assert.Equal(new AccountHealth("error", true), probe.Read);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
    }

    [Fact]
    public async Task BusinessConnectionsExposeTypedReadsAndConfirmedPartnerShare()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramConnectionsController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        Assert.IsType<UnauthorizedResult>((await controller.ListBusinessPartners(ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.ListBusinessPartners(ct)).Result).StatusCode);
        Assert.Null(probe.Read);

        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        probe.Result = new("listBusinessPartners", new InstagramProviderListBusinessPartnersResponse
        {
            Page = new()
            {
                Id = "page-1", Name = "Page",
                Business = new() { Id = "biz-1", Name = "Business" },
                InstagramAccount = new() { Id = "ig-1", Username = "shop" }
            },
            Data = [new() { BusinessId = "biz-1", Name = "Business", Tasks = ["ADVERTISE"] }]
        });
        var partners = (await controller.ListBusinessPartners(ct)).Value!;
        Assert.Equal(new BusinessPartners(), probe.Read);
        Assert.Equal("page-1", partners.Page.Id);
        Assert.Equal("biz-1", partners.Page.BusinessId);
        Assert.Equal("shop", partners.Page.InstagramUsername);
        Assert.Equal("biz-1", Assert.Single(partners.Items).BusinessId);

        probe.Result = new("listBusinesses", new InstagramProviderListBusinessesResponse
        {
            Data = [new() { Id = "biz-1", Name = "Business", VerificationStatus = "verified", CreatedAt = "2026-12-10T00:00:00Z", AdvertiserCount = 2 }],
            Pagination = new() { NextCursor = "next", HasMore = true }
        });
        var businesses = (await controller.ListBusinesses("cursor", 7, ct)).Value!;
        Assert.Equal(new Businesses(), probe.Read);
        Assert.Equal(new SocialPageRequest("cursor", 7), probe.Page);
        Assert.Equal("next", businesses.NextCursor);
        Assert.Equal(2, Assert.Single(businesses.Items).AdvertiserCount);

        Assert.IsType<BadRequestResult>((await controller.ListBusinessPageUsers("456", "0", ct)).Result);
        probe.Result = new("listPageUsers", new InstagramProviderListPageUsersResponse
        {
            Data = [new() { Id = "user-1", Name = "Owner", Tasks = ["MANAGE"] }]
        });
        var users = (await controller.ListBusinessPageUsers("456", "123", ct)).Value!;
        Assert.Equal(new PageUsers("123", "456"), probe.Read);
        Assert.Equal("user-1", Assert.Single(users).Id);

        Assert.IsType<BadRequestResult>((await controller.ListConnectionAdAccounts(limit: 1001, cancellationToken: ct)).Result);
        probe.Result = new("listConnectionAdAccounts", new InstagramProviderListConnectionAdAccountsResponse
        {
            Data = [new() { Id = "ad-link", PlatformAdAccountId = "act_1", Name = "Ads", Currency = "USD", Selected = true, Selectable = true }],
            Meta = new() { CachedAt = "2026-12-10T00:00:00Z", PlatformStale = false, Stale = true, StaleSince = "2026-12-09T00:00:00Z" }
        });
        var adAccounts = (await controller.ListConnectionAdAccounts(true, "act_1", 10, ct)).Value!;
        Assert.Equal(new ConnectionAdAccounts(true, "act_1", 10), probe.Read);
        Assert.Equal("act_1", Assert.Single(adAccounts.Items).PlatformAdAccountId);
        Assert.True(adAccounts.Meta.Stale);

        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        var share = new InstagramBusinessPartnerShareRequest(Guid.NewGuid(), "456", ["ADVERTISE"]);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.CreateBusinessPartnerShare(share, ct)).Result).StatusCode);
        Assert.Null(probe.Command);
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.IsType<BadRequestResult>((await controller.CreateBusinessPartnerShare(share with { BusinessId = "not-meta" }, ct)).Result);
        probe.Write = new("456", "succeeded");
        var receipt = (await controller.CreateBusinessPartnerShare(share, ct)).Value!;
        Assert.Equal("456", receipt.Id);
        var command = Assert.IsType<ShareBusinessPartner>(probe.Command);
        Assert.Equal("456", command.BusinessId);
        Assert.Equal("ADVERTISE", Assert.Single(command.Tasks!));
        Assert.Equal($"admin.customer.business-partner:{share.RequestId:N}", probe.CommandIdentity);
        var commandIdentity = probe.CommandIdentity;
        await controller.CreateBusinessPartnerShare(share, ct);
        Assert.Equal(commandIdentity, probe.CommandIdentity);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
    }

    [Fact]
    public async Task MediaMentionRepliesUseAuthenticatedTenantAndDistinctIdempotencyScope()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramMentionsController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var request = new InstagramMediaMentionReplyRequest(Guid.NewGuid(), "Thanks for tagging us", "comment-1");
        Assert.IsType<UnauthorizedResult>((await controller.CreateMediaMentionReply("media-1", request, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.CreateMediaMentionReply("media-1", request, ct)).Result).StatusCode);
        Assert.Null(probe.Command);
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.IsType<BadRequestResult>((await controller.CreateMediaMentionReply("../media", request, ct)).Result);
        Assert.IsType<BadRequestResult>((await controller.CreateMediaMentionReply("media-1", request with { Text = " " }, ct)).Result);
        Assert.IsType<BadRequestResult>((await controller.CreateMediaMentionReply("media-1", request with { CommentId = "" }, ct)).Result);
        probe.Write = new("comment-1", "succeeded");
        var action = await controller.CreateMediaMentionReply("media-1", request, ct);
        var receipt = Assert.IsType<InstagramMentionReceipt>(Assert.IsType<OkObjectResult>(action.Result).Value);
        Assert.Equal("succeeded", receipt.State);
        Assert.Equal("comment-1", receipt.ResourceId);
        Assert.Equal(new ReplyMediaMention("media-1", "Thanks for tagging us", "comment-1"), probe.Command);
        Assert.Equal($"admin.customer.media-mentions:{request.RequestId:N}", probe.CommandIdentity);
        var commandIdentity = probe.CommandIdentity;
        await controller.CreateMediaMentionReply("media-1", request, ct);
        Assert.Equal(commandIdentity, probe.CommandIdentity);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
    }

    [Fact]
    public async Task AccountLabelsAndStandaloneContactsUseTheSessionBoundOperatingPlane()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramAccountHealthController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var request = new InstagramAccountSettingsRequest(Guid.NewGuid(), "Shop", "shop-label");
        Assert.IsType<UnauthorizedResult>((await controller.UpdateSettings(request, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.UpdateSettings(request, ct)).Result).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.Contact("123", true, ct)).Result).StatusCode);
        Assert.Null(probe.Command);
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.IsType<BadRequestResult>((await controller.UpdateSettings(new(Guid.NewGuid()), ct)).Result);
        Assert.IsType<BadRequestResult>((await controller.Contact("../other", false, ct)).Result);
        await controller.UpdateSettings(request, ct);
        Assert.Equal(new UpdateAccountSettings("Shop", "shop-label"), probe.Command);
        Assert.Equal($"admin.customer.account-settings:{request.RequestId:N}", probe.CommandIdentity);
        await controller.UpdateSettings(request, ct);
        Assert.Equal($"admin.customer.account-settings:{request.RequestId:N}", probe.CommandIdentity);
        using var payload = JsonDocument.Parse("""
            {"userId":"123","accountId":"own","isFollower":null,"isFollowedByAccount":null,"followerCount":null,
             "isVerified":null,"username":null,"name":null,"unavailableReason":"consent_required"}
            """);
        probe.Result = new("getAccountRelationship", InstagramProviderResponseRegistry.DeserializeResponse("getAccountRelationship", payload.RootElement));
        var contact = (await controller.Contact("123", true, ct)).Value;
        Assert.Equal(new AccountRelationship(UserId: "123", Refresh: true), probe.Read);
        Assert.Null(contact!.IsFollower);
        Assert.Equal("consent_required", contact.UnavailableReason);
    }

    [Fact]
    public async Task AdminUsesTenantBoundTypedOperationsAndPreservesCommandIdentity()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var previous = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        using var tenantScope = currentTenant.Change(previous);
        var provider = new OperatingPlaneProbe(currentTenant, tenant, cancellation);
        var admin = new AdminInstagramOperations(currentTenant, provider);

        foreach (var request in new InstagramRead[] { new AccountCapabilities(), new AccountMentions(), new Comments("post"),
                     new Conversation("inbox"), new PublishingLimits(), new Insights() })
        {
            var page = new SocialPageRequest("opaque-cursor", 5);
            Assert.Same(provider.Result, await admin.ReadAsync(tenant, request, page, cancellation));
            Assert.Same(request, provider.Read);
            Assert.Same(page, provider.Page);
            Assert.Equal(previous, currentTenant.Id);
        }

        foreach (var command in new InstagramCommand[] { new SendMessage("inbox", "Reply"), new MarkRead("inbox"),
                     new React("inbox", "message", "👍"), new ModerateComment("comment", Hidden: true),
                     new ReplyMention("mention", "Thanks"), new RetryPost("post"), new SyncExternalPosts() })
        {
            var identity = $"admin:{command.GetType().Name}:action:123";
            Assert.Same(provider.Write, await admin.ExecuteAsync(tenant, identity, command, cancellation));
            Assert.Equal(identity, provider.CommandIdentity);
            Assert.Same(command, provider.Command);
            Assert.Equal(previous, currentTenant.Id);
        }

        var post = new InstagramPost("Ready to publish", InstagramPostKind.Feed, []);
        Assert.Same(provider.Write, await admin.PublishAsync(tenant, "admin:publish:123", post, cancellation));
        Assert.Same(post, provider.Post);
        Assert.Equal("admin:publish:123", provider.CommandIdentity);
        Assert.Same(provider.Write, await admin.ResolveCommandAsync(tenant, "admin:publish:123", "post", cancellation));
        Assert.Equal("post", provider.ResourceId);
        Assert.Equal(previous, currentTenant.Id);
    }

    [Fact]
    public async Task PublishingEndpointBindsTheSessionTenantAndRefusesCrossSiteWrites()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellation);
        var session = await identity.StartSessionAsync(principal.UserId, cancellation);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, cancellation);
        var controller = new InstagramPublishingController(
            GetRequiredService<VitreumRequestSession>(), new AdminInstagramOperations(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var request = new InstagramPublishRequest(Guid.NewGuid(),
            new("Caption", InstagramPostKind.Feed, [new("https://media.example/image.jpg", "image/jpeg")]));
        var anonymous = await controller.Publish(request, cancellation);
        Assert.IsType<UnauthorizedResult>(anonymous.Result);

        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        var blocked = await controller.Publish(request, cancellation);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(blocked.Result).StatusCode);
        Assert.Null(probe.Post);

        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        var accepted = await controller.Publish(request, cancellation);
        Assert.Equal("confirmed", accepted.Value?.State);
        Assert.Same(request.Post, probe.Post);
        Assert.Equal($"admin.customer.publish:{request.RequestId:N}", probe.CommandIdentity);
    }

    [Fact]
    public async Task DirectMediaUploadCreateAndCompleteUseTheBoundPublishingPlane()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var createId = Guid.NewGuid();
        var createRequest = new InstagramMediaUploadRequest(createId, "photo.jpg", "image/jpeg", 123m);
        Assert.IsType<UnauthorizedResult>((await controller.CreateMediaUpload(createRequest, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.IsType<BadRequestResult>((await controller.CreateMediaUpload(
            new(Guid.NewGuid(), "photo.bin", "application/octet-stream", 123m), ct)).Result);

        using var createJson = JsonDocument.Parse("""
            {"id":"upload_1","uploadUrl":"https://uploads.example.test/direct/1",
             "url":"https://media.example.test/photo.jpg","expiresIn":3600}
            """);
        probe.Write = new("upload_1", "succeeded", Media: new("https://media.example.test/photo.jpg",
            "https://uploads.example.test/direct/1", DateTimeOffset.UtcNow.AddSeconds(3600)));
        var ticket = (await controller.CreateMediaUpload(createRequest, ct)).Value;
        Assert.Equal("upload_1", ticket?.Id);
        Assert.Equal("https://uploads.example.test/direct/1", ticket?.UploadUrl);
        Assert.Equal("https://media.example.test/photo.jpg", ticket?.Url);
        Assert.InRange(ticket!.ExpiresIn, 3590m, 3600m);
        Assert.Equal(new BeginUpload("photo.jpg", "image/jpeg", 123L), probe.Command);
        Assert.Equal($"admin.customer.media-upload:{createId:N}", probe.CommandIdentity);

        var completeId = Guid.NewGuid();
        using var completeJson = JsonDocument.Parse("""
            {"id":"upload_1","url":"https://media.example.test/photo.jpg","status":"completed"}
            """);
        probe.Write = new("upload_1", "succeeded", Media: new("https://media.example.test/photo.jpg", Status: "completed"));
        var completed = (await controller.CompleteMediaUpload(new(completeId, "upload_1"), ct)).Value;
        Assert.Equal("upload_1", completed?.Id);
        Assert.Equal("https://media.example.test/photo.jpg", completed?.Url);
        Assert.Equal("completed", completed?.Status);
        Assert.Equal(new CompleteUpload("upload_1"), probe.Command);
        Assert.Equal($"admin.customer.media-upload-complete:{completeId:N}", probe.CommandIdentity);
    }

    [Fact]
    public async Task MediaUploadLinkCreateAndRefreshUseTheBoundPublishingPlane()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var requestId = Guid.NewGuid();
        Assert.IsType<UnauthorizedResult>((await controller.CreateMediaUploadLink(new(requestId), ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";

        using var createdJson = JsonDocument.Parse("""
            {"id":"upload_link_1","uploadUrl":"https://uploads.example.test/link/1","status":"pending","files":[],
             "expiresAt":"2026-12-14T12:30:00Z","createdAt":"2026-12-14T12:00:00Z","completedAt":null}
            """);
        probe.Write = new("upload_link_1", "succeeded");
        probe.Result = new("getMediaUploadLink",
            InstagramProviderResponseRegistry.DeserializeResponse("getMediaUploadLink", createdJson.RootElement));
        var created = (await controller.CreateMediaUploadLink(new(requestId), ct)).Value;
        Assert.Equal("upload_link_1", created?.Id);
        Assert.Equal("https://uploads.example.test/link/1", created?.UploadUrl);
        Assert.Equal("pending", created?.Status);
        Assert.Equal(new Vitreum.Social.CreateMediaUploadLink(), probe.Command);
        Assert.Equal($"admin.customer.media-upload-link:{requestId:N}", probe.CommandIdentity);

        using var completedJson = JsonDocument.Parse("""
            {"id":"upload_link_1","uploadUrl":"https://uploads.example.test/link/1","status":"completed",
             "files":[{"type":"image","url":"https://media.example.test/photo.jpg","filename":"photo.jpg",
                       "size":123,"mimeType":"image/jpeg"}],
             "expiresAt":"2026-12-14T12:30:00Z","createdAt":"2026-12-14T12:00:00Z","completedAt":"2026-12-14T12:05:00Z"}
            """);
        probe.Result = new("getMediaUploadLink",
            InstagramProviderResponseRegistry.DeserializeResponse("getMediaUploadLink", completedJson.RootElement));
        var refreshed = (await controller.GetMediaUploadLink("upload_link_1", ct)).Value;
        Assert.Equal(new MediaUploadLink("upload_link_1"), probe.Read);
        Assert.Equal("completed", refreshed?.Status);
        var file = Assert.Single(refreshed?.Files ?? []);
        Assert.Equal("image", file.Type);
        Assert.Equal("https://media.example.test/photo.jpg", file.Url);
        Assert.Equal("photo.jpg", file.Filename);
        Assert.Equal(123m, file.Size);
        Assert.Equal("image/jpeg", file.MimeType);
    }

    [Fact]
    public async Task HashtagResearchUsesTheAuthenticatedAccountAndNormalizesTheSearch()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        Assert.IsType<UnauthorizedResult>((await controller.HashtagResearch("#تست", 12, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        Assert.IsType<BadRequestResult>((await controller.HashtagResearch("two words", 12, ct)).Result);
        Assert.Null(probe.Read);
        using var provider = JsonDocument.Parse("""
            {"hashtag":{"id":"hashtag-1","name":"تست"},"topMedia":[],"recentMedia":[],"recentlySearchedCount":3,"weeklySearchLimit":30}
            """);
        probe.Result = new("getHashtag", InstagramProviderResponseRegistry.DeserializeResponse("getHashtag", provider.RootElement));
        var response = (await controller.HashtagResearch("#تست", 12, ct)).Value;
        Assert.Equal("تست", Assert.IsType<HashtagPosts>(probe.Read).Hashtag);
        Assert.Equal(12, probe.Page?.Size);
        Assert.Equal(3L, response?.RecentlySearchedCount);
        Assert.Empty(Assert.IsType<InstagramHashtagResult>(response).Recent);
    }

    [Fact]
    public async Task ReelSoundSearchAndRefreshUseTheAuthenticatedInstagramAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        Assert.IsType<BadRequestResult>((await controller.GetSound("wrong/account", ct)).Result);
        Assert.Null(probe.Read);

        const string sound = """{"platform":"instagram","audioId":"123","title":"A track","audioType":"original_sound","displayArtist":"An artist"}""";
        using var searchResponse = JsonDocument.Parse($$"""{"data":[{{sound}}]}""");
        probe.Result = new("listSounds", InstagramProviderResponseRegistry.DeserializeResponse("listSounds", searchResponse.RootElement));
        var search = await controller.ListSounds(1, " track ", ct);
        Assert.Equal("123", Assert.Single(Assert.IsType<InstagramReelSound[]>(search.Value)).AudioId);
        Assert.Equal(new AccountSounds(InstagramSoundKind.OriginalSound, "track"), probe.Read);

        using var detailResponse = JsonDocument.Parse(sound);
        probe.Result = new("getSound", InstagramProviderResponseRegistry.DeserializeResponse("getSound", detailResponse.RootElement));
        var details = await controller.GetSound("123", ct);
        Assert.Equal("An artist", details.Value?.Artist);
        Assert.Equal(new AccountSound("123"), probe.Read);
    }

    [Fact]
    public async Task CollaborationInvitesAndDecisionsUseTheBoundOperatingPlane()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramCollaborationsController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var decision = new InstagramCollaborationDecision(Guid.NewGuid(), true);
        Assert.IsType<UnauthorizedResult>((await controller.Invites(null, 25, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.Respond("123", decision, ct)).Result).StatusCode);
        Assert.Null(probe.Command);
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";

        using var inviteResponse = JsonDocument.Parse("""
            {"data":[{"mediaId":"123","mediaOwnerUsername":"creator","caption":"Post","mediaUrl":null}],
             "pagination":{"nextCursor":"next","hasMore":true}}
            """);
        probe.Result = new("listCollaborationInvites", InstagramProviderResponseRegistry.DeserializeResponse("listCollaborationInvites", inviteResponse.RootElement));
        var invites = Assert.IsType<SocialPage<InstagramCollaborationInvite>>((await controller.Invites("previous", 25, ct)).Value);
        Assert.Equal("123", Assert.Single(invites.Items).MediaId);
        Assert.Equal("next", invites.NextCursor);
        Assert.Equal(new SocialPageRequest("previous", 25), probe.Page);

        var response = await controller.Respond("123", decision, ct);
        Assert.Equal("confirmed", response.Value?.State);
        Assert.Equal(new RespondToCollaborationInvite("123", true), probe.Command);
        Assert.Equal($"admin.customer.collaboration:{decision.RequestId:N}", probe.CommandIdentity);

        using var collaboratorsResponse = JsonDocument.Parse("""{"data":[{"id":"456","username":"creator","inviteStatus":"accepted"}]}""");
        probe.Result = new("listPostCollaborators", InstagramProviderResponseRegistry.DeserializeResponse("listPostCollaborators", collaboratorsResponse.RootElement));
        var collaborators = (await controller.PostCollaborators("123", ct)).Value;
        Assert.Equal("creator", Assert.Single(Assert.IsType<InstagramPostCollaborator[]>(collaborators)).Username);
        Assert.Equal(new PostCollaborators("123"), probe.Read);
    }

    [Fact]
    public async Task PublishingReviewRequiresAnExplicitDecisionAndUsesTheBoundCommandIdentity()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        var decision = new InstagramPostReviewDecision(Guid.NewGuid(), null, "Confirm timing");
        Assert.IsType<BadRequestResult>((await controller.Review("post_123", decision, ct)).Result);
        Assert.Null(probe.Command);
        Assert.Equal("confirmed", (await controller.Review("post_123", decision with { Approve = false }, ct)).Value?.State);
        Assert.Equal(new ReviewPost("post_123", false, "Confirm timing"), probe.Command);
        Assert.Equal($"admin.customer.post-review:{decision.RequestId:N}", probe.CommandIdentity);
    }

    [Fact]
    public async Task PublishingRecyclingUsesBoundCommandsAndRequiresAnExplicitAction()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        var settings = new InstagramPostRecycling(Enabled: true, Gap: 2, Interval: InstagramRecyclingInterval.Week, ClearEndDate: true);
        var request = new InstagramPostRecyclingRequest(Guid.NewGuid(), settings);
        Assert.IsType<BadRequestResult>((await controller.ChangeRecycling("post_123", request with { Stop = true }, ct)).Result);
        Assert.Null(probe.Command);
        Assert.Equal("confirmed", (await controller.ChangeRecycling("post_123", request, ct)).Value?.State);
        Assert.Equal(new SetPostRecycling("post_123", settings), probe.Command);
        Assert.Equal($"admin.customer.post-recycling:{request.RequestId:N}", probe.CommandIdentity);

        var stop = new InstagramPostRecyclingRequest(Guid.NewGuid(), null, Stop: true);
        Assert.Equal("confirmed", (await controller.ChangeRecycling("post_123", stop, ct)).Value?.State);
        Assert.Equal(new StopPostRecycling("post_123"), probe.Command);
        Assert.Equal($"admin.customer.post-recycling:{stop.RequestId:N}", probe.CommandIdentity);
    }

    [Theory]
    [InlineData(InstagramPostAction.Retry, typeof(RetryPost))]
    [InlineData(InstagramPostAction.HideFromHistory, typeof(HidePostFromPublishingHistory))]
    [InlineData(InstagramPostAction.DeleteUnpublished, typeof(DeletePost))]
    [InlineData(InstagramPostAction.EnableComments, typeof(SetPostCommentSettings))]
    [InlineData(InstagramPostAction.DisableComments, typeof(SetPostCommentSettings))]
    public async Task PublishingPostActionsUseTheBoundOperatingPlane(InstagramPostAction action, Type commandType)
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramPublishingController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        var request = new InstagramPostActionRequest(Guid.NewGuid(), action);
        Assert.IsType<BadRequestResult>((await controller.ChangePost("post_123", request with { Action = null }, ct)).Result);
        Assert.Null(probe.Command);
        Assert.Equal("confirmed", (await controller.ChangePost("post_123", request, ct)).Value?.State);
        Assert.Equal(commandType, probe.Command?.GetType());
        if (probe.Command is SetPostCommentSettings settings)
            Assert.Equal(new SetPostCommentSettings("post_123", action == InstagramPostAction.EnableComments), settings);
        Assert.Equal($"admin.customer.post-action:{request.RequestId:N}", probe.CommandIdentity);
    }

    [Fact]
    public async Task InboxCustomerActionsUseSeparateIdempotentCommands()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramInboxController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var commandId = Guid.NewGuid();
        var removal = new InstagramInboxRemoval(commandId, false);
        Assert.IsType<UnauthorizedResult>((await controller.RemoveProviderCopy("thread_42", removal, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        Assert.IsType<BadRequestResult>((await controller.RemoveProviderCopy("thread_42", removal, ct)).Result);
        Assert.Null(probe.Command);

        var options = new InstagramMessageOptions(Interactive: new(QuickReplies: [new("More", "more")]));
        var send = await controller.Send("thread_42", new(commandId, "Hello", null, null, options), ct);
        Assert.Equal("confirmed", send.Value?.State);
        Assert.Equal(new SendMessage("thread_42", "Hello", Options: options), probe.Command);
        Assert.Equal($"admin.customer.inbox.send:{commandId:N}", probe.CommandIdentity);

        var archive = new InstagramInboxConversationChange(commandId, InstagramInboxConversationAction.Archive);
        controller.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        Assert.Equal(403, Assert.IsType<StatusCodeResult>((await controller.ChangeConversation("thread_42", archive, ct)).Result).StatusCode);
        Assert.IsType<SendMessage>(probe.Command);
        controller.Request.Headers.Remove("Sec-Fetch-Site");
        Assert.Equal("confirmed", (await controller.ChangeConversation("thread_42", archive, ct)).Value?.State);
        Assert.Equal(new SetConversationStatus("thread_42", "archived"), probe.Command);
        Assert.Equal($"admin.customer.inbox.change:{commandId:N}", probe.CommandIdentity);
        var read = new InstagramInboxConversationChange(Guid.NewGuid(), InstagramInboxConversationAction.MarkRead);
        Assert.Equal("confirmed", (await controller.ChangeConversation("thread_42", read, ct)).Value?.State);
        Assert.Equal(new MarkRead("thread_42"), probe.Command);
        Assert.Equal($"admin.customer.inbox.change:{read.RequestId:N}", probe.CommandIdentity);

        var reaction = new InstagramInboxReactionChange(Guid.NewGuid(), "message_1", "👍", false);
        Assert.Equal("confirmed", (await controller.ReactToMessage("thread_42", reaction, ct)).Value?.State);
        Assert.Equal(new React("thread_42", "message_1", "👍"), probe.Command);
        Assert.Equal($"admin.customer.inbox.reaction:{reaction.RequestId:N}", probe.CommandIdentity);
        Assert.IsType<BadRequestResult>((await controller.ReactToMessage("thread_42", reaction with { Remove = true }, ct)).Result);

        var result = await controller.RemoveProviderCopy("thread_42", removal with { Confirmed = true }, ct);
        Assert.Equal("confirmed", result.Value?.State);
        Assert.Equal(new DeleteInboxCopy("thread_42"), probe.Command);
        Assert.Equal($"admin.customer.inbox.remove-copy:{commandId:N}", probe.CommandIdentity);
    }

    [Fact]
    public async Task PrivateCommentReplyRequiresAProductSessionAndUsesTheBoundTenantOperatingPlane()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var probe = new OperatingPlaneProbe(tenant, principal.TenantId, ct);
        var controller = new InstagramCommentsController(GetRequiredService<VitreumRequestSession>(), new(tenant, probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var interactive = new InstagramInteractiveMessage(QuickReplies: [new("Details", "details")]);
        var change = new InstagramCommentChange(Guid.NewGuid(), InstagramCommentAction.ReplyPrivately,
            null, "account:post:comment", "Reply", interactive);
        Assert.IsType<UnauthorizedResult>((await controller.Change(change, ct)).Result);
        Assert.Null(probe.Command);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        Assert.IsType<BadRequestResult>((await controller.Change(change with { Action = InstagramCommentAction.Hide }, ct)).Result);
        Assert.Null(probe.Command);
        Assert.Equal("confirmed", (await controller.Change(change, ct)).Value?.State);
        Assert.Equal(new PrivateReply("account:post:comment", "Reply", interactive), probe.Command);
        Assert.Equal($"admin.customer.comments.change:{change.RequestId:N}", probe.CommandIdentity);
    }

    [Fact]
    public async Task PublishingUsageExposesTheBoundAccountsUtcDayAndLiveQuota()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var session = await identity.StartSessionAsync(principal.UserId, ct);
        var probe = new OperatingPlaneProbe(GetRequiredService<ICurrentTenant>(), principal.TenantId, ct);
        var controller = new InstagramPublishingController(
            GetRequiredService<VitreumRequestSession>(),
            new AdminInstagramOperations(GetRequiredService<ICurrentTenant>(), probe))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var day = new DateOnly(2026, 12, 14);
        Assert.IsType<UnauthorizedResult>((await controller.DailyUsage(day, ct)).Result);
        controller.Request.Headers.Cookie = $"vitreum_session={session:N}";
        using var daily = JsonDocument.Parse("""
            {"accountId":"provider-only","date":"2026-12-14","limit":25,"used":2,"remaining":23,"resetsAt":"2026-12-15T00:00:00Z"}
            """);
        probe.Result = new("getAccountDailyPostUsage",
            InstagramProviderResponseRegistry.DeserializeResponse("getAccountDailyPostUsage", daily.RootElement));
        var usage = (await controller.DailyUsage(day, ct)).Value;
        Assert.Equal(day, Assert.IsType<DailyUsage>(probe.Read).Date);
        Assert.Equal(new InstagramPostUsage(day, 25, 2, 23, DateTimeOffset.Parse("2026-12-15T00:00:00Z",
            System.Globalization.CultureInfo.InvariantCulture)), usage);

        using var live = JsonDocument.Parse("""
            {"platform":"instagram","canPostMore":true,"quotaUsage":2,"quotaTotal":25,"quotaDurationSeconds":86400}
            """);
        probe.Result = new("getPublishingLimits",
            InstagramProviderResponseRegistry.DeserializeResponse("getPublishingLimits", live.RootElement));
        Assert.Equal(new InstagramPublishingQuota(true, 2, 25, 86400), (await controller.PublishingQuota(ct)).Value);
        Assert.IsType<PublishingLimits>(probe.Read);
    }

    [Fact]
    public async Task EditedAndUnsentMessagesMutateOnlyTheMatchingTenantConversation()
    {
        var ct = TestContext.Current.CancellationToken;
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var binding = Guid.NewGuid();
        var delivery = Guid.NewGuid().ToString("N");
        var message = Guid.NewGuid().ToString("N");
        var time = DateTimeOffset.UtcNow;
        var context = new SocialEventContext(tenant, binding, delivery, time);

        await Dispatch(tenant, new SocialMessageReceivedEto(tenant, binding, "zernio", delivery,
            "thread", message, "person", "original", time, Historical: true, Actionable: false));
        await Dispatch(otherTenant, new SocialMessageReceivedEto(otherTenant, Guid.NewGuid(), "zernio", Guid.NewGuid().ToString("N"),
            "thread", message, "person", "other tenant", time, Historical: true, Actionable: false));

        await Dispatch(tenant, new SocialMessageLifecycleEto(context, "thread", message, SocialMessageChange.Edited, time.AddMinutes(1), "edited"));
        Assert.Equal("edited", await ReadText(tenant));
        await Dispatch(tenant, new SocialMessageLifecycleEto(context, "thread", message, SocialMessageChange.Deleted, time.AddMinutes(2)));
        await Dispatch(tenant, new SocialMessageLifecycleEto(context, "thread", message, SocialMessageChange.Edited, time.AddMinutes(3), "late edit"));
        Assert.Equal("", await ReadText(tenant));
        Assert.Equal("other tenant", await ReadText(otherTenant));

        async Task Dispatch<T>(Guid tenantId, T evt) where T : class
        {
            using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
            using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
            await GetRequiredService<IDistributedEventBus>().PublishAsync(evt, onUnitOfWorkComplete: false);
            await uow.CompleteAsync(ct);
        }

        async Task<string> ReadText(Guid tenantId)
        {
            using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
            using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
            var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
            var text = await db.Database.SqlQuery<string>($"""
                SELECT "Text" AS "Value" FROM "VitreumAdminMessages"
                WHERE "TenantId" = {tenantId} AND "ProviderMessageId" = {message}
                """).SingleAsync(ct);
            await uow.CompleteAsync(ct);
            return text;
        }
    }

    private sealed class OperatingPlaneProbe(ICurrentTenant currentTenant, Guid tenant, CancellationToken cancellation)
        : IInstagramOperatingPlane
    {
        public InstagramProviderResult Result { get; set; } = new("test.operation", new TestPayload());
        public InstagramWriteResult Write { get; set; } = new("resource", "confirmed");
        public InstagramRead? Read { get; private set; }
        public InstagramCommand? Command { get; private set; }
        public SocialPageRequest? Page { get; private set; }
        public InstagramPost? Post { get; private set; }
        public string? CommandIdentity { get; private set; }
        public string? ResourceId { get; private set; }

        public Task<InstagramProviderResult> ReadAsync(InstagramRead request, SocialPageRequest? page, CancellationToken cancellationToken)
        {
            VerifyScope(cancellationToken);
            Read = request;
            Page = page;
            return Task.FromResult(Result);
        }

        public Task<InstagramWriteResult> ExecuteAsync(string commandIdentity, InstagramCommand command, CancellationToken cancellationToken)
        {
            VerifyScope(cancellationToken);
            CommandIdentity = commandIdentity;
            Command = command;
            return Task.FromResult(Write);
        }

        public Task<InstagramWriteResult> PublishAsync(string commandIdentity, InstagramPost post, CancellationToken cancellationToken)
        {
            VerifyScope(cancellationToken);
            CommandIdentity = commandIdentity;
            Post = post;
            return Task.FromResult(Write);
        }

        public Task<InstagramWriteResult> ResolveCommandAsync(string commandIdentity, string resourceId, CancellationToken cancellationToken)
        {
            VerifyScope(cancellationToken);
            CommandIdentity = commandIdentity;
            ResourceId = resourceId;
            return Task.FromResult(Write);
        }

        public Task<SocialPage<InstagramResource>> ListPostsAsync(Posts request, SocialPageRequest page, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private void VerifyScope(CancellationToken cancellationToken)
        {
            Assert.Equal(tenant, currentTenant.Id);
            Assert.Equal(cancellation, cancellationToken);
        }
    }

    private sealed record TestPayload : IInstagramProviderPayload;
}
