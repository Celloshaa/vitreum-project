using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class ZernioRestV2GatewayTests
{
    [Fact]
    public void OperatorPublishingKeepsNativeAnnotationsInsideProviderBoundaryAndChecksDestination()
    {
        const string post = """
            {"id":"editable","status":"draft","title":null,"content":"Updated caption","contentNotRetained":false,
             "profileId":"profile","createdBy":"test","queueId":null,"fromQueue":false,"recycling":{"enabled":false,"gap":null,"gapFreq":"week","startDate":null,"expireCount":null,"expireDate":null,"recycleCount":0,"nextRecycleAt":null,"lastRecycledAt":null,"contentVariations":[],"contentVariationIndex":0},"recycledFromPostId":null,"externalId":"original-command",
             "scheduledFor":"2026-12-12T00:00:00Z","timezone":null,"visibility":null,"tags":[],"hashtags":[],"mentions":[],
             "mediaItems":[],"platforms":[{"id":"destination","accountId":"mine","profileId":"profile","status":"pending",
             "scheduledFor":null,"publishedAt":null,"platformPostId":null,"platformPostUrl":null,"customContent":null,
             "customMedia":[],"error":null,"publishAttempts":0,"publishRetries":0,"removedFromPlatformAt":null,"platformError":null,"deferral":null,
             "platform":"instagram"}],"createdAt":"2026-12-12T00:00:00Z","updatedAt":"2026-12-12T00:00:00Z"}
            """;
        const string request = """
            {"profileId":"profile","platforms":[{"platform":"instagram","accountId":"mine"}],
             "content":"caption","isDraft":true,"metadata":{"campaign":{"id":"campaign-42","approved":true}}}
            """;
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.Created, post);
        f.Handler.Enqueue(HttpStatusCode.OK, post);
        f.Handler.Enqueue(HttpStatusCode.OK, post);
        f.Handler.Enqueue(HttpStatusCode.OK, """{"valid":true,"issues":[],"destinations":[{"platform":"instagram","accountId":"mine","characters":{"count":7,"limit":2200},"tiktokDirectPost":null}]}""");
        var create = JsonSerializer.Deserialize<InstagramProviderCreatePostRequest>(request, ZernioV2Client.JsonOptions)!;
        Assert.Equal("editable", f.Gateway.CreateInstagramPostDefinition("profile", "mine", create, "operator-post").RequirePayload<InstagramProviderPost>().Id);
        Assert.Throws<ArgumentException>(() => f.Gateway.CreateInstagramPostDefinition("profile", "other", create, "foreign"));
        var patch = new InstagramProviderUpdatePostRequest { Metadata = create.Metadata };
        Assert.Equal("editable", f.Gateway.UpdateInstagramPostDefinition("profile", "mine", "editable", patch, "operator-patch").RequirePayload<InstagramProviderPost>().Id);
        Assert.True(f.Gateway.ValidateInstagramPostDefinition("profile", "mine",
            JsonSerializer.Deserialize<InstagramProviderValidatePostRequest>(request, ZernioV2Client.JsonOptions)!).RequirePayload<InstagramProviderPostValidation>().Valid);
        foreach (var index in new[] { 0, 2, 3 })
        {
            using var body = JsonDocument.Parse(f.Handler.Requests[index].Body!);
            Assert.Equal("campaign-42", body.RootElement.GetProperty("metadata").GetProperty("campaign").GetProperty("id").GetString());
        }
        Assert.Equal("operator-post", f.Handler.Requests[0].IdempotencyKey);
        Assert.Equal("operator-patch", f.Handler.Requests[2].IdempotencyKey);
        f.Handler.Enqueue(HttpStatusCode.OK, post.Replace("\"profileId\":\"profile\"", "\"profileId\":\"foreign\"", StringComparison.Ordinal));
        Assert.Equal("post_scope_mismatch", Assert.Throws<ZernioGatewayException>(() =>
            f.Gateway.UpdateInstagramPostDefinition("profile", "mine", "editable", patch, "foreign-scope")).ProviderCode);
    }

    [Fact]
    public void CreateProfileUsesV2BearerAuthAndStableIdempotencyHeader()
    {
        var fixture = CreateFixture();
        fixture.Handler.Enqueue(HttpStatusCode.Created, """{"id":"profile-1"}""");

        var profileId = fixture.Gateway.CreateProfile("Vitreum tenant", "vitreum-profile:tenant-1");

        Assert.Equal("profile-1", profileId);
        var request = Assert.Single(fixture.Handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.zernio.com/v2/profiles", request.Url);
        Assert.Equal("Bearer test-key", request.Authorization);
        Assert.Equal("vitreum-profile:tenant-1", request.IdempotencyKey);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("Vitreum tenant", body.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public void InstagramLoginAppliesVitreumBrandingBeforeCreatingConnection()
    {
        var fixture = CreateFixture(new Dictionary<string, string?>
        {
            ["ZERNIO_CONNECT_LOGO_URL"] = "https://vitreum.7x0.ir/logo.svg",
            ["ZERNIO_CONNECT_PAGE_COLOR"] = "#060607",
            ["ZERNIO_CONNECT_PRIVACY_URL"] = "https://vitreum.7x0.ir/privacy",
            ["ZERNIO_CONNECT_DOMAIN"] = "connect.vitreum.example"
        });
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":"https://vitreum.7x0.ir/logo.svg"}}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        fixture.Handler.Enqueue(HttpStatusCode.Created,
            """{"id":"conn-1","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":"https://connect.vitreum.example/start"}""");

        var url = fixture.Gateway.GetInstagramAuthorizationUrl(
            "profile-1",
            "https://vitreum.7x0.ir/instagram/callback",
            reconnectAccountId: null,
            expectedPlatformUserId: null);

        Assert.Equal("https://connect.vitreum.example/start", url);
        Assert.Equal(3, fixture.Handler.Requests.Count);

        var branding = fixture.Handler.Requests[0];
        Assert.Equal(new HttpMethod("PATCH"), branding.Method);
        Assert.Equal("https://api.zernio.com/v2/connections/settings", branding.Url);
        using (var body = JsonDocument.Parse(branding.Body!))
        {
            var welcome = body.RootElement.GetProperty("welcomeScreen");
            Assert.True(welcome.GetProperty("showByDefault").GetBoolean());
            Assert.Equal("Vitreum", welcome.GetProperty("brandName").GetString());
            Assert.Equal("https://vitreum.7x0.ir/logo.svg", welcome.GetProperty("logoUrl").GetString());
            var theme = welcome.GetProperty("theme");
            Assert.Equal("Connect Instagram to Vitreum", theme.GetProperty("heading").GetString());
            Assert.Equal("#060607", theme.GetProperty("pageColor").GetString());
            Assert.Equal("https://vitreum.7x0.ir/privacy", theme.GetProperty("privacyUrl").GetString());
            Assert.False(theme.TryGetProperty("termsUrl", out _));
        }

        var connect = fixture.Handler.Requests[2];
        Assert.Equal(HttpMethod.Post, connect.Method);
        Assert.Equal("https://api.zernio.com/v2/connections", connect.Url);
        using (var body = JsonDocument.Parse(connect.Body!))
        {
            var root = body.RootElement;
            Assert.Equal("instagram", root.GetProperty("platform").GetString());
            Assert.Equal("instagram_login", root.GetProperty("loginMethod").GetString());
            Assert.False(root.TryGetProperty("oauthAppId", out _));
            Assert.False(root.TryGetProperty("reconnectAccountId", out _));
            Assert.False(root.TryGetProperty("expectedPlatformUserId", out _));
            var scopes = root.GetProperty("scopes").EnumerateArray().Select(static value => value.GetString()).ToArray();
            Assert.Contains("messaging_read", scopes);
            Assert.Contains("comments_read", scopes);
        }
    }

    [Fact]
    public void ReconnectUsesCanonicalProviderAccountId()
    {
        var fixture = CreateFixture(new Dictionary<string, string?>
        {
            ["ZERNIO_CONNECT_DOMAIN"] = "connect.vitreum.example"
        });
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        fixture.Handler.Enqueue(HttpStatusCode.Created,
            """{"id":"conn-2","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":"https://connect.vitreum.example/reconnect"}""");

        _ = fixture.Gateway.GetInstagramAuthorizationUrl(
            "profile-1",
            "https://future-vitreum.example/instagram/callback",
            "account-1",
            "platform-user-1");

        using var body = JsonDocument.Parse(fixture.Handler.Requests[2].Body!);
        Assert.Equal("account-1", body.RootElement.GetProperty("reconnectAccountId").GetString());
        Assert.Equal("platform-user-1", body.RootElement.GetProperty("expectedPlatformUserId").GetString());
    }

    [Fact]
    public void FacebookLoginIsSupportedWithoutUnsupportedCustomOAuthApp()
    {
        var fixture = CreateFixture(new Dictionary<string, string?>
        {
            ["ZERNIO_INSTAGRAM_LOGIN_METHOD"] = "facebook_login",
            ["ZERNIO_CONNECT_DOMAIN"] = "connect.vitreum.example"
        });
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        fixture.Handler.Enqueue(HttpStatusCode.Created,
            """{"id":"conn-fb","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":"https://connect.vitreum.example/oauth"}""");

        _ = fixture.Gateway.GetInstagramAuthorizationUrl(
            "profile-1",
            "https://future-vitreum.example/instagram/callback",
            null,
            null);

        using var body = JsonDocument.Parse(fixture.Handler.Requests[2].Body!);
        Assert.Equal("facebook_login", body.RootElement.GetProperty("loginMethod").GetString());
        Assert.False(body.RootElement.TryGetProperty("oauthAppId", out _));
    }

    [Theory]
    [InlineData("instagram_login")]
    [InlineData("facebook_login")]
    public void ProductConnectionRejectsCustomOAuthAppConfiguration(string loginMethod)
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["ZERNIO_INSTAGRAM_LOGIN_METHOD"] = loginMethod,
            ["ZERNIO_INSTAGRAM_OAUTH_APP_ID"] = "custom-app"
        });

        var error = Assert.Throws<InvalidOperationException>(() =>
            ZernioV2Contract.FromConfiguration(configuration));

        Assert.Contains("not permitted by the current Vitreum product connection policy", error.Message);
    }

    [Fact]
    public void AccountReadUsesV2HealthAndPreservesProviderErrorDetail()
    {
        var fixture = CreateFixture();
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"id":"account-1","platform":"instagram","profileId":"profile-1","platformUserId":"ig-1","username":"vitreum_test","displayName":null,"profilePicture":null,"profileUrl":null,"status":"connected","parkedAt":null,"platformStatus":"active","parentAccountId":null,"createdAt":"2026-12-10T00:00:00Z","updatedAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"id":"account-1","platform":"instagram","username":"vitreum_test","displayName":null,"profileId":"profile-1","ownerUserId":"owner","status":"error","needsReconnect":true,"canPost":false,"canFetchAnalytics":false,"analyticsSupported":true,"scopeAreas":null,"tokenValid":false,"tokenExpiresAt":null,"tokenExpiresIn":null,"tokenNeedsRefresh":true,"issues":["token_invalid"],"messagingRestriction":null,"publishingRestriction":null,"analyticsSync":null,"analyticsOff":null,"inboundActivity":null,"coexistenceHistorySync":null,"postingDelay":{},"disconnectReason":"provider_error","disconnectionType":"unintentional","unhealthySince":"2026-12-10T00:00:00Z","providerError":{"code":"190","subcode":"463","error":"OAuthException","message":"Session expired","errorCodes":[190,463]}}""");

        var account = fixture.Gateway.GetInstagramAccount("profile-1", "account-1");

        Assert.NotNull(account);
        Assert.False(account.Healthy);
        Assert.True(account.Health!.NeedsReconnect);
        Assert.False(account.Health.TokenValid);
        Assert.Equal("190", account.Health.ProviderError!.Code);
        Assert.Equal("463", account.Health.ProviderError.Subcode);
        Assert.Equal("OAuthException", account.Health.ProviderError.Error);
    }

    [Fact]
    public void AccountCapabilitiesRemainProviderInternalAndTyped()
    {
        var fixture = CreateFixture();
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"accountId":"account-1","platform":"instagram","accountType":"page","usable":true,"unusableReason":null,"posting":{"available":true},"inbox":{"messages":{"available":true},"comments":{"available":true,"actions":["reply","hide","private_reply"]},"mentions":{"available":true}},"messagingProfile":{"available":true},"analytics":{"available":true}}""");

        var capabilities = fixture.Administration.GetAccountCapabilities("account-1");

        Assert.True(capabilities.Usable);
        Assert.True(capabilities.PostingAvailable);
        Assert.True(capabilities.MessagingAvailable);
        Assert.True(capabilities.CommentsAvailable);
        Assert.Contains("private_reply", capabilities.CommentActions);
        Assert.True(capabilities.MentionsAvailable);
        Assert.True(capabilities.AnalyticsAvailable);
    }

    [Fact]
    public void ProviderAdministrationCoversOAuthInvitesAndBrandedDomains()
    {
        var fixture = CreateFixture();
        fixture.Handler.Enqueue(HttpStatusCode.Created,
            """{"id":"app-1","platform":"instagram","label":"Vitreum Instagram","clientId":"client-1","metaAppId":null,"hasSlackSigningSecret":false,"scopeAreas":["posting","messaging"],"status":"unchecked","lastCheckedAt":null,"lastError":null,"accountCount":0,"redirectUri":"https://connect.vitreum.example/oauth/callback","callbackOnConnectDomain":true,"webhook":null,"sharedWebhookUrl":null,"slackEvents":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.Created,
            """{"id":"invite-1","platform":"instagram","profileId":"profile-1","accountId":null,"loginMethod":"instagram_login","status":"pending","inviteUrl":"https://connect.vitreum.example/invite/1","expiresAt":"2026-12-17T00:00:00Z","usedAt":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.Created,
            """{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"pending","connectEnabled":false,"ownershipVerified":false,"records":[{"type":"CNAME","name":"connect.vitreum.example","host":"connect","value":"connect.zernio.com"}],"activatedAt":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":false,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}""");

        var app = fixture.Administration.CreateOAuthApp(new ZernioOAuthAppWrite(
            "Vitreum Instagram",
            "instagram",
            "client-1",
            "secret-1",
            ["posting", "messaging"],
            CallbackOnConnectDomain: true));
        var invite = fixture.Administration.CreateConnectionInvite(new ZernioConnectionInviteWrite(
            "profile-1",
            "instagram_login"));
        var domain = fixture.Administration.CreateConnectionDomain("connect.vitreum.example");
        var checkedDomain = fixture.Administration.CheckConnectionDomain(domain.Id);
        var enabledDomain = fixture.Administration.UpdateConnectionDomain(domain.Id, connectEnabled: true);

        Assert.True(app.CallbackOnConnectDomain);
        Assert.Equal(0, Assert.IsType<InstagramProviderOAuthApp>(app.Details).AccountCount);
        Assert.Equal("vitreum.example", Assert.IsType<InstagramProviderConnectionDomain>(domain.Details).Zone);
        Assert.StartsWith("https://connect.vitreum.example", app.RedirectUri);
        Assert.StartsWith("https://connect.vitreum.example", invite.InviteUrl);
        Assert.True(checkedDomain.OwnershipVerified);
        Assert.True(enabledDomain.ConnectEnabled);

        // Existing host-only administration retains full diagnostics on every read/mutation.
        fixture.Handler.Enqueue(HttpStatusCode.OK, """{"id":"app-1","platform":"instagram","label":"Vitreum Instagram","clientId":"client-1","metaAppId":null,"hasSlackSigningSecret":false,"scopeAreas":["posting","messaging"],"status":"unchecked","lastCheckedAt":null,"lastError":null,"accountCount":0,"redirectUri":"https://connect.vitreum.example/oauth/callback","callbackOnConnectDomain":true,"webhook":null,"sharedWebhookUrl":null,"slackEvents":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK, """{"id":"app-1","platform":"instagram","label":"Vitreum Instagram","clientId":"client-1","metaAppId":null,"hasSlackSigningSecret":false,"scopeAreas":["posting","messaging"],"status":"unchecked","lastCheckedAt":null,"lastError":null,"accountCount":0,"redirectUri":"https://connect.vitreum.example/oauth/callback","callbackOnConnectDomain":true,"webhook":null,"sharedWebhookUrl":null,"slackEvents":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK, """{"id":"app-1","platform":"instagram","label":"Vitreum Instagram","clientId":"client-1","metaAppId":null,"hasSlackSigningSecret":false,"scopeAreas":["posting","messaging"],"status":"unchecked","lastCheckedAt":null,"lastError":null,"accountCount":0,"redirectUri":"https://connect.vitreum.example/oauth/callback","callbackOnConnectDomain":true,"webhook":null,"sharedWebhookUrl":null,"slackEvents":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.NoContent, "");
        fixture.Handler.Enqueue(HttpStatusCode.OK, """{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"pending","connectEnabled":false,"ownershipVerified":false,"records":[{"type":"CNAME","name":"connect.vitreum.example","host":"connect","value":"connect.zernio.com"}],"activatedAt":null,"createdAt":"2026-12-10T00:00:00Z"}""");
        fixture.Handler.Enqueue(HttpStatusCode.NoContent, "");
        Assert.NotNull(fixture.Administration.GetOAuthApp(app.Id).Details);
        Assert.NotNull(fixture.Administration.UpdateOAuthApp(app.Id, new(Label: "Vitreum")).Details);
        Assert.NotNull(fixture.Administration.CheckOAuthApp(app.Id).Details);
        fixture.Administration.DeleteOAuthApp(app.Id);
        Assert.NotNull(fixture.Administration.GetConnectionDomain(domain.Id).Details);
        fixture.Administration.DeleteConnectionDomain(domain.Id);

        using var oauthBody = JsonDocument.Parse(fixture.Handler.Requests[0].Body!);
        Assert.True(oauthBody.RootElement.GetProperty("callbackOnConnectDomain").GetBoolean());
        Assert.Equal("secret-1", oauthBody.RootElement.GetProperty("clientSecret").GetString());
        using var inviteBody = JsonDocument.Parse(fixture.Handler.Requests[1].Body!);
        Assert.Equal("instagram", inviteBody.RootElement.GetProperty("platform").GetString());
        Assert.Equal("instagram_login", inviteBody.RootElement.GetProperty("loginMethod").GetString());
    }

    [Fact]
    public void CompleteConnectionSupportsFacebookLoginSecondarySelection()
    {
        var fixture = CreateFixture();
        fixture.Handler.Enqueue(HttpStatusCode.OK,
            """{"id":"conn-fb","platform":"instagram","profileId":"profile-1","status":"connected","accountIds":["account-1"],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":null}""");

        var result = fixture.Administration.CompleteConnection("conn-fb", ["page-option-1"]);

        Assert.Equal("connected", result.Status);
        Assert.Equal("account-1", Assert.Single(result.AccountIds));
        using var body = JsonDocument.Parse(Assert.Single(fixture.Handler.Requests).Body!);
        var optionIds = body.RootElement.GetProperty("optionIds").EnumerateArray().ToArray();
        Assert.Equal("page-option-1", Assert.Single(optionIds).GetString());
    }

    [Fact]
    public void LifecycleAdministrationUsesTypedLosslessV2Contracts()
    {
        var fixture = CreateFixture();
        const string profile =
            """{"id":"profile-1","name":"Vitreum","description":null,"color":null,"timezone":"UTC","externalId":null,"isDefault":true,"contentRetention":"all","effectiveContentRetention":"standard","maxOutboundCallsPerHour":null,"maxDailyCallSpendUsd":null,"maxForwardedMinutesPerDay":null,"createdAt":"2026-12-11T00:00:00Z","updatedAt":"2026-12-11T00:00:00Z","futureProfileField":{"retained":true}}""";
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"data":[{"id":"profile-1","name":"Vitreum","description":null,"color":null,"timezone":"UTC","externalId":null,"isDefault":true,"contentRetention":"all","effectiveContentRetention":"standard","maxOutboundCallsPerHour":null,"maxDailyCallSpendUsd":null,"maxForwardedMinutesPerDay":null,"createdAt":"2026-12-11T00:00:00Z","updatedAt":"2026-12-11T00:00:00Z","futureListedField":"kept"}],"pagination":{"nextCursor":"cursor-2","hasMore":true}}""");
        fixture.Handler.Enqueue(HttpStatusCode.OK, profile);
        fixture.Handler.Enqueue(HttpStatusCode.OK, profile);
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"data":[{"id":"account-1","platform":"instagram","profileId":"profile-1","platformUserId":"ig-1","username":"vitreum","displayName":null,"profilePicture":null,"profileUrl":null,"status":"connected","parkedAt":null,"platformStatus":"active","parentAccountId":null,"isActive":true,"needsReconnection":false,"tokenExpiresAt":null,"isEnabled":true,"managedByZernio":true,"requestedScopeAreas":[],"oauthAppId":null,"rateLimitedUntil":null,"messagingRestriction":null,"xCapabilities":null,"xCapabilitiesAutoDisabled":null,"createdAt":"2026-12-11T00:00:00Z","updatedAt":"2026-12-11T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"conn-1","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-11T00:00:00Z","expiresAt":"2026-12-11T01:00:00Z","authUrl":"https://connect.example/start","futureConnectionField":42}""");

        var profiles = fixture.Administration
            .ListProfiles(new SocialPageRequest("cursor-1", 25))
            .RequirePayload<InstagramProviderListProfilesResponse>();
        var listed = Assert.Single(profiles.Data);
        var fetched = fixture.Administration
            .GetProfile("profile-1")
            .RequirePayload<InstagramProviderProfile>();
        var updated = fixture.Administration
            .UpdateProfile(
                "profile-1",
                new InstagramProviderUpdateProfileRequest { Name = "Updated" })
            .RequirePayload<InstagramProviderProfile>();
        var accounts = fixture.Administration
            .ListAccounts(
                "profile-1",
                new SocialPageRequest(Size: 10))
            .RequirePayload<InstagramProviderListAccountsResponse>();
        var account = Assert.Single(accounts.Data);
        var connection = fixture.Administration
            .CreateConnectionCode(
                "conn-1",
                new InstagramProviderCreateConnectionCodeRequest
                {
                    Code = "123456",
                    State = "opaque-state"
                })
            .RequirePayload<InstagramProviderConnection>();

        Assert.Equal("cursor-2", profiles.Pagination.NextCursor);
        Assert.Equal("profile-1", listed.Id);
        Assert.True(listed.ExtensionData!.ContainsKey("futureListedField"));
        Assert.Equal("profile-1", fetched.Id);
        Assert.True(fetched.ExtensionData!.ContainsKey("futureProfileField"));
        Assert.Equal("profile-1", updated.Id);
        Assert.Equal("account-1", account.Id);
        Assert.Equal("conn-1", connection.Id);
        Assert.True(connection.ExtensionData!.ContainsKey("futureConnectionField"));

        Assert.Equal(
            "https://api.zernio.com/v2/profiles?limit=25&cursor=cursor-1",
            fixture.Handler.Requests[0].Url);
        Assert.Equal(
            "https://api.zernio.com/v2/profiles/profile-1",
            fixture.Handler.Requests[1].Url);
        Assert.Equal(
            new HttpMethod("PATCH"),
            fixture.Handler.Requests[2].Method);
        Assert.Contains(
            "profileId=profile-1",
            fixture.Handler.Requests[3].Url,
            StringComparison.Ordinal);
        Assert.Contains(
            "platform=instagram",
            fixture.Handler.Requests[3].Url,
            StringComparison.Ordinal);
        Assert.Equal(
            "https://api.zernio.com/v2/connections/conn-1/code",
            fixture.Handler.Requests[4].Url);
        using var codeBody = JsonDocument.Parse(fixture.Handler.Requests[4].Body!);
        Assert.Equal("123456", codeBody.RootElement.GetProperty("code").GetString());
        Assert.Equal("opaque-state", codeBody.RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public void ConnectionFailsClosedWhenCustomConnectDomainIsNotConfigured()
    {
        var fixture = CreateFixture();
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");

        var error = Assert.Throws<ZernioGatewayException>(() =>
            fixture.Gateway.GetInstagramAuthorizationUrl(
                "profile-1",
                "https://future-vitreum.example/instagram/callback",
                null,
                null));

        Assert.Equal("provider_configuration", error.Code);
        Assert.Equal("connect_domain_not_configured", error.ProviderCode);
        Assert.DoesNotContain(
            fixture.Handler.Requests,
            request => request.Method == HttpMethod.Post &&
                       request.Url == "https://api.zernio.com/v2/connections");
    }

    [Fact]
    public void ConfiguredConnectDomainIsVerifiedOnceAndUsedForReturnedAuthUrls()
    {
        var fixture = CreateFixture(new Dictionary<string, string?>
        {
            ["ZERNIO_CONNECT_DOMAIN"] = "Connect.Vitreum.Example."
        });
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"conn-1","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":"https://connect.vitreum.example/start/1"}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"conn-2","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":"https://connect.vitreum.example/start/2"}""");

        var first = fixture.Gateway.GetInstagramAuthorizationUrl(
            "profile-1",
            "https://future-vitreum.example/instagram/callback",
            null,
            null);
        var second = fixture.Gateway.GetInstagramAuthorizationUrl(
            "profile-1",
            "https://future-vitreum.example/instagram/callback",
            null,
            null);

        Assert.Equal("https://connect.vitreum.example/start/1", first);
        Assert.Equal("https://connect.vitreum.example/start/2", second);
        Assert.Equal(
            1,
            fixture.Handler.Requests.Count(
                request => request.Url.Contains(
                    "/connections/domains",
                    StringComparison.Ordinal)));
        Assert.Equal(
            2,
            fixture.Handler.Requests.Count(
                request => request.Method == HttpMethod.Post &&
                           request.Url == "https://api.zernio.com/v2/connections"));
    }

    [Fact]
    public void ConfiguredConnectDomainFailsClosedBeforeConnectionWhenNotReady()
    {
        var fixture = CreateFixture(new Dictionary<string, string?>
        {
            ["ZERNIO_CONNECT_DOMAIN"] = "connect.vitreum.example"
        });
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":false,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");

        var error = Assert.Throws<ZernioGatewayException>(() =>
            fixture.Gateway.GetInstagramAuthorizationUrl(
                "profile-1",
                "https://future-vitreum.example/instagram/callback",
                null,
                null));

        Assert.Equal("provider_configuration", error.Code);
        Assert.Equal("connect_domain_not_ready", error.ProviderCode);
        Assert.DoesNotContain(
            fixture.Handler.Requests,
            request => request.Method == HttpMethod.Post &&
                       request.Url == "https://api.zernio.com/v2/connections");
    }

    [Fact]
    public void ConfiguredConnectDomainRejectsProviderAuthUrlOnAnotherHost()
    {
        var fixture = CreateFixture(new Dictionary<string, string?>
        {
            ["ZERNIO_CONNECT_DOMAIN"] = "connect.vitreum.example"
        });
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        fixture.Handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"conn-1","platform":"instagram","profileId":"profile-1","status":"awaiting_authorization","accountIds":[],"options":[],"error":null,"createdAt":"2026-12-10T00:00:00Z","expiresAt":"2026-12-10T01:00:00Z","authUrl":"https://zernio.com/connect/1"}""");

        var error = Assert.Throws<ZernioGatewayException>(() =>
            fixture.Gateway.GetInstagramAuthorizationUrl(
                "profile-1",
                "https://future-vitreum.example/instagram/callback",
                null,
                null));

        Assert.Equal("provider_contract", error.Code);
        Assert.Equal("connect_domain_auth_url_mismatch", error.ProviderCode);
    }

    [Fact]
    public void ConnectDomainConfigurationAcceptsHostnameOnly()
    {
        var contract = ZernioV2Contract.FromConfiguration(
            BuildConfiguration(new Dictionary<string, string?>
            {
                ["ZERNIO_CONNECT_DOMAIN"] = "Connect.Vitreum.Example."
            }));

        Assert.Equal("connect.vitreum.example", contract.ConnectDomainHost);

        Assert.Throws<InvalidOperationException>(() =>
            ZernioV2Contract.FromConfiguration(
                BuildConfiguration(new Dictionary<string, string?>
                {
                    ["ZERNIO_CONNECT_DOMAIN"] = "https://connect.vitreum.example"
                })));
    }

    [Fact]
    public void MissingApiKeyFailsBeforeNetworkCall()
    {
        var fixture = CreateFixture(new Dictionary<string, string?> { ["ZERNIO_API_KEY"] = null });

        var error = Assert.Throws<ZernioGatewayException>(() =>
            fixture.Gateway.CreateProfile("Vitreum", "key"));

        Assert.Equal("provider_not_configured", error.Code);
        Assert.Empty(fixture.Handler.Requests);
    }

    private static readonly string[] ConnectionTasks = ["MESSAGING"];

    private static string ConnectionJson(string profile = "profile-1", string status = "awaiting_selection", string[]? accounts = null) =>
        JsonSerializer.Serialize(new {
            id = "conn-1", platform = "instagram", profileId = profile, status,
            accountIds = accounts ?? [],
            options = new[] { new { id = "option-1", name = "Instagram account", kind = "profile", detail = (string?)null,
                pictureUrl = (string?)null, metadata = new { username = "vitreum_test", instagramAccountId = "ig-user", followers = 42, tasks = ConnectionTasks } } },
            error = status == "awaiting_selection" ? new { code = "options_truncated", message = "Choose an available account" } : null,
            createdAt = "2026-12-14T00:00:00Z", expiresAt = "2026-12-14T03:00:00Z", authUrl = "https://connect.vitreum.example/connect/conn-1"
        });

    [Fact]
    public void ConnectionOptionsReachProviderWithoutChangingServerOwnedProfileAndRedirect()
    {
        var f = CreateFixture(new Dictionary<string, string?> { ["ZERNIO_CONNECT_DOMAIN"] = "connect.vitreum.example" });
        f.Handler.Enqueue(HttpStatusCode.OK, """{"welcomeScreen":{"showByDefault":true,"brandName":"Vitreum","logoUrl":null}}""");
        f.Handler.Enqueue(HttpStatusCode.OK,
            """{"data":[{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"active","connectEnabled":true,"ownershipVerified":true,"records":[],"activatedAt":"2026-12-10T00:01:00Z","createdAt":"2026-12-10T00:00:00Z"}],"pagination":{"nextCursor":null,"hasMore":false}}""");
        f.Handler.Enqueue(HttpStatusCode.Created, ConnectionJson(status: "awaiting_authorization"));
        var result = f.Gateway.StartInstagramConnection("profile-1", "https://vitreum.example/instagram/callback", null, "expected-user",
            new(Login: InstagramConnectionLogin.Instagram, HostedSelection: false, ForceReauth: true, ExpectedUsername: "@vitreum_test",
                Scopes: ["messaging", "messaging_read"], Welcome: true, BrandName: "Vitreum", PrimaryColor: "#123456",
                LogoUrl: "https://vitreum.example/logo.svg", WelcomeTheme: new(Heading: "Connect Instagram", Font: "sans", CornerRadius: 12)));
        Assert.Equal("conn-1", result.Id);
        using var body = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.Equal("profile-1", body.RootElement.GetProperty("profileId").GetString());
        Assert.Equal("expected-user", body.RootElement.GetProperty("expectedPlatformUserId").GetString());
        Assert.True(body.RootElement.GetProperty("forceReauth").GetBoolean());
        Assert.Equal("Connect Instagram", body.RootElement.GetProperty("welcomeTheme").GetProperty("heading").GetString());
        Assert.False(body.RootElement.GetProperty("welcomeTheme").TryGetProperty("statusLine", out _));
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.StartInstagramConnection("profile-1", "https://vitreum.example/instagram/callback", null, null,
            new(Scopes: ["calendar"])));
    }

    [Fact]
    public void ConnectionSelectionPreservesPartialDiagnosticsMetadataAndUsesStableIdempotency()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson());
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson(status: "connected", accounts: ["account-1"]));
        var result = f.Gateway.SelectInstagramConnection("profile-1", "conn-1", ["option-1"]);
        Assert.Equal("connected", result.Status);
        Assert.Equal("account-1", Assert.Single(result.AccountIds));
        var choice = Assert.Single(result.Options!);
        Assert.Equal("ig-user", choice.InstagramAccountId);
        Assert.Equal(42m, choice.Followers);
        Assert.Equal("POST", f.Handler.Requests[1].Method.Method);
        Assert.StartsWith("vitreum-connection:conn-1:", f.Handler.Requests[1].IdempotencyKey);
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson());
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.SelectInstagramConnection("profile-1", "conn-1", ["not-offered"]));
        Assert.Equal(3, f.Handler.Requests.Count);
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson());
        Assert.Equal("options_truncated", f.Gateway.ReadInstagramConnection("profile-1", "conn-1").ErrorCode);
    }

    [Fact]
    public void ConnectionScopeIsCheckedBeforeWritesAndCodeIsConfinedToRequestBody()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson(profile: "another-tenant"));
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.SubmitInstagramConnectionCode("profile-1", "conn-1", "test-code", "test-state"));
        Assert.Single(f.Handler.Requests);
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson(status: "awaiting_authorization"));
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson(status: "connected", accounts: ["account-1"]));
        var result = f.Gateway.SubmitInstagramConnectionCode("profile-1", "conn-1", "test-code", "test-state");
        Assert.Equal("connected", result.Status);
        var request = f.Handler.Requests.Last();
        Assert.EndsWith("/connections/conn-1/code", request.Url);
        Assert.DoesNotContain("test-code", request.Url);
        Assert.DoesNotContain("test-state", request.IdempotencyKey!);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("test-code", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("test-state", body.RootElement.GetProperty("state").GetString());
        f.Handler.Enqueue(HttpStatusCode.OK, ConnectionJson(status: "connected", accounts: ["account-1"]));
        f.Gateway.SubmitInstagramConnectionCode("profile-1", "conn-1", "test-code", "test-state");
        Assert.Equal(4, f.Handler.Requests.Count); // read-only retry; no second code exchange
    }

    [Fact]
    public void OperatorWebhookConfigurationKeepsFiltersSecretsAndCommandIdentityInTypedBodies()
    {
        var f = CreateFixture();
        const string webhook = """
            {"id":"hook","name":"Instagram ingress","url":"https://vitreum.example/ingress","events":["message.received"],
             "isActive":true,"hasSecret":true,"payloadVersion":2,"customHeaderNames":["X-Owner"],"disabledResourceGroups":[],
             "profileIds":["profile"],"accountIds":["account"],"lastFiredAt":null,"failureCount":0,"disabledAt":null,"disabledReason":null}
            """;
        var request = JsonSerializer.Deserialize<InstagramProviderCreateWebhookRequest>("""
            {"name":"Instagram ingress","url":"https://vitreum.example/ingress","secret":"test-only-signing-key",
             "events":["message.received"],"isActive":true,"customHeaders":{"X-Owner":"test-only-header"},
             "disabledResourceGroups":[],"profileIds":["profile"],"accountIds":["account"]}
            """, ZernioV2Client.JsonOptions)!;
        f.Handler.Enqueue(HttpStatusCode.Created, webhook[..webhook.LastIndexOf('}')] + ",\"secret\":\"test-only-signing-key\"}");
        var created = f.Gateway.CreateWebhook(request, "stable-subscription").RequirePayload<InstagramProviderCreatedWebhook>();
        Assert.Equal("hook", created.Id);
        var sent = Assert.Single(f.Handler.Requests);
        Assert.Equal("stable-subscription", sent.IdempotencyKey);
        Assert.DoesNotContain("test-only-signing-key", sent.Url);
        using (var body = JsonDocument.Parse(sent.Body!))
        {
            Assert.Equal("test-only-signing-key", body.RootElement.GetProperty("secret").GetString());
            Assert.Equal("account", body.RootElement.GetProperty("accountIds")[0].GetString());
            Assert.Equal("profile", body.RootElement.GetProperty("profileIds")[0].GetString());
        }
        f.Handler.Enqueue(HttpStatusCode.OK, webhook);
        Assert.Equal("hook", f.Gateway.GetWebhook("hook").RequirePayload<InstagramProviderWebhook>().Id);
        f.Handler.Enqueue(HttpStatusCode.OK, webhook);
        f.Gateway.UpdateWebhook("hook", new() { IsActive = false, AccountIds = ["account"] });
        Assert.Equal(HttpMethod.Patch, f.Handler.Requests.Last().Method);
        using (var patch = JsonDocument.Parse(f.Handler.Requests.Last().Body!))
            Assert.False(patch.RootElement.GetProperty("isActive").GetBoolean());
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"id\":\"hook\",\"deleted\":true}");
        f.Gateway.DeleteWebhook("hook");
        Assert.Equal(HttpMethod.Delete, f.Handler.Requests.Last().Method);
        Assert.Throws<ArgumentException>(() => f.Gateway.GetWebhook(" "));
        Assert.Throws<ArgumentException>(() => f.Gateway.CreateWebhook(request, ""));
        Assert.Equal(4, f.Handler.Requests.Count);
    }

    [Fact]
    public void OperatorWebhookReadsPreserveCursorAndKeepCredentialsOutOfUrls()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"data\":[],\"pagination\":{\"nextCursor\":\"next\",\"hasMore\":true}}");
        Assert.Equal("next", f.Gateway.ListWebhooks(new("cursor & owner", 5))
            .RequirePayload<InstagramProviderListWebhooksResponse>().Pagination.NextCursor);
        Assert.Contains("cursor=cursor%20%26%20owner", new Uri(f.Handler.Requests.Last().Url).AbsoluteUri);
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"secret\":\"test-only-signing-key\",\"customHeaders\":{\"X-Owner\":\"test-only-header\"}}");
        var credentials = f.Gateway.GetWebhookCredentials("hook/a").RequirePayload<InstagramProviderWebhookCredentials>();
        Assert.Equal("test-only-signing-key", credentials.Secret);
        Assert.EndsWith("/webhooks/hook%2Fa/credentials", f.Handler.Requests.Last().Url);
        Assert.Null(f.Handler.Requests.Last().Body);
    }

    [Fact]
    public void OperatorWebhookDiagnosticsRetainFailureAndRedeliveryIdentity()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"webhookId\":\"hook\",\"event\":\"webhook.test\",\"delivered\":false,\"errorMessage\":null,\"statusCode\":200}");
        Assert.False(f.Gateway.CreateWebhookTest("hook", new()).RequirePayload<InstagramProviderWebhookTest>().Delivered);
        f.Handler.Enqueue(HttpStatusCode.Created, "{\"deliveryId\":\"new-delivery\",\"eventId\":\"original-event\"}");
        var replay = f.Gateway.CreateWebhookRedelivery("hook/a", "delivery/b", "repair-identity")
            .RequirePayload<InstagramProviderCreateWebhookRedeliveryResponse>();
        Assert.Equal("original-event", replay.EventId);
        Assert.EndsWith("/webhooks/hook%2Fa/deliveries/delivery%2Fb/redeliveries", f.Handler.Requests.Last().Url);
        Assert.Equal("repair-identity", f.Handler.Requests.Last().IdempotencyKey);
        Assert.Throws<ArgumentException>(() => f.Gateway.CreateWebhookRedelivery("hook", "delivery", ""));
        Assert.Equal(2, f.Handler.Requests.Count);
    }

    [Fact]
    public void OperatorDeliveryReadsKeepFiltersWithCursorAndEnforceDifferentRetentionWindows()
    {
        var f = CreateFixture();
        var from = DateTimeOffset.Parse("2026-12-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        var filter = new ZernioWebhookDeliveryFilter(from, from.AddDays(10), "failed", "message.received",
            "event & original", IncludePayload: true, WebhookId: "hook");
        const string page = "{\"data\":[],\"pagination\":{\"nextCursor\":null,\"hasMore\":false}}";
        f.Handler.Enqueue(HttpStatusCode.OK, page);
        f.Gateway.ListTeamWebhookDeliveries(new("opaque cursor", 10), filter);
        var request = f.Handler.Requests.Last();
        Assert.Contains("eventId=event%20%26%20original", new Uri(request.Url).AbsoluteUri);
        Assert.Contains("cursor=opaque%20cursor", new Uri(request.Url).AbsoluteUri);
        Assert.Contains("include=payload", request.Url);
        Assert.Contains("webhookId=hook", request.Url);
        Assert.Throws<ArgumentException>(() => f.Gateway.ListWebhookDeliveries("hook", new(), filter));
        Assert.Throws<ArgumentException>(() => f.Gateway.ListWebhookDeliveries("hook", new(), filter with { WebhookId = null }));
        Assert.Throws<ArgumentException>(() => f.Gateway.ListTeamWebhookDeliveries(new(), filter with { To = from.AddDays(31) }));
        f.Handler.Enqueue(HttpStatusCode.OK, page);
        f.Gateway.ListWebhookDeliveries("hook", new(), filter with { WebhookId = null, To = from.AddDays(2) });
        Assert.EndsWith("/webhooks/hook/deliveries", new Uri(f.Handler.Requests.Last().Url).AbsolutePath.Replace("/v2", "", StringComparison.Ordinal));
    }

    [Fact]
    public void OperatorAutomationTrackingSettingsPreserveExplicitFalse()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"commentLinkTrackingEnabled\":true}");
        Assert.True(f.Gateway.GetAutomationSettings().RequirePayload<InstagramProviderAutomationSettings>().CommentLinkTrackingEnabled);
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"commentLinkTrackingEnabled\":false}");
        Assert.False(f.Gateway.UpdateAutomationSettings(false).RequirePayload<InstagramProviderAutomationSettings>().CommentLinkTrackingEnabled);
        using var request = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.False(request.RootElement.GetProperty("commentLinkTrackingEnabled").GetBoolean());
        Assert.Equal(HttpMethod.Patch, f.Handler.Requests.Last().Method);
    }

    [Fact]
    public void WorkspaceHistoryCleanupRequiresConfirmationAndPreservesScope()
    {
        var f = CreateFixture();
        Assert.Throws<ArgumentException>(() => f.Gateway.PurgeConversations(new() { Confirm = false }, "identity"));
        Assert.Empty(f.Handler.Requests);
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"purged\":true,\"accountsPurged\":1,\"deletedConversations\":2,\"deletedMessages\":3}");
        var result = f.Gateway.PurgeConversations(new() { Confirm = true, ProfileId = "profile", AccountId = "account" }, "identity")
            .RequirePayload<InstagramProviderPurgedConversations>();
        Assert.Equal(3, result.DeletedMessages);
        using var request = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.Equal("account", request.RootElement.GetProperty("accountId").GetString());
        Assert.Equal("profile", request.RootElement.GetProperty("profileId").GetString());
        Assert.Equal("identity", f.Handler.Requests.Last().IdempotencyKey);
    }

    [Fact]
    public void WorkspaceSyncRequiresExactProviderConfirmation()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"workspaceId\":\"workspace\",\"enabled\":false}");
        Assert.False(f.Gateway.UpdateWorkspaceInboxSync("workspace", false).RequirePayload<InstagramProviderWorkspaceInboxSync>().Enabled);
        using var request = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.False(request.RootElement.GetProperty("enabled").GetBoolean());
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"workspaceId\":\"other\",\"enabled\":false}");
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.UpdateWorkspaceInboxSync("workspace", false));
    }

    [Fact]
    public void AccountDisconnectReturnsAsyncReceiptAndOnlyLegacyRepeatNormalizesNotFound()
    {
        var f = CreateFixture();
        const string job = "{\"id\":\"disconnect-job\",\"type\":\"account_disconnect\",\"status\":\"queued\",\"progress\":{\"done\":0,\"total\":1},\"result\":null,\"errors\":[]}";
        f.Handler.Enqueue(HttpStatusCode.Accepted, job);
        Assert.Equal("disconnect-job", f.Gateway.DisconnectAccountWithReceipt("account", "disconnect-command", purge: true)
            .RequirePayload<InstagramProviderAccountDisconnectJob>().Id);
        Assert.EndsWith("/accounts/account?purge=true", f.Handler.Requests.Last().Url);
        Assert.Equal("disconnect-command", f.Handler.Requests.Last().IdempotencyKey);
        f.Handler.Enqueue(HttpStatusCode.NotFound, "{\"error\":\"account_not_found\"}");
        f.Gateway.DisconnectAccount("account");
        f.Handler.Enqueue(HttpStatusCode.NotFound, "{\"error\":\"account_not_found\"}");
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.DisconnectAccountWithReceipt("account", "disconnect-command", purge: true));
    }

    [Fact]
    public void InstagramLeadFormCreationPreservesMetaOptionsAndCommandIdentity()
    {
        var f = CreateFixture();
        var request = new InstagramProviderLeadFormRequestOption1
        {
            Platform = "meta", Name = "Instagram enquiries", PrivacyPolicyUrl = "https://example.test/privacy", PageId = "123",
            Questions = [new() { Type = "EMAIL", Key = "email", InlineContext = "Work email" }],
            ShouldEnforceWorkEmail = true, IsOptimizedForQuality = false,
            ContextCard = new() { Title = "Enquiries", Style = new InstagramProviderLeadFormRequestOption1ContextCardStyleValue("PARAGRAPH_STYLE"), Content = ["Details"] },
            CustomDisclaimer = new() { Title = "Consent", Body = "Contact permission", Checkboxes = [new() { Key = "consent", Text = "Contact me", IsRequired = true, IsCheckedByDefault = false }] }
        };
        f.Handler.Enqueue(HttpStatusCode.Created, "{\"id\":\"form-1\",\"name\":\"Instagram enquiries\",\"platform\":\"meta\",\"pageId\":\"123\",\"adAccountId\":null}");
        var form = f.Gateway.CreateAccountLeadForm("instagram-account", request, "form-command").RequirePayload<InstagramProviderCreateAccountLeadFormResponseUnion>().Option1;
        Assert.Equal("form-1", form?.Id);
        var sent = Assert.Single(f.Handler.Requests);
        Assert.EndsWith("/accounts/instagram-account/lead-forms?stage=false", sent.Url);
        Assert.Equal("form-command", sent.IdempotencyKey);
        using var body = JsonDocument.Parse(sent.Body!);
        Assert.False(body.RootElement.GetProperty("isOptimizedForQuality").GetBoolean());
        Assert.Equal("Work email", body.RootElement.GetProperty("questions")[0].GetProperty("inline_context").GetString());
        Assert.False(body.RootElement.GetProperty("customDisclaimer").GetProperty("checkboxes")[0].GetProperty("isCheckedByDefault").GetBoolean());
        f.Handler.Enqueue(HttpStatusCode.Created, "{\"id\":\"form-1\",\"name\":\"Instagram enquiries\",\"platform\":\"linkedin\",\"pageId\":null,\"adAccountId\":\"foreign\"}");
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.CreateAccountLeadForm("instagram-account", request, "wrong-platform"));
    }

    [Fact]
    public void LeadFormSampleLeadRequiresMatchingFormAndRetainsAnswerValues()
    {
        var f = CreateFixture();
        var request = new InstagramProviderCreateLeadFormTestLeadRequest
        {
            AccountId = "instagram-account", FieldData = [new() { Name = "email", Values = ["qa@example.test"] }]
        };
        f.Handler.Enqueue(HttpStatusCode.Created, "{\"id\":\"test-lead\",\"formId\":\"form-1\"}");
        Assert.Equal("test-lead", f.Gateway.CreateLeadFormTestLead("form-1", request, "lead-command").RequirePayload<InstagramProviderCreateLeadFormTestLeadResponse>().Id);
        Assert.Equal("lead-command", f.Handler.Requests.Last().IdempotencyKey);
        using var body = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.Equal("instagram-account", body.RootElement.GetProperty("accountId").GetString());
        Assert.Equal("qa@example.test", body.RootElement.GetProperty("fieldData")[0].GetProperty("values")[0].GetString());
        f.Handler.Enqueue(HttpStatusCode.Created, "{\"id\":\"test-lead\",\"formId\":\"foreign-form\"}");
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.CreateLeadFormTestLead("form-1", request, "mismatch"));
        Assert.Throws<ArgumentException>(() => f.Gateway.CreateLeadFormTestLead("form-1", new() { AccountId = "instagram-account", FieldData = [] }, "invalid"));
        Assert.Equal(2, f.Handler.Requests.Count);
    }

    [Fact]
    public void AutomationQualificationReadsAndDryRunsRetainProviderDecisionsWithoutExecutingSteps()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"schema\":{\"type\":\"object\"},\"triggers\":[]}");
        Assert.Equal("object", f.Gateway.GetAutomationCatalog().RequirePayload<InstagramProviderAutomationCatalog>().Schema.GetProperty("type").GetString());
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"data\":[],\"pagination\":{\"nextCursor\":\"next\",\"hasMore\":true}}");
        Assert.True(f.Gateway.ListAutomationTemplates(new("cursor value", 10), providerTemplates: true).RequirePayload<InstagramProviderListAutomationTemplatesResponse>().Pagination.HasMore);
        Assert.Contains("cursor=cursor%20value", new Uri(f.Handler.Requests.Last().Url).AbsoluteUri);
        Assert.Contains("source=zernio", f.Handler.Requests.Last().Url);
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"id\":\"comment-keyword-dm\",\"name\":\"Comment\",\"description\":\"Instagram comment\",\"publisher\":{\"type\":\"zernio\"},\"version\":1,\"inputs\":[],\"automations\":[]}");
        Assert.Equal("comment-keyword-dm", f.Gateway.GetAutomationTemplate("comment-keyword-dm").RequirePayload<InstagramProviderAutomationTemplate>().Id);
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"kind\":\"comment\",\"sample\":{\"description\":\"Keyword comment\",\"event\":{\"text\":\"price\"}}}");
        var sample = f.Gateway.GetAutomationDryRunSample("automation").RequirePayload<InstagramProviderGetAutomationDryRunSampleResponse>();
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"decision\":{\"wouldRun\":false,\"reason\":\"paused\",\"matched\":[],\"plannedSteps\":[]}}");
        var decision = f.Gateway.CreateAutomationDryRun("automation", new() { Event = sample.Sample.Event }).RequirePayload<InstagramProviderCreateAutomationDryRunResponse>().Decision;
        Assert.False(decision.WouldRun);
        Assert.Equal("paused", decision.Reason);
        Assert.Single(f.Handler.Requests, request => request.Method == HttpMethod.Post);
        Assert.EndsWith("/automations/automation/dry-runs", f.Handler.Requests.Last().Url);
    }

    [Fact]
    public void FullConnectionSettingsKeepThemeFieldsAndExplicitFalse()
    {
        var f = CreateFixture();
        const string settings = "{\"welcomeScreen\":{\"showByDefault\":false,\"brandName\":\"Vitreum\",\"logoUrl\":null,\"theme\":{\"heading\":\"Connect\",\"cornerRadius\":8}}}";
        f.Handler.Enqueue(HttpStatusCode.OK, settings);
        Assert.Equal(8, f.Gateway.ReadConnectionSettings().RequirePayload<InstagramProviderConnectionSettings>().WelcomeScreen.Theme?.CornerRadius);
        f.Handler.Enqueue(HttpStatusCode.OK, settings);
        f.Gateway.UpdateConnectionSettings(new() { WelcomeScreen = new() { ShowByDefault = false,
            BrandName = "Vitreum", Theme = new() { Heading = "Connect", CornerRadius = 8 } } });
        using var request = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.False(request.RootElement.GetProperty("welcomeScreen").GetProperty("showByDefault").GetBoolean());
        Assert.Equal(8, request.RootElement.GetProperty("welcomeScreen").GetProperty("theme").GetProperty("cornerRadius").GetInt32());
    }

    [Fact]
    public void OperatorProfileCreationCarriesIsolationIdentityAndRetentionSettings()
    {
        var f = CreateFixture();
        f.Handler.Enqueue(HttpStatusCode.Created, """{"id":"profile-1","name":"Vitreum","description":"Workspace","color":"#123456","timezone":"UTC","externalId":"tenant-1","isDefault":false,"contentRetention":"all","effectiveContentRetention":"standard","maxOutboundCallsPerHour":null,"maxDailyCallSpendUsd":null,"maxForwardedMinutesPerDay":null,"createdAt":"2026-12-15T00:00:00Z","updatedAt":"2026-12-15T00:00:00Z"}""");
        var profile = f.Gateway.CreateProfile(new InstagramProviderCreateProfileRequest { Name = "Vitreum", Description = "Workspace", Color = "#123456", Timezone = "UTC", ExternalId = "tenant-1", ContentRetention = new InstagramProviderCreateProfileRequestContentRetentionValue("all") }, "profile-command").RequirePayload<InstagramProviderProfile>();
        Assert.Equal("tenant-1", profile.ExternalId);
        Assert.Equal("profile-command", f.Handler.Requests.Last().IdempotencyKey);
        using var body = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.Equal("all", body.RootElement.GetProperty("contentRetention").GetString());
        Assert.Equal("tenant-1", body.RootElement.GetProperty("externalId").GetString());
    }

    [Fact]
    public void OperatorConfigurationPaginationPreservesFiltersAndExpansion()
    {
        var f = CreateFixture();
        const string empty = "{\"data\":[],\"pagination\":{\"nextCursor\":null,\"hasMore\":false}}";
        f.Handler.Enqueue(HttpStatusCode.OK, empty);
        f.Administration.ListProfiles(new("opaque cursor", 10), new(Name: "Workspace", ExternalId: "tenant-1", IncludeOverLimit: true, IncludeAccounts: true, IncludeQueues: true));
        var url = new Uri(f.Handler.Requests.Last().Url).AbsoluteUri;
        Assert.Contains("name=Workspace", url);
        Assert.Contains("externalId=tenant-1", url);
        Assert.Contains("includeOverLimit=true", url);
        Assert.Contains("include=accounts%2Cqueues", url);
        f.Handler.Enqueue(HttpStatusCode.OK, empty);
        f.Gateway.ListConnectionDomains(new SocialPageRequest("domain cursor", 5));
        Assert.Contains("limit=5", f.Handler.Requests.Last().Url);
        Assert.Contains("cursor=domain%20cursor", new Uri(f.Handler.Requests.Last().Url).AbsoluteUri);
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"data\":[],\"pagination\":{\"nextCursor\":null,\"hasMore\":false},\"meta\":{\"platforms\":[]}}");
        f.Gateway.ListOAuthApps(new SocialPageRequest("app cursor", 7));
        Assert.Contains("limit=7", f.Handler.Requests.Last().Url);
        Assert.Contains("cursor=app%20cursor", new Uri(f.Handler.Requests.Last().Url).AbsoluteUri);
    }

    [Fact]
    public void OperatorAutomationAuthoringPreservesDefinitionAndOptimisticVersion()
    {
        var f = CreateFixture();
        const string automation = """
            {"id":"automation","kind":"event","name":"Failure recovery","status":"paused","version":"v1",
             "createdAt":"2026-12-15T00:00:00Z","updatedAt":"2026-12-15T00:00:00Z"}
            """;
        var definition = JsonSerializer.Deserialize<InstagramProviderCreateAutomationRequest>("""
            {"name":"Failure recovery","status":"paused","trigger":{"type":"post.failed","profileId":"aaaaaaaaaaaaaaaaaaaaaaaa","accountIds":["bbbbbbbbbbbbbbbbbbbbbbbb"]},
             "steps":[{"type":"webhook.call","url":"https://example.test/recovery","method":"POST","body":"{{post.id}}"}],"limits":{"cooldown":"1h"}}
            """, ZernioV2Client.JsonOptions)!;
        f.Handler.Enqueue(HttpStatusCode.Created, automation);
        Assert.Equal("event", f.Gateway.CreateAutomationDefinition(definition, "automation-command").RequirePayload<InstagramProviderAutomation>().Kind.Value);
        Assert.Equal("automation-command", f.Handler.Requests.Last().IdempotencyKey);
        using var created = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.Equal("1h", created.RootElement.GetProperty("limits").GetProperty("cooldown").GetString());
        Assert.Equal("post.failed", created.RootElement.GetProperty("trigger").GetProperty("type").GetString());
        f.Handler.Enqueue(HttpStatusCode.OK, automation);
        f.Handler.Enqueue(HttpStatusCode.OK, automation.Replace("v1", "v2", StringComparison.Ordinal));
        var update = new InstagramProviderUpdateAutomationRequest { Name = JsonSerializer.SerializeToElement("Updated recovery") };
        Assert.Equal("v2", f.Gateway.UpdateAutomationDefinition("automation", update, "v1").RequirePayload<InstagramProviderAutomation>().Version);
        Assert.Equal("v1", f.Handler.Requests.Last().ExpectedVersion);
        Assert.Equal(HttpMethod.Patch, f.Handler.Requests.Last().Method);
        Assert.Throws<ArgumentException>(() => f.Gateway.UpdateAutomationDefinition("automation", new()));
    }

    [Fact]
    public void OperatorWorkflowRunPreservesVariablesWarningsAndConfirmedAutomation()
    {
        var f = CreateFixture();
        var request = new InstagramProviderStartAutomationRunRequest
        {
            ConversationId = "thread", Variables = new() { ["orderNumber"] = JsonSerializer.SerializeToElement("10482") }
        };
        f.Handler.Enqueue(HttpStatusCode.OK, """
            {"runId":"run","automationId":"automation","warnings":[{"code":"outside_messaging_window","message":"Wait for the user","lastIncomingAt":null}]}
            """);
        var receipt = f.Gateway.StartAutomationRun("automation", request, "run-command").RequirePayload<InstagramProviderStartAutomationRunResponse>();
        Assert.Equal("run", receipt.RunId);
        Assert.Single(receipt.Warnings!);
        Assert.EndsWith("/automations/automation/run", f.Handler.Requests.Last().Url);
        Assert.Equal("run-command", f.Handler.Requests.Last().IdempotencyKey);
        using var body = JsonDocument.Parse(f.Handler.Requests.Last().Body!);
        Assert.Equal("10482", body.RootElement.GetProperty("variables").GetProperty("orderNumber").GetString());
        Assert.Throws<ArgumentException>(() => f.Gateway.StartAutomationRun("automation", new() { ConversationId = "thread", ContactId = "contact" }, "invalid"));
        Assert.Throws<ArgumentException>(() => f.Gateway.StartAutomationRun("automation", new() { To = "+123456789" }, "non-instagram"));
        f.Handler.Enqueue(HttpStatusCode.OK, "{\"runId\":\"run\",\"automationId\":\"foreign\"}");
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.StartAutomationRun("automation", request, "mismatch"));
    }

    [Fact]
    public void OperatorPostJobsKeepCsvAndConfirmedJobTypeWithoutPublishingDuringValidation()
    {
        var f = CreateFixture();
        const string csv = "post_content,platforms,profiles,is_draft\nHello,instagram,QA,true\n";
        const string job = """
            {"id":"job-1","type":"post_bulk_validation","status":"queued","progress":{"done":0,"total":1},"result":null,"errors":[]}
            """;
        f.Handler.Enqueue(HttpStatusCode.Accepted, job);
        Assert.Equal("job-1", f.Gateway.ValidatePostCsv(csv, "validate-csv").Id);
        var validation = f.Handler.Requests.Single();
        Assert.EndsWith("/post-jobs/validations", validation.Url);
        Assert.Equal("validate-csv", validation.IdempotencyKey);
        using var body = JsonDocument.Parse(validation.Body!);
        Assert.Equal(csv, body.RootElement.GetProperty("csv").GetString());
        f.Handler.Enqueue(HttpStatusCode.Accepted, job.Replace("post_bulk_validation", "post_bulk_upload", StringComparison.Ordinal));
        var import = InstagramProviderCreatePostJobRequestUnion.FromOption1(new() { Type = "import", Csv = csv });
        f.Gateway.CreatePostJob(import, "import-csv");
        Assert.EndsWith("/post-jobs", f.Handler.Requests.Last().Url);
        Assert.Equal("import-csv", f.Handler.Requests.Last().IdempotencyKey);
        Assert.Throws<ArgumentException>(() => f.Gateway.ValidatePostCsv(" ", "invalid"));
        Assert.Throws<ArgumentException>(() => f.Gateway.CreatePostJob(
            InstagramProviderCreatePostJobRequestUnion.FromOption2(new() { Type = "delete", PostIds = [] }), "invalid"));
        f.Handler.Enqueue(HttpStatusCode.Accepted, job.Replace("post_bulk_validation", "queue_reshuffle", StringComparison.Ordinal));
        Assert.Throws<ZernioGatewayException>(() => f.Gateway.ValidatePostCsv(csv, "wrong-receipt"));
    }

    private static GatewayFixture CreateFixture(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var configuration = BuildConfiguration(overrides);
        var contract = ZernioV2Contract.FromConfiguration(configuration);
        var handler = new RecordingHandler();
        var factory = new StubHttpClientFactory(handler);
        var client = new ZernioV2Client(factory, contract);
        var gateway = new ZernioRestV2Gateway(client, contract);
        return new GatewayFixture(gateway, gateway, handler);
    }

    private static IConfiguration BuildConfiguration(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["ZERNIO_API_KEY"] = "test-key",
            ["ZERNIO_API_BASE"] = "https://api.zernio.com/v2"
        };

        if (overrides is not null)
        {
            foreach (var (key, value) in overrides)
            {
                values[key] = value;
            }
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private sealed record GatewayFixture(
        ZernioRestV2Gateway Gateway,
        IZernioConnectionAdministration Administration,
        RecordingHandler Handler);

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;

        internal StubHttpClientFactory(HttpMessageHandler handler)
        {
            _handler = handler;
        }

        public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new();

        internal List<CapturedRequest> Requests { get; } = [];

        internal void Enqueue(HttpStatusCode statusCode, string json)
        {
            _responses.Enqueue(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Capture(request, cancellationToken).GetAwaiter().GetResult();
            return _responses.Count > 0
                ? _responses.Dequeue()
                : throw new InvalidOperationException("No fake Zernio response was queued.");
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Capture(request, cancellationToken);
            return _responses.Count > 0
                ? _responses.Dequeue()
                : throw new InvalidOperationException("No fake Zernio response was queued.");
        }

        private async Task Capture(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(
                request.Method,
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("Idempotency-Key", out var values)
                    ? values.Single()
                    : null,
                body, request.Headers.TryGetValues("If-Match", out var versions) ? versions.Single() : null));
        }
    }

    private sealed record CapturedRequest(
        HttpMethod Method,
        string Url,
        string? Authorization,
        string? IdempotencyKey,
        string? Body,
        string? ExpectedVersion = null);
}
