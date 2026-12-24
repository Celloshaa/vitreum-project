using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace Vitreum.Social.Tests;
public sealed class SocialTransportTests
{
    [Fact]
    public void PublishingPreservesCorrelationVisibilityAndBoundAccount()
    {
        var post = new InstagramPost("caption", InstagramPostKind.Feed, [new("https://example.com/image.jpg", "image/jpeg")],
            Options: new(ExternalReference: "order-42", Visibility: InstagramPublishingVisibility.Public));
        var created = ZernioOperatingPort.Map("bound", "profile", new CreatePost(post));
        var body = JsonSerializer.SerializeToElement(created.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("order-42", body.GetProperty("externalId").GetString());
        Assert.Equal("public", body.GetProperty("visibility").GetString());
        Assert.Equal("bound", body.GetProperty("platforms")[0].GetProperty("accountId").GetString());
    }

    [Fact]
    public void InstagramStandaloneMessageShapesPreserveMediaAndStickerWithoutMixedBodies()
    {
        var media = ZernioOperatingPort.Map("bound", "profile", new SendMessage("thread", "", Options: new(SharedMediaId: "12345")));
        var body = JsonSerializer.SerializeToElement(media.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("sendMessage", media.Operation);
        Assert.Equal("12345", body.GetProperty("sharedMediaId").GetString());
        Assert.False(body.TryGetProperty("message", out _));
        var sticker = ZernioOperatingPort.Map("bound", "profile", new SendMessage("thread", "", Options: new(HeartSticker: true)));
        Assert.Equal("like_heart", JsonSerializer.SerializeToElement(sticker.Body, ZernioV2Client.JsonOptions).GetProperty("sticker").GetString());
        Assert.Throws<SocialProviderException>(() => ZernioOperatingPort.Map("bound", "profile", new SendMessage("thread", "mixed", Options: new(HeartSticker: true))));
        Assert.Throws<SocialProviderException>(() => ZernioOperatingPort.Map("bound", "profile", new SendMessage("thread", "", Options: new(SharedMediaId: "foreign/id"))));
    }

    [Fact]
    public void BusinessSharingPreservesExistingPermissionsAndRequiresProviderConfirmation()
    {
        var response = """
            {"page":{"id":"123","name":"Page","business":null,"instagramAccount":null},
             "partner":{"businessId":"456","tasks":["ANALYZE"]},"alreadyShared":true}
            """;
        var handler = new Handler { Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(response) } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var result = adapter.Execute("bound-account", "profile", new ShareBusinessPartner("456", ["ADVERTISE"]), "share-key");
        Assert.Equal("456", result.ResourceId);
        Assert.EndsWith("/accounts/bound-account/business-partners", handler.Path);
        using var request = JsonDocument.Parse(handler.Body!);
        Assert.Equal("456", request.RootElement.GetProperty("businessId").GetString());
        Assert.Equal("ADVERTISE", request.RootElement.GetProperty("tasks")[0].GetString());
        response = response.Replace("\"businessId\":\"456\"", "\"businessId\":\"789\"", StringComparison.Ordinal);
        Assert.Equal("instagram_business_share_unconfirmed", Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("bound-account", "profile", new ShareBusinessPartner("456"), "mismatch")).Code);
        var calls = handler.Calls;
        foreach (var invalid in new[] { new ShareBusinessPartner("0"), new ShareBusinessPartner("456", []),
                     new ShareBusinessPartner("456", ["INVENTED_PERMISSION"]) })
            Assert.Throws<SocialProviderException>(() => adapter.Execute("bound-account", "profile", invalid, "invalid"));
        Assert.Equal(calls, handler.Calls);
    }

    [Fact]
    public void BusinessPageUserReadsCannotNameAnUnrelatedPage()
    {
        var handler = new Handler
        {
            Respond = request => request.RequestUri!.AbsolutePath.EndsWith("/business-partners", StringComparison.Ordinal)
                ? new(HttpStatusCode.OK) { Content = new StringContent("""
                    {"page":{"id":"123","name":"Page","business":null,"instagramAccount":null},"data":[]}
                    """) }
                : new(HttpStatusCode.NotFound) { Content = new StringContent("{}") }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Equal("instagram_business_page_not_found", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("bound-account", "profile", new PageUsers("999", "456"), new())).Code);
        Assert.Equal(1, handler.Calls);
        Assert.Throws<SocialProviderException>(() => adapter.Read("bound-account", "profile", new PageUsers("123", "456"), new()));
        Assert.Contains("/accounts/bound-account/pages/123/users?businessId=456", handler.Path);
        Assert.DoesNotContain("platform=", handler.Path);
    }

    [Fact]
    public void BusinessDiscoveryUsesOnlyTheBoundConnectionAndSupportedFilters()
    {
        var handler = new Handler { Respond = _ => new(HttpStatusCode.NotFound) { Content = new StringContent("{}") } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Throws<SocialProviderException>(() => adapter.Read("bound-account", "profile", new Businesses(), new("next page", 10)));
        Assert.Contains("/accounts/bound-account/businesses?", handler.Path);
        Assert.Contains("cursor=next%20page", handler.Path);
        Assert.Throws<SocialProviderException>(() => adapter.Read("bound-account", "profile", new ConnectionAdAccounts(true, "act_123", 1000), new()));
        Assert.Contains("selectedOnly=true", handler.Path);
        Assert.Contains("adAccountId=act_123", handler.Path);
        Assert.Contains("limit=1000", handler.Path);
        Assert.DoesNotContain("cursor=", handler.Path);
        var calls = handler.Calls;
        Assert.Throws<SocialProviderException>(() => adapter.Read("bound-account", "profile", new ConnectionAdAccounts(Limit: 1001), new()));
        Assert.Equal(calls, handler.Calls);
    }

    [Theory]
    [InlineData("post", "metadata,platformOptions")]
    [InlineData("posts", "metadata,platformOptions,total")]
    [InlineData("conversations", "total,unreadCount,referral,adAttribution")]
    [InlineData("messages", "metadata,editHistory,total")]
    public void ReadExpansionsPreserveProviderFeaturesAndCursor(string kind, string include)
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.NotFound) { Content = new StringContent("{}") }
        };
        handler.Respond = request => request.RequestUri!.AbsolutePath.EndsWith("/conversations/owned-thread", StringComparison.Ordinal)
            ? new(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"owned-thread\",\"accountId\":\"mine\",\"platform\":\"instagram\"}") }
            : new(HttpStatusCode.NotFound) { Content = new StringContent("{}") };
        InstagramRead request = kind switch
        {
            "post" => new Post("owned-post", IncludeMetadata: true, IncludePlatformOptions: true),
            "posts" => new Posts(IncludeMetadata: true, IncludePlatformOptions: true, IncludeTotal: true),
            "conversations" => new Conversations(IncludeTotal: true, IncludeUnreadCount: true,
                IncludeReferral: true, IncludeAdAttribution: true),
            _ => new Messages("owned-thread", NewestFirst: true, IncludeMetadata: true,
                IncludeEditHistory: true, IncludeTotal: true)
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile", request, new("opaque", 25)));
        Assert.Contains("include=" + Uri.EscapeDataString(include), handler.Path);
        if (kind is not "post") Assert.Contains("cursor=opaque", handler.Path);
        if (kind == "messages") Assert.Contains("sort=sent-desc", handler.Path);
        if (kind is "posts" or "conversations") Assert.Contains("accountId=mine", handler.Path);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("instagram-comment")]
    public void DirectMentionReplyUsesBoundAccountAndOriginalPlatformIds(string? commentId)
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent("""{"id":"reply-comment"}""") }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var reply = adapter.Execute("bound-account", "profile", new ReplyMediaMention("instagram-media", "Thanks", commentId), "mention-key");
        Assert.Equal("reply-comment", reply.ResourceId);
        Assert.Equal(1, handler.Calls); // Must not require a stored mention from the last seven days.
        Assert.EndsWith("/mentions/replies", handler.Path);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("mention-key", handler.Key);
        using var body = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal("bound-account", body.RootElement.GetProperty("accountId").GetString());
        Assert.Equal("instagram-media", body.RootElement.GetProperty("mediaId").GetString());
        if (commentId is not null) Assert.Equal(commentId, body.RootElement.GetProperty("commentId").GetString());
        Assert.Equal("instagram_mention_invalid_reply", Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("bound-account", "profile", new ReplyMediaMention("", "Thanks"), "bad")).Code);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public void UsageReportSupportsProfileCountersAndExplicitReconciliationOnly()
    {
        var report = SocialProviderReportCommand.Parse(["usage", "private.json", "--externalId", "tenant/one", "--reconcile", "false", "--include", "profiles"]);
        Assert.Contains("externalId=tenant%2Fone", report.Path);
        Assert.Contains("reconcile=false", report.Path);
        Assert.Contains("include=profiles", report.Path);
        Assert.Throws<ArgumentException>(() => SocialProviderReportCommand.Parse(["usage", "private.json", "--reconcile", "yes"]));
        Assert.Throws<ArgumentException>(() => SocialProviderReportCommand.Parse(["usage", "private.json", "--externalId", "tenant", "--profileId", "profile"]));
    }

    [Theory]
    [InlineData("usage", "getUsage", "/usage")]
    [InlineData("spend", "getUsageSpend", "/usage/spend")]
    [InlineData("billing", "getBilling", "/billing")]
    [InlineData("credits", "getBillingCredits", "/billing/credits")]
    public void OperatorReportsMapOnlyExplicitReadOperations(string kind, string operation, string path)
    {
        var mapped = SocialProviderReportCommand.Parse([kind, "private-report.json"]);
        Assert.Equal(operation, mapped.Operation);
        Assert.Equal(path, mapped.Path);
    }

    [Theory]
    [InlineData("--period", "future")]
    [InlineData("--profileId", "a", "--accountId", "b")]
    [InlineData("--fromDate", "2026-01-01")]
    [InlineData("--fromDate", "2026-01-01", "--toDate", "2028-01-01")]
    [InlineData("--period", "current", "--fromDate", "2026-01-01", "--toDate", "2026-01-02")]
    [InlineData("--purchase", "credits")]
    public void OperatorSpendReportsRejectAmbiguousScopesAndBillingMutations(params string[] fields)
    {
        Assert.Throws<ArgumentException>(() => SocialProviderReportCommand.Parse(["spend", "report.json", .. fields]));
    }

    [Fact]
    public void OperatorSpendReportPreservesSupportedWindowAndEscapesAttribution()
    {
        var mapped = SocialProviderReportCommand.Parse(["spend", "report.json", "--fromDate", "2026-12-01",
            "--toDate", "2026-12-15", "--granularity", "month", "--groupBy", "profile", "--externalId", "qa & owner"]);
        Assert.Contains("fromDate=2026-12-01", mapped.Path);
        Assert.Contains("toDate=2026-12-15", mapped.Path);
        Assert.Contains("externalId=qa%20%26%20owner", mapped.Path);
        Assert.Throws<ArgumentException>(() => SocialProviderReportCommand.Parse(["billing", "report.json", "--period", "current"]));
        Assert.Throws<ArgumentException>(() => SocialProviderReportCommand.Parse(["purchase", "report.json"]));
    }

    [Fact]
    public void OperatorCreditsReportUsesTypedMinorUnitsAndNeverWritesToProvider()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent("""
                {"recurringCreditRemaining":{"amountMinor":120.25,"currency":"USD"},
                 "oneTimeCreditRemaining":{"amountMinor":50,"currency":"USD"}}
                """) }
        };
        var result = Assert.IsType<InstagramProviderBillingCredits>(SocialProviderReportCommand.Read(
            Client(handler, new(new())), "getBillingCredits", "/billing/credits"));
        Assert.Equal(120.25m, result.RecurringCreditRemaining.AmountMinor);
        Assert.Equal("USD", result.OneTimeCreditRemaining.Currency);
        Assert.Equal(HttpMethod.Get, handler.Method);
        Assert.Null(handler.Body);
        Assert.Null(handler.Key);
        Assert.EndsWith("/billing/credits", handler.Path);
    }

    [Fact]
    public void RateFailureCarriesSafeMetadataAndBlocksNextOperatorCall()
    {
        var handler = new Handler(); var budget = new SocialRequestBudget(new());
        var client = Client(handler,budget); var adapter = new ZernioOperatingPort(client);
        handler.Response = new(HttpStatusCode.TooManyRequests) { Content = new StringContent("{\"error\":{\"code\":\"limited\"}}") };
        handler.Response.Headers.RetryAfter = new(TimeSpan.FromSeconds(30));
        handler.Response.Headers.TryAddWithoutValidation("X-Request-Id","request-1");
        var error = Assert.Throws<SocialProviderException>(() => adapter.Execute("a","p",new MarkRead("c"),"stable"));
        Assert.Equal("request-1",error.Details!.RequestId); Assert.Equal(TimeSpan.FromSeconds(30),error.Details.RetryAfter);
        Assert.Throws<SocialProviderException>(() => client.Send<JsonElement>(HttpMethod.Get,"/jobs/j","getJob"));
        Assert.Equal(1,handler.Calls);
    }
    [Fact]
    public void PublishingUsesStableKeyAndInstagramStoryShape()
    {
        var handler = new Handler(); var adapter = new ZernioOperatingPort(Client(handler,new(new())));
        handler.Response = new(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"id":"resource","status":"published","title":null,"content":"hello","contentNotRetained":false,"profileId":"p","createdBy":"test","queueId":null,"fromQueue":false,"queuedFromProfile":null,"recycling":{"enabled":false,"gap":null,"gapFreq":"week","startDate":null,"expireCount":null,"expireDate":null,"recycleCount":0,"nextRecycleAt":null,"lastRecycledAt":null,"contentVariations":[],"contentVariationIndex":0},"recycledFromPostId":null,"externalId":"stable-key","scheduledFor":"2026-12-12T00:00:00Z","timezone":null,"visibility":null,"tags":[],"hashtags":[],"mentions":[],"mediaItems":[],"platforms":[],"createdAt":"2026-12-12T00:00:00Z","updatedAt":"2026-12-12T00:00:00Z"}""")
        };
        adapter.Execute("a","p",new CreatePost(new("hello",InstagramPostKind.Story,[new("https://example.test/a.jpg","image/jpeg")])),"stable-key");
        Assert.Equal("stable-key",handler.Key);
        using var doc = JsonDocument.Parse(handler.Body!); var root = doc.RootElement;
        Assert.Equal("stable-key",root.GetProperty("externalId").GetString());
        Assert.Equal("story",root.GetProperty("platforms")[0].GetProperty("platformOptions").GetProperty("contentType").GetString());
        Assert.Equal("image",root.GetProperty("mediaItems")[0].GetProperty("type").GetString());
    }
    [Fact]
    public void InboxIncrementalSyncBindsTheAccountAndRejectsAnIncompatibleUnreadFilter()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.NotFound) { Content = new StringContent("{}") }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var start = DateTimeOffset.UnixEpoch;
        var conflict = Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", new Conversations(OnlyUnread: true, UpdatedSince: start), new()));
        Assert.Equal("instagram_inbox_sync_filter_conflict", conflict.Code);
        Assert.Equal(0, handler.Calls);

        Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile",
            new Conversations(UpdatedSince: start, Tags: ["lead", "repeat"]),
            new("opaque", 25)));
        Assert.Contains("accountId=mine", handler.Path);
        Assert.Contains("updatedSince=1970-01-01T00%3A00%3A00.0000000%2B00%3A00", handler.Path);
        Assert.Contains("tags=lead%2Crepeat", handler.Path);
    }

    [Fact]
    public void StoredAndLiveHealthRejectAnAccountOutsideTheBoundInstagramAccount()
    {
        var handler = new Handler
        {
            Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent("""{"id":"other","platform":"instagram","profileId":"profile"}""") }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var stored = Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile", new BoundAccountHealth(), new()));
        Assert.Equal("instagram_account_scope_mismatch", stored.Code);
        Assert.EndsWith("/accounts/mine/health", handler.Path);
        Assert.Equal(HttpMethod.Get, handler.Method);
        var live = Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile", new CheckAccountHealth(), new()));
        Assert.Equal("instagram_account_scope_mismatch", live.Code);
        Assert.EndsWith("/accounts/mine/health-checks", handler.Path);
        Assert.Equal(HttpMethod.Post, handler.Method);
        var capabilities = Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile", new AccountCapabilities(), new()));
        Assert.Equal("instagram_account_scope_mismatch", capabilities.Code);
        Assert.EndsWith("/accounts/mine/capabilities", handler.Path);
        Assert.Equal(HttpMethod.Get, handler.Method);
    }

    [Fact]
    public void LiveAccountHealthProjectsTheProviderPermissionVerdict()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"id":"mine","platform":"instagram","integrationLane":"instagram_login","username":"shop","displayName":"Shop",
                     "ownerUserId":"owner","status":"warning",
                     "tokenStatus":{"valid":true,"expiresAt":null,"expiresIn":null,"needsRefresh":false},
                     "permissions":{"posting":[{"scope":"instagram_business_content_publish","granted":false,"required":true}],
                                    "analytics":[],"optional":[],"canPost":false,"canFetchAnalytics":false,"analyticsSupported":true,
                                    "missingRequired":["instagram_business_content_publish"],"scopeAreas":null},
                     "issues":["Missing publishing permission"],"recommendations":["Review Instagram permissions"],
                     "platformConnection":null,"lineWebhook":null,"sendCap":null,"push":null,"imapHealth":null,"sentItemsSync":null,
                     "mailbox":null,"messagingRestriction":null,"publishingRestriction":null,"analyticsSync":null,"analyticsOff":null,
                     "inboundActivity":null,"coexistenceHistorySync":null,"disconnectReason":null,"disconnectionType":null,
                     "unhealthySince":null,"providerError":null}
                    """)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var result = adapter.Read("mine", "profile", new CheckAccountHealth(), new())
            .RequirePayload<InstagramProviderAccountHealthCheck>();
        Assert.True(result.TokenStatus.Valid);
        Assert.False(result.Permissions.CanPost);
        Assert.Equal("instagram_business_content_publish", Assert.Single(result.Permissions.MissingRequired));
        Assert.Equal("Review Instagram permissions", Assert.Single(result.Recommendations));
    }

    [Fact]
    public void ExternalSyncUsesTheBoundAccountAndTypedJobResultWithoutDuplicateRawState()
    {
        var handler = new Handler
        {
            Respond = request => new(request.Method == HttpMethod.Post ? HttpStatusCode.Accepted : HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"id":"job-1","type":"external_posts_sync","status":"succeeded","progress":{"done":1,"total":1},
                     "result":{"found":true,"synced":{"postsFound":1,"postsSynced":1,"skipped":false},
                               "post":{"platformPostId":"123","platformPostUrl":"https://www.instagram.com/p/example/"}},"errors":[]}
                    """)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var write = adapter.Execute("mine", "profile", new SyncExternalPosts("123"), "stable");
        Assert.EndsWith("/accounts/mine/external-posts/syncs", handler.Path);
        Assert.Equal("stable", handler.Key);
        Assert.Equal("job-1", write.ResourceId);
        Assert.Null(write.Result);

        var read = adapter.Read("mine", "profile", new ExternalPostsSyncStatus("job-1"), new()).RequirePayload<InstagramProviderJob>();
        Assert.Equal("/v2/jobs/job-1", new Uri(Assert.IsType<string>(handler.Path)).AbsolutePath);
        Assert.True(read.Option2?.Result?.Found);
        Assert.Equal("123", read.Option2?.Result?.Post?.PlatformPostId);
    }

    [Fact]
    public void StoriesUseTheBoundAccountAndOnlySendRetainedOptionsForStories()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"data":[{"id":"story-id","expired":true,"mediaType":"IMAGE","metrics":{"views":24}}]}
                    """)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", new AccountStories(InstagramStoryFeed.Live, IncludeExpired: true), new()));
        Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", new AccountStories(RetainedLimit: 500), new()));
        Assert.Equal(0, handler.Calls);
        var result = adapter.Read("mine", "profile", new AccountStories(IncludeExpired: true, RetainedLimit: 500), new())
            .RequirePayload<InstagramProviderListAccountStoriesResponse>();
        Assert.Equal("/v2/accounts/mine/stories", new Uri(Assert.IsType<string>(handler.Path)).AbsolutePath);
        Assert.Contains("type=story", handler.Path);
        Assert.Contains("includeExpired=true", handler.Path);
        Assert.Contains("limit=500", handler.Path);
        Assert.Equal(24, Assert.Single(result.Data).Metrics?["views"].GetInt32());
        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent("""{"data":[]}""") };
        adapter.Read("mine", "profile", new AccountStories(InstagramStoryFeed.Live), new());
        Assert.Contains("type=live", handler.Path);
        Assert.DoesNotContain("limit=", handler.Path);
        Assert.DoesNotContain("includeExpired=", handler.Path);
    }

    [Fact]
    public void LivePublishedMediaUsesBoundAccountPagingAndRejectsCrossPlatformTags()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"data":[{"id":"instagram-native","platform":"instagram","message":"Hello","createdTime":"2026-12-10T12:00:00Z",
                              "likeCount":4}],"pagination":{"hasMore":true,"nextCursor":"next-page"}}
                    """)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var posts = adapter.Read("mine", "profile", new AccountPosts(), new("prior-page", 70))
            .RequirePayload<InstagramProviderListAccountPostsResponse>();
        Assert.EndsWith("/accounts/mine/posts?limit=70&cursor=prior-page", handler.Path);
        Assert.Equal("instagram-native", Assert.Single(posts.Data).Id);
        Assert.Equal("next-page", posts.Pagination.NextCursor);

        handler.Response = new(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {"data":[{"id":"foreign","platform":"facebook","type":"tagged"}],
                 "pagination":{"hasMore":false,"nextCursor":null}}
                """)
        };
        var error = Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", new AccountMentions(), new("next-page", 70)));
        Assert.Equal("instagram_native_media_scope_mismatch", error.Code);
        Assert.Contains("/accounts/mine/mentions?", handler.Path);
        Assert.Contains("limit=50", handler.Path);
        Assert.Contains("type=tagged", handler.Path);
    }

    [Fact]
    public void LiveInstagramInsightsPassTypedBreakdownAndRejectResponsesForAnotherAccount()
    {
        const string payload = """
            {"data":[{"date":"2026-12-10","breakdown":"age","dimension":"25-34","dimensionId":null,"metrics":{"followers":10}}],
             "pagination":{"nextCursor":null,"hasMore":false},
             "meta":{"entity":"insights","accountId":"mine","platformPostId":null,"platform":"instagram","granularity":"total",
                    "groupBy":"demographic","timeframe":"this_week","fromDate":"2026-12-01","toDate":"2026-12-10",
                    "unavailableMetrics":[],"units":{"followers":{"unit":"count","currency":null}},"dataDelay":null,
                    "provisionalSince":null,"stale":false,"cached":false,"staleSince":null}}
            """;
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent(payload) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var query = new Insights(Metrics: ["followers"], Group: InstagramInsightGroup.Demographic, Breakdown: ["age", "country"],
            Timeframe: InstagramInsightTimeframe.ThisWeek);
        Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile", query with { PlatformPostId = "post" }, new()));
        Assert.Equal(0, handler.Calls);
        var report = adapter.Read("mine", "profile", query, new()).RequirePayload<InstagramProviderGetInsightsMetricsResponse>();
        Assert.Equal(10m, Assert.Single(report.Data).Metrics["followers"]);
        Assert.Contains("accountId=mine", handler.Path);
        Assert.Contains("groupBy=demographic", handler.Path);
        Assert.Contains("breakdown=age%2Ccountry", handler.Path);
        Assert.Contains("timeframe=this_week", handler.Path);
        Assert.DoesNotContain("limit=", handler.Path);

        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent(payload) };
        var foreign = Assert.Throws<SocialProviderException>(() => adapter.Read("theirs", "profile", query, new()));
        Assert.Equal("instagram_metrics_scope_mismatch", foreign.Code);
    }

    [Fact]
    public void InboxAnalyticsRestrictsTheAccountDatesAndConversationScopes()
    {
        const string payload = """
            {"data":[{"date":"2026-12-10","accountId":"mine","platform":"instagram","source":"broadcast",
                      "conversationId":"thread","metrics":{"sent":18}}],
             "pagination":{"nextCursor":"after","hasMore":true},
             "meta":{"entity":"inbox","granularity":"total","groupBy":["conversation","source"],"fromDate":"2026-12-01",
                     "toDate":"2026-12-10","total":1,"totalIsCapped":false,"stale":false,"staleSince":null}}
            """;
        const string foreignThread = """{"id":"thread","accountId":"other","platform":"instagram"}""";
        var handler = new Handler
        {
            Respond = request => new(HttpStatusCode.OK)
            {
                Content = new StringContent(request.RequestUri!.AbsolutePath.EndsWith("/conversations/thread", StringComparison.Ordinal)
                    ? foreignThread : payload)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var criteria = new InboxMetrics(new(2026, 12, 1), new(2026, 12, 10), Metrics: ["sent"],
            Groups: ["conversation", "source"], Source: "broadcast", Sort: "sent-desc", Includes: ["total"], Limit: 250);
        Assert.Equal("instagram_metric_invalid_query", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", criteria with { Metrics = ["responseTimeMedian"] }, new())).Code);
        Assert.Equal(0, handler.Calls);
        Assert.Equal("instagram_conversation_not_found", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", criteria with { ConversationIds = ["thread"] }, new())).Code);
        Assert.Equal(1, handler.Calls);
        var metrics = adapter.Read("mine", "profile", criteria, new("previous")).RequirePayload<InstagramProviderGetInboxMetricsResponse>();
        Assert.Equal(18m, Assert.Single(metrics.Data).Metrics["sent"]);
        Assert.Equal("after", metrics.Pagination.NextCursor);
        Assert.Contains("accountId=mine", handler.Path);
        Assert.Contains("platform=instagram", handler.Path);
        Assert.Contains("groupBy=conversation%2Csource", handler.Path);
        Assert.Contains("source=broadcast", handler.Path);
        Assert.Contains("include=total", handler.Path);
        Assert.Contains("limit=250", handler.Path);
        Assert.Contains("cursor=previous", handler.Path);
        Assert.Equal("instagram_inbox_metric_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("other", "profile", criteria, new())).Code);
    }

    [Fact]
    public void PostAnalyticsUsesTheBoundAccountAndOnlyReturnsItsIncrementalChanges()
    {
        const string response = """
            {"data":[],"pagination":{"nextCursor":"next","hasMore":true},
            "meta":{"entity":"post","granularity":"total","fromDate":"2026-12-01","toDate":"2026-12-10","missingIds":[],
                    "total":0,"stale":false,"staleSince":null}}
            """;
        const string changes = """
            {"data":[{"externalPostId":"post","accountId":"mine","profileId":"profile","platform":"instagram","platformPostId":"123",
                       "publishedAt":"2026-12-01T10:00:00Z","syncedAt":"2026-12-10T10:00:00Z","deleted":false,"metrics":{"likes":5}}],
             "pagination":{"nextCursor":"change-next","hasMore":false},
             "meta":{"entity":"post","granularity":"total","fromDate":null,"toDate":null,"missingIds":[],"total":null,"stale":false,"staleSince":null}}
            """;
        var handler = new Handler
        {
            Respond = request => new(HttpStatusCode.OK)
            {
                Content = new StringContent(request.RequestUri!.Query.Contains("changedSince=", StringComparison.Ordinal) ? changes : response)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var report = new PostMetrics(From: new(2026, 12, 1), To: new(2026, 12, 10), Metrics: ["likes"],
            Origin: InstagramPostMetricOrigin.Zernio, Tags: ["Winter launch"], Sort: "likes-desc", Includes: ["total"], SyncedOnly: true, MinimumAuthenticityScore: 20, MaximumAuthenticityScore: 90, ScoredFrom: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal("instagram_metric_invalid_query", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", report with { PlatformPostId = "123" }, new())).Code);
        Assert.Equal(0, handler.Calls);
        adapter.Read("mine", "profile", report, new("previous", 10));
        Assert.Contains("accountId=mine", handler.Path);
        Assert.Contains("tags=Winter%20launch", handler.Path);
        Assert.Contains("minAuthenticityScore=20", handler.Path);
        Assert.Contains("maxAuthenticityScore=90", handler.Path);
        Assert.Equal("instagram_metric_invalid_query", Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile", report with { MinimumAuthenticityScore = 101 }, new())).Code);
        Assert.Contains("syncStatus=synced", handler.Path);
        Assert.Contains("cursor=previous", handler.Path);
        Assert.DoesNotContain("platform=", handler.Path);

        var next = new PostMetrics(ChangedSince: "change-previous");
        var page = adapter.Read("mine", "profile", next, new()).RequirePayload<InstagramProviderGetPostMetricsResponse>();
        Assert.Equal("change-next", page.Pagination.NextCursor);
        Assert.False(page.Pagination.HasMore);
        Assert.NotNull(Assert.Single(page.Data).Option6);
        Assert.Contains("profileId=profile", handler.Path);
        Assert.Contains("platform=instagram", handler.Path);
        Assert.DoesNotContain("accountId=", handler.Path);
        Assert.Equal("instagram_post_metric_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("other", "profile", next, new())).Code);
    }

    [Fact]
    public void InstagramMentionReplyProvesTheMentionBelongsToTheBoundAccountBeforePosting()
    {
        const string page = """
            {"data":[{"id":"mention-id","platform":"instagram","type":"caption","mediaId":"media","postId":null,"commentId":null,
                      "accountId":"mine","accountUsername":"shop","content":"Caption","permalink":null,"authorUrn":null,
                      "authorName":null,"authorUsername":"person","authorPicture":null,"organizationalEntity":"",
                      "publishedAt":"2026-12-10T12:00:00Z","createdAt":"2026-12-10T12:00:00Z"}],
             "pagination":{"nextCursor":null,"hasMore":false}}
            """;
        var requests = new List<string>();
        var handler = new Handler
        {
            Respond = request =>
            {
                requests.Add(request.RequestUri!.AbsoluteUri);
                return request.Method == HttpMethod.Get
                    ? new(HttpStatusCode.OK) { Content = new StringContent(page) }
                    : new(HttpStatusCode.Created) { Content = new StringContent("""{"id":"reply-id"}""") };
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var command = new ReplyMention("mention-id", "Thanks", "valid-cursor", true, 30);
        var foreign = Assert.Throws<SocialProviderException>(() => adapter.Execute("other", "profile", command, "stable-key"));
        Assert.Equal("instagram_mention_scope_mismatch", foreign.Code);
        Assert.Single(requests);

        var reply = adapter.Execute("mine", "profile", command, "stable-key");
        Assert.Equal("reply-id", reply.ResourceId);
        Assert.Equal(3, requests.Count);
        Assert.Contains("accountId=mine", requests[1]);
        Assert.Contains("cursor=valid-cursor", requests[1]);
        Assert.Contains("order=asc", requests[1]);
        Assert.DoesNotContain("profileId=", requests[1]);
        Assert.EndsWith("/mentions/mention-id/replies", requests[2]);
        Assert.Equal("stable-key", handler.Key);
    }

    [Fact]
    public void InstagramContactRelationshipResolvesTheParticipantWithinTheSameBoundAccount()
    {
        var calls = new List<string>();
        var handler = new Handler
        {
            Respond = request =>
            {
                var location = request.RequestUri!.AbsoluteUri;
                calls.Add(location);
                var payload = location.Contains("/conversations/", StringComparison.Ordinal)
                    ? """
                      {"id":"thread","platformConversationId":"native-thread","accountId":"own","accountUsername":"shop","pageId":null,
                       "platform":"instagram","status":"active","participantId":"ig-person","participantUsername":"person",
                       "participantPicture":null,"participants":[],"adAttribution":null,"referral":null}
                      """
                    : """
                      {"userId":"ig-person","accountId":"own","isFollower":true,"isFollowedByAccount":false,"followerCount":23,
                       "isVerified":false,"username":"person","name":"Person","unavailableReason":null}
                      """;
                return new(HttpStatusCode.OK) { Content = new StringContent(payload) };
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var query = new AccountRelationship(Refresh: true, ConversationId: "thread");
        var denied = Assert.Throws<SocialProviderException>(() => adapter.Read("other", "profile", query, new()));
        Assert.Equal("instagram_conversation_not_found", denied.Code);
        Assert.Single(calls);

        var relationship = adapter.Read("own", "profile", query, new()).RequirePayload<InstagramProviderAccountRelationship>();
        Assert.True(relationship.IsFollower);
        Assert.Equal(23m, relationship.FollowerCount);
        Assert.EndsWith("/accounts/own/relationships/ig-person?refresh=true", calls[^1]);
    }

    [Fact]
    public void PublishingHistoryPreservesScopedFiltersAndRefusesForeignPosts()
    {
        const string empty = """{"data":[],"pagination":{"nextCursor":"next","hasMore":true}}""";
        const string foreign = """{"data":[{"platforms":[{"platform":"instagram","accountId":"other"}]}]}""";
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent(empty) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var from = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var filters = new Posts(InstagramPostStatus.Published, from, from.AddDays(7), OldestFirst: true,
            CreatedBy: "member", Fields: ["id", "status", "createdBy"],
            Search: "launch", Tags: ["winter", "sale"], UpdatedSince: from);
        var result = adapter.Read("mine", "profile", filters, new("previous", 25))
            .RequirePayload<InstagramProviderListPostsResponse>();
        Assert.Equal("next", result.Pagination.NextCursor);
        Assert.Contains("accountId=mine", handler.Path);
        Assert.Contains("profileId=profile", handler.Path);
        Assert.Contains("platform=instagram", handler.Path);
        Assert.Contains("cursor=previous", handler.Path);
        Assert.Contains("status=published", handler.Path);
        Assert.Contains("fromDate=2026-12-01", handler.Path);
        Assert.Contains("toDate=2026-12-08", handler.Path);
        Assert.Contains("sort=scheduled-asc", handler.Path);
        Assert.Contains("createdBy=member", handler.Path);
        Assert.Contains("fields=id%2Cstatus%2CcreatedBy", handler.Path);
        Assert.Contains("search=launch", handler.Path);
        Assert.Contains("tags=winter%2Csale", handler.Path);
        Assert.Contains("updatedSince=2026-12-01T00%3A00%3A00.0000000%2B00%3A00", handler.Path);
        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent(foreign) };
        Assert.Equal("instagram_post_not_found", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", filters, new())).Code);
        Assert.Equal("instagram_post_filter_invalid", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", filters with { To = from.AddDays(32) }, new())).Code);
        Assert.Equal("instagram_post_filter_invalid", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", filters with { CreatedBy = "member", From = null, To = null }, new())).Code);
        Assert.Equal("instagram_post_filter_invalid", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", filters with { Fields = ["id", "unknown"] }, new())).Code);
        Assert.Equal("instagram_post_filter_invalid", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", filters with { Search = " " }, new())).Code);
        Assert.Equal("instagram_post_filter_invalid", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", filters with { Tags = ["winter,sale"] }, new())).Code);
    }

    [Fact]
    public void InstagramTypingAndThreadControlUseTheCanonicalOwnedConversation()
    {
        var handler = new Handler
        {
            Respond = request => new(HttpStatusCode.OK)
            {
                Content = new StringContent(request.Method == HttpMethod.Get
                    ? """{"id":"canonical","accountId":"mine","platform":"instagram"}"""
                    : request.RequestUri!.AbsolutePath.EndsWith("/typing-indicators", StringComparison.Ordinal)
                        ? """{"conversationId":"canonical","sent":false}"""
                        : """{"conversationId":"canonical","control":{"owner":"other","ownerAppId":"1217981644879628"}}""")
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Equal("instagram_conversation_not_found", Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("other", "profile", new Typing("incoming"), "other")).Code);
        Assert.Equal(1, handler.Calls);
        Assert.False(adapter.Execute("mine", "profile", new Typing("incoming"), "typing").Inbox?.TypingSent);
        Assert.EndsWith("/conversations/canonical/typing-indicators", handler.Path);
        Assert.Null(handler.Body);
        var pass = new ThreadControl("incoming", InstagramThreadControlAction.Pass, "1217981644879628", "Owner requested handover");
        var applied = adapter.Execute("mine", "profile", pass, "handover");
        Assert.Equal("other", applied.Inbox?.ThreadOwner);
        Assert.Equal("1217981644879628", applied.Inbox?.ThreadOwnerAppId);
        Assert.EndsWith("/conversations/canonical/thread-control", handler.Path);
        using var request = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal("pass", request.RootElement.GetProperty("action").GetString());
        Assert.Equal(pass.TargetAppId, request.RootElement.GetProperty("targetAppId").GetString());
        Assert.Equal(pass.Metadata, request.RootElement.GetProperty("metadata").GetString());
        Assert.False(request.RootElement.TryGetProperty("target", out _));
        Assert.Equal("instagram_thread_control_invalid", Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("mine", "profile", pass with { TargetAppId = null }, "invalid")).Code);
        Assert.Equal(HttpMethod.Get, handler.Method);
    }

    [Fact]
    public void TrackingWindowsScopeReadsAndCancellationAndReturnTheImportJob()
    {
        const string window = """
            {"id":"window","postId":"external","accountId":"mine","platform":"instagram","platformPostId":"123",
             "startsAt":"2026-12-01T00:00:00Z","endsAt":"2026-12-31T00:00:00Z","status":"open","finalReadAt":null,
             "completionReason":null,"requestedBy":"vitreum","latest":null}
            """;
        const string job = """
            {"id":"sync","type":"external_posts_sync","status":"queued","progress":{"done":0,"total":1},"result":null,"errors":[]}
            """;
        var handler = new Handler
        {
            Respond = request => new(request.Method == HttpMethod.Post ? HttpStatusCode.Accepted : HttpStatusCode.OK)
            {
                Content = new StringContent(request.Method == HttpMethod.Post ? job : request.Method == HttpMethod.Delete
                    ? window.Replace("\"open\"", "\"cancelled\"", StringComparison.Ordinal) : window)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Equal("instagram_tracking_window_not_found", Assert.Throws<SocialProviderException>(
            () => adapter.Execute("other", "profile", new DeletePostWindow("window"), "invalid")).Code);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(HttpMethod.Get, handler.Method);
        var cancel = adapter.Execute("mine", "profile", new DeletePostWindow("window"), "cancel-key");
        Assert.Equal("succeeded", cancel.State);
        Assert.Equal(HttpMethod.Delete, handler.Method);
        var start = adapter.Execute("mine", "profile",
            new CreatePostWindow(Url: "https://www.instagram.com/p/owned/", TrackingDays: 12, RequestedBy: "vitreum"), "open-key");
        Assert.Equal("awaiting_post_sync", start.State);
        Assert.Equal("sync", start.ResourceId);
        Assert.Equal("open-key", handler.Key);
        using var request = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal("mine", request.RootElement.GetProperty("accountId").GetString());
        Assert.Equal(12, request.RootElement.GetProperty("trackingDays").GetInt32());
        handler.Respond = _ => new(HttpStatusCode.OK)
        {
            Content = new StringContent($$$"""{"data":[{{{window}}}],"pagination":{"nextCursor":"next","hasMore":true}}""")
        };
        var page = adapter.Read("mine", "profile", new PostWindows(InstagramPostWindowStatus.Open), new("prior", 10))
            .RequirePayload<InstagramProviderListPostWindowsResponse>();
        Assert.EndsWith("/metrics/post-windows?accountId=mine&limit=10&cursor=prior&status=open", handler.Path);
        Assert.Equal("next", page.Pagination.NextCursor);
        Assert.Equal("window", Assert.Single(page.Data).Id);
        Assert.Equal("instagram_tracking_window_scope_mismatch", Assert.Throws<SocialProviderException>(
            () => adapter.Read("other", "profile", new PostWindows(), new())).Code);
    }

    [Theory]
    [InlineData(true, "123", "platformPostId")]
    [InlineData(false, "external", "postId")]
    public void TrackingByIdVerifiesOwnershipBeforeSendingTheIdOnly(bool native, string postId, string query)
    {
        const string metrics = """
            {"data":[{"postId":null,"externalPostId":"external","accountId":"mine","profileId":"profile","platform":"instagram",
            "platformPostId":"123","platformPostUrl":null,"publishedAt":null,"lastSyncedAt":null,"syncStatus":"synced",
            "syncError":null,"isOwner":true,"isAd":false,"metrics":{}}],
            "pagination":{"nextCursor":null,"hasMore":false},
            "meta":{"entity":"post","granularity":"total","fromDate":null,"toDate":null,"missingIds":[],"total":1,"stale":false,"staleSince":null}}
            """;
        const string window = """
            {"id":"window","postId":"external","accountId":"mine","platform":"instagram","platformPostId":"123",
             "startsAt":"2026-12-01T00:00:00Z","endsAt":"2026-12-31T00:00:00Z","status":"open","finalReadAt":null,
             "completionReason":null,"requestedBy":"vitreum","latest":null}
            """;
        var handler = new Handler
        {
            Respond = request =>
            {
                if (request.Method == HttpMethod.Get)
                {
                    Assert.Contains($"{query}={postId}", request.RequestUri!.Query, StringComparison.Ordinal);
                    Assert.DoesNotContain("accountId=", request.RequestUri.Query, StringComparison.Ordinal);
                    Assert.DoesNotContain("platform=", request.RequestUri.Query, StringComparison.Ordinal);
                }
                return new(HttpStatusCode.OK) { Content = new StringContent(request.Method == HttpMethod.Get ? metrics : window) };
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Equal("instagram_tracking_post_not_found", Assert.Throws<SocialProviderException>(
            () => adapter.Execute("other", "profile", new CreatePostWindow(PostId: postId, NativeId: native), "other")).Code);
        Assert.Equal(1, handler.Calls);
        Assert.Equal("window", adapter.Execute("mine", "profile", new CreatePostWindow(PostId: postId, NativeId: native), "key").ResourceId);
        using var request = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal(postId, request.RootElement.GetProperty("postId").GetString());
        Assert.False(request.RootElement.TryGetProperty("accountId", out _));
    }

    [Fact]
    public void LiveMentionUsesTheNativeKindAndRejectsADifferentMentionId()
    {
        const string payload = """{"id":"native-comment","text":"Mentioned you","likeCount":4,"media":{"id":"native-post"}}""";
        var handler = new Handler
        {
            Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(payload) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var mention = adapter.Read("mine", "profile", new AccountMention("native-comment", InstagramMentionKind.Comment), new())
            .RequirePayload<InstagramLiveMention>();
        Assert.EndsWith("/accounts/mine/mentions/native-comment?kind=comment", handler.Path);
        Assert.Equal("Mentioned you", mention.Text);
        Assert.Equal("native-post", mention.MediaId);
        Assert.Equal(4L, mention.LikeCount);
        Assert.Equal("instagram_mention_not_found", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", new AccountMention("foreign-comment", InstagramMentionKind.Comment), new())).Code);
    }

    [Fact]
    public void InstagramProfileLookupKeepsDocumentedBusinessDiscoveryFieldsAndChecksTheRequestedHandle()
    {
        const string payload = """
            {"platform":"instagram","profile":{"id":"business","username":"Creator","followersCount":100},
             "media":[{"id":"carousel","mediaType":"CAROUSEL_ALBUM","likeCount":null,
                       "children":[{"id":"slide","mediaType":"IMAGE","mediaUrl":"https://media.example/slide"}]}],
             "pagination":{"nextCursor":"older","hasMore":true}}
            """;
        var handler = new Handler
        {
            Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(payload) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var result = adapter.Read("mine", "profile", new AccountProfileLookup("creator"), new("current", 12))
            .RequirePayload<InstagramProfileDiscovery>();
        Assert.Contains("/accounts/mine/profile-lookups?", handler.Path);
        Assert.Contains("cursor=current", handler.Path);
        Assert.Contains("username=creator", handler.Path);
        Assert.Equal("older", result.NextCursor);
        Assert.Equal(100, result.Profile.FollowersCount);
        var media = Assert.Single(result.Media);
        Assert.Null(media.LikeCount);
        Assert.Equal("slide", Assert.Single(media.Children!).Id);
        Assert.Equal("instagram_profile_lookup_mismatch", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", new AccountProfileLookup("other"), new())).Code);
    }

    [Fact]
    public void PublishingValidationInspectsTheBoundPayloadWithoutCreatingAPost()
    {
        const string report = """
            {"valid":false,"issues":[{"severity":"error","platform":"instagram","code":null,
             "message":"Instagram posts require media content (images or videos)"}],
             "destinations":[{"platform":"instagram","accountId":"mine","tiktokDirectPost":null,"characters":{"count":44,"limit":2200}}]}
            """;
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent(report) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var post = new InstagramPost("caption", InstagramPostKind.Feed, [new("https://media.example/source.jpg", "image/jpeg")]);
        var read = new ValidatePost(post);
        var result = adapter.Read("mine", "profile", read, new()).RequirePayload<InstagramProviderPostValidation>();
        Assert.False(result.Valid);
        Assert.Equal(44m, Assert.Single(result.Destinations).Characters!.Count);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.EndsWith("/posts/validations", handler.Path);
        Assert.Null(handler.Key);
        using var request = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal("mine", request.RootElement.GetProperty("platforms")[0].GetProperty("accountId").GetString());
        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent(report.Replace("\"mine\"", "\"foreign\"", StringComparison.Ordinal)) };
        Assert.Equal("instagram_post_validation_scope_mismatch", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", read, new())).Code);
    }

    [Fact]
    public void EventDeliveryRepairChecksPlatformIdentityBeforeMutatingTheBoundSubscription()
    {
        const string subscription = """
            {"platform":"instagram","instagramUserId":"ig-own","subscriptionId":"old","missingFields":["messages"],
             "appSubscribed":true,"subscribedFields":["comments"]}
            """;
        const string repaired = """
            {"platform":"instagram","instagramUserId":"ig-own","subscriptionId":"new","missingFields":[],
             "resubscribed":true,"previousSubscriptionId":"old","recreated":true}
            """;
        var handler = new Handler
        {
            Respond = request => new(HttpStatusCode.OK)
            {
                Content = new StringContent(request.Method == HttpMethod.Get ? subscription : repaired)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Equal("instagram_webhook_subscription_scope_mismatch", Assert.Throws<SocialProviderException>(
            () => adapter.Execute("mine", "profile", new RepairWebhookSubscription("ig-other"), "wrong")).Code);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(HttpMethod.Get, handler.Method);
        var receipt = adapter.Execute("mine", "profile", new RepairWebhookSubscription("ig-own"), "stable");
        Assert.Equal(3, handler.Calls);
        Assert.EndsWith("/accounts/mine/webhook-subscription/repairs", handler.Path);
        Assert.Equal("succeeded", receipt.State);
        Assert.Null(receipt.Result);
    }

    [Fact]
    public void CaptionPollsAreTypedAndResultsAreScopedToThePostAndAccount()
    {
        var poll = new InstagramCaptionPoll(["First choice", "Second choice"], ExtendedDuration: true);
        var post = new InstagramPost("Pick one", InstagramPostKind.Feed,
            [new("https://media.example/source.jpg", "image/jpeg")], Options: new(Poll: poll));
        var mapping = ZernioOperatingPort.Map("mine", "profile", new CreatePost(post));
        var body = JsonSerializer.SerializeToElement(mapping.Body, ZernioV2Client.JsonOptions);
        var providerPoll = body.GetProperty("platforms")[0].GetProperty("platformOptions").GetProperty("poll");
        Assert.True(providerPoll.GetProperty("extendedDuration").GetBoolean());
        Assert.Equal("First choice", providerPoll.GetProperty("options")[0].GetString());
        Assert.Equal("instagram_invalid_caption_poll", Assert.Throws<SocialProviderException>(
            () => ZernioOperatingPort.Map("mine", "profile", new CreatePost(post with { Kind = InstagramPostKind.Story }))).Code);

        const string results = """
            {"postId":"post","accountId":"mine","platform":"instagram","platformPostId":"123",
             "poll":{"options":[{"text":"First choice","votesPercentage":0.75}],"totalVotes":4,"expiresAt":null}}
            """;
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent(results) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var response = adapter.Read("mine", "profile", new PostPoll("post"), new()).RequirePayload<InstagramProviderPostPoll>();
        Assert.EndsWith("/posts/post/poll?accountId=mine", handler.Path);
        Assert.Equal(0.75m, Assert.Single(response.Poll!.Options).VotesPercentage);
        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent(results.Replace("\"mine\"", "\"foreign\"", StringComparison.Ordinal)) };
        Assert.Equal("instagram_post_not_found", Assert.Throws<SocialProviderException>(
            () => adapter.Read("mine", "profile", new PostPoll("post"), new())).Code);
    }

    [Fact]
    public void InstagramMediaPreparationUsesTheStoryTargetAndReadsOnlyMatchingInstagramJobs()
    {
        const string pending = """
            {"id":"prepare-1","type":"media_preparation","status":"queued","progress":{"done":0,"total":1},"result":null,"errors":[]}
            """;
        const string complete = """
            {"id":"prepare-1","type":"media_preparation","status":"succeeded","progress":{"done":1,"total":1},"errors":[],
             "result":{"target":"instagram_story","url":"https://media.example/prepared.jpg","changed":true,
                       "mediaType":"image","originalSize":2000,"outputSize":1000}}
            """;
        var handler = new Handler
        {
            Response = new(HttpStatusCode.Accepted) { Content = new StringContent(pending) }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var write = adapter.Execute("mine", "profile",
            new PrepareMedia("https://media.example/source.png", InstagramPostKind.Story), "stable-key");
        Assert.EndsWith("/media/preparations", handler.Path);
        Assert.Equal("stable-key", handler.Key);
        Assert.Equal("prepare-1", write.ResourceId);
        Assert.Null(write.Result);
        using var request = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal("instagram_story", request.RootElement.GetProperty("target").GetString());
        Assert.Equal("https://media.example/source.png", request.RootElement.GetProperty("url").GetString());

        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent(complete) };
        var read = adapter.Read("mine", "profile", new MediaPreparationStatus("prepare-1"), new()).RequirePayload<InstagramProviderJob>();
        Assert.Equal("https://media.example/prepared.jpg", read.Option3?.Result?.Url);
        handler.Response = new(HttpStatusCode.OK) { Content = new StringContent(complete) };
        var foreign = Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", new MediaPreparationStatus("wrong-job"), new()));
        Assert.Equal("instagram_media_preparation_not_found", foreign.Code);
    }

    [Fact]
    public void TrackingMetricCatalogUsesTheInstagramPlatformAndTrackingEntity()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK) { Content = new StringContent("""{"data":[],"pagination":{"nextCursor":null,"hasMore":false}}""") }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        adapter.Read("mine", "profile", new MetricCatalog(InstagramMetricArea.Tracking), new());
        Assert.Contains("entity=tracking", handler.Path);
        Assert.Contains("platform=instagram", handler.Path);
        Assert.DoesNotContain("entity=ads", handler.Path);
    }

    [Fact]
    public void AccountMetricsBindTheInstagramAccountAndCarryRequestedPeriodAttributionAndMetrics()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"data":[{"date":"2026-12-01","accountId":"mine","platform":"instagram","profileId":"profile","username":"shop",
                               "metrics":{"postCount":2,"likes":9}}],
                     "pagination":{"nextCursor":null,"hasMore":false},
                     "meta":{"entity":"accounts","granularity":"day","groupBy":"account","attribution":"received",
                             "fromDate":"2026-12-01","toDate":"2026-12-06","stale":false,"staleSince":null}}
                    """)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var start = new DateOnly(2026, 12, 1);
        var query = new AccountMetrics(start, start.AddDays(5), ["postCount", "likes"], InstagramMetricPeriod.Day,
            InstagramAccountMetricGroup.Account, InstagramMetricAttribution.Received, InstagramPostMetricOrigin.External);
        var invalid = Assert.Throws<SocialProviderException>(() =>
            adapter.Read("mine", "profile", query with { To = start.AddDays(92) }, new()));
        Assert.Equal("instagram_metric_invalid_query", invalid.Code);
        Assert.Equal(0, handler.Calls);

        var result = adapter.Read("mine", "profile", query, new()).RequirePayload<InstagramProviderGetAccountMetricsResponse>();
        Assert.Equal(9m, Assert.Single(result.Data).Metrics["likes"]);
        Assert.Contains("accountId=mine", handler.Path);
        Assert.DoesNotContain("platform=", handler.Path);
        Assert.DoesNotContain("profileId=", handler.Path);
        Assert.Contains("granularity=day", handler.Path);
        Assert.Contains("attribution=received", handler.Path);
        Assert.Contains("origin=external", handler.Path);
        Assert.Contains("groupBy=account", handler.Path);
        Assert.Contains("metrics=postCount%2Clikes", handler.Path);
        Assert.Contains("fromDate=2026-12-01", handler.Path);
    }

    [Fact]
    public void MediaInspectionPostsTheUrlAndProjectsTheProviderDecision()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"valid":true,"contentType":"image/jpeg","size":1000,"type":"image","format":"jpeg","width":1080,
                     "height":1080,"inspection":"decoded","platformLimits":{"instagram":{"maxBytes":8388608,"withinLimit":true}}}
                    """)
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        const string url = "https://media.example/photo.jpg";
        var check = adapter.Read("mine", "profile", new ValidateMedia(url), new())
            .RequirePayload<InstagramProviderMediaValidation>();
        Assert.EndsWith("/media/validations", handler.Path);
        using var request = JsonDocument.Parse(Assert.IsType<string>(handler.Body));
        Assert.Equal(url, request.RootElement.GetProperty("url").GetString());
        var valid = Assert.IsType<InstagramProviderMediaValidationOption1>(check.Option1);
        Assert.True(valid.Valid);
        Assert.Equal("decoded", valid.Inspection.Value);
        Assert.True(valid.PlatformLimits?["instagram"].WithinLimit);
    }

    [Fact]
    public void InboxFilteringRequestsCountsAndKeepsTheInstagramAccountScope()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.NotFound) { Content = new StringContent("{}") }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Throws<SocialProviderException>(() => adapter.Read("mine", "profile",
            new Conversations(OnlyUnread: true, Tags: ["lead", "repeat"],
                OldestFirst: true, IncludeTotal: true, IncludeUnreadCount: true), new("opaque", 25)));
        Assert.Contains("profileId=profile", handler.Path);
        Assert.Contains("accountId=mine", handler.Path);
        Assert.Contains("platform=instagram", handler.Path);
        Assert.Contains("tags=lead%2Crepeat", handler.Path);
        Assert.Contains("unread=true", handler.Path);
        Assert.Contains("sort=last-message-asc", handler.Path);
        Assert.Contains("include=total%2CunreadCount", handler.Path);
    }

    [Fact]
    public void MessageToAnotherBoundAccountStopsBeforeProviderWrite()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"thread","accountId":"other","platform":"instagram"}""")
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var error = Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("mine", "profile", new SendMessage("thread", "Hello"), "stable"));
        Assert.Equal("instagram_conversation_not_found", error.Code);
        Assert.True(error.Details?.RefusedBeforeExecution == true);
        Assert.Equal(1, handler.Calls);
        Assert.EndsWith("/conversations/thread", handler.Path);
    }
    [Fact]
    public void CommentCommandsRefuseUnboundIdentifiersBeforeProviderWrite()
    {
        var handler = new Handler();
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        InstagramCommand[] commands =
        [
            new ReplyComment("other:post:comment", "Reply"), new PrivateReply("other:post:comment", "Reply"),
            new ModerateComment("bare-comment-id", Hidden: true), new DeleteComment("other:post:comment")
        ];
        foreach (var command in commands)
        {
            var error = Assert.Throws<SocialProviderException>(() => adapter.Execute("mine", "profile", command, "stable"));
            Assert.Equal("instagram_comment_not_found", error.Code);
            Assert.True(error.Details?.RefusedBeforeExecution == true);
        }
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void ReplyCommentNormalizesBareIdAgainstBoundPost()
    {
        var handler = new Handler
        {
            Response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"mine:post-1:comment-1","platformCommentId":"comment-1","platform":"instagram","isReply":true}""")
            }
        };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var result = adapter.Execute("mine", "profile", new ReplyComment("comment-1", "Reply", "post-1"), "stable");
        Assert.Equal("mine:post-1:comment-1", result.ResourceId);
        Assert.Equal(1, handler.Calls);
        Assert.EndsWith("/comments/mine%3Apost-1%3Acomment-1/replies", handler.Path);
    }

    [Fact]
    public void JobReadUsesCuratedPathWithoutUnsupportedPagination()
    {
        var handler = new Handler { Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"job/x\"}") } };
        var adapter = new ZernioOperatingPort(Client(handler,new(new())));
        adapter.Read("account",string.Empty,new Job("job/x"),new("opaque+/=",25));
        Assert.EndsWith("/jobs/job%2Fx",handler.Path);
        Assert.Equal("instagram_job_not_found", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("account", string.Empty, new Job("another-job"), new())).Code);
    }
    [Fact]
    public void AccountOverridesRequireValidFieldsAndMatchingProviderConfirmation()
    {
        var payload = """{"id":"own","platform":"instagram","profileId":"profile","platformUserId":"1234567890","username":"shop","displayName":"Shop label","profilePicture":null,"profileUrl":"https://www.instagram.com/shop/","status":"connected","parkedAt":null,"platformStatus":"active","parentAccountId":null,"isActive":true,"needsReconnection":false,"tokenExpiresAt":"2026-12-11T10:00:00.000Z","isEnabled":true,"managedByZernio":false,"requestedScopeAreas":null,"oauthAppId":null,"rateLimitedUntil":null,"messagingRestriction":null,"xCapabilities":null,"xCapabilitiesAutoDisabled":null,"createdAt":"2026-10-01T09:00:00.000Z","updatedAt":"2026-12-03T16:42:10.000Z"}""";
        var handler = new Handler { Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(payload) } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        foreach (var command in new[] { new UpdateAccountSettings(), new UpdateAccountSettings(DisplayName: " "),
                     new UpdateAccountSettings(Username: new string('x', 256)) })
            Assert.Equal("instagram_account_settings_invalid",
                Assert.Throws<SocialProviderException>(() => adapter.Execute("own", "profile", command, "key")).Code);
        Assert.Equal(0, handler.Calls);
        var saved = adapter.Execute("own", "profile", new UpdateAccountSettings("Shop label", "shop"), "stable-key");
        Assert.Equal("own", saved.ResourceId);
        Assert.Equal("succeeded", saved.State);
        Assert.Null(saved.Result);
        Assert.Equal(HttpMethod.Patch, handler.Method);
        Assert.EndsWith("/accounts/own", handler.Path);
        Assert.Equal("stable-key", handler.Key);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("Shop label", body.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("shop", body.RootElement.GetProperty("username").GetString());
        Assert.Equal("instagram_account_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("other", "profile", new UpdateAccountSettings("Shop"), "other-key")).Code);
        Assert.Equal("instagram_account_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Execute("own", "other-profile", new UpdateAccountSettings("Shop"), "other-key")).Code);
    }

    [Fact]
    public void CommentAuthorRelationshipPreservesUnknownConsentAndRejectsMismatchedAccounts()
    {
        const string payload = """
            {"userId":"1312733120229708","accountId":"own","isFollower":null,"isFollowedByAccount":null,"followerCount":null,
             "isVerified":null,"username":null,"name":null,"unavailableReason":"consent_required"}
            """;
        var handler = new Handler { Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(payload) } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        Assert.Equal("instagram_relationship_invalid_scope", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("own", "profile", new AccountRelationship(UserId: "../other"), new())).Code);
        Assert.Equal(0, handler.Calls);
        var query = new AccountRelationship(UserId: "1312733120229708", Refresh: true);
        var result = adapter.Read("own", "profile", query, new()).RequirePayload<InstagramProviderAccountRelationship>();
        Assert.Null(result.IsFollower);
        Assert.Equal("consent_required", result.UnavailableReason);
        Assert.EndsWith("/accounts/own/relationships/1312733120229708?refresh=true", handler.Path);
        Assert.Equal("instagram_relationship_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("other", "profile", query, new())).Code);
        Assert.Equal("instagram_relationship_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("own", "profile", query with { UserId = "999" }, new())).Code);
    }

    [Fact]
    public void ConnectionReadsPreserveScopeFiltersAndProviderPagination()
    {
        var payload = """{"id":"own","platform":"instagram","profileId":"profile","platformUserId":"1234567890","username":"shop","displayName":"Shop label","profilePicture":null,"profileUrl":"https://www.instagram.com/shop/","status":"connected","parkedAt":null,"platformStatus":"active","parentAccountId":null,"isActive":true,"needsReconnection":false,"tokenExpiresAt":"2026-12-11T10:00:00.000Z","isEnabled":true,"managedByZernio":false,"requestedScopeAreas":null,"oauthAppId":null,"rateLimitedUntil":null,"messagingRestriction":null,"xCapabilities":null,"xCapabilitiesAutoDisabled":null,"createdAt":"2026-10-01T09:00:00.000Z","updatedAt":"2026-12-03T16:42:10.000Z"}""";
        var response = payload;
        var handler = new Handler { Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(response) } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var account = adapter.Read("own", "profile", new AccountConnection(), new()).RequirePayload<InstagramProviderAccount>();
        Assert.Equal("shop", account.Username);
        Assert.Contains("include=permissions%2CinboundActivity%2Cprofile", handler.Path);
        Assert.DoesNotContain("limit=", handler.Path);
        Assert.Equal("instagram_account_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("other", "profile", new AccountConnection(), new())).Code);
        var query = new AccountConnections("parked", "shop", true, true);
        response = "{\"data\":[" + payload + "],\"pagination\":{\"nextCursor\":\"next+/=\",\"hasMore\":true}}";
        var page = adapter.Read("own", "profile", query, new("opaque+/=", 7)).RequirePayload<InstagramProviderListAccountsResponse>();
        Assert.Equal("next+/=", page.Pagination.NextCursor);
        Assert.True(page.Pagination.HasMore);
        foreach (var filter in new[] { "profileId=profile", "platform=instagram", "status=parked", "search=shop", "category=social", "excludeHidden=true", "includeOverLimit=true", "limit=7", "cursor=opaque%2B%2F%3D" })
            Assert.Contains(filter, handler.Path);
        response = response.Replace("\"profileId\":\"profile\"", "\"profileId\":\"foreign\"");
        Assert.Equal("instagram_account_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("own", "profile", query, new())).Code);
        var calls = handler.Calls;
        Assert.Throws<SocialProviderException>(() => adapter.Read("own", "profile", new AccountConnections("unknown"), new()));
        Assert.Throws<SocialProviderException>(() => adapter.Read("own", "profile", new AccountConnections(Search: " "), new()));
        Assert.Equal(calls, handler.Calls);
    }

    [Fact]
    public void ProfileHealthKeepsEmptyFilteredPagesAndSummaryPrecision()
    {
        var response = """{"data":[],"pagination":{"nextCursor":"next","hasMore":true},"summary":{"total":1000,"healthy":900,"warning":90,"error":10,"needsReconnect":10,"precision":"atLeast"}}""";
        var handler = new Handler { Respond = _ => new(HttpStatusCode.OK) { Content = new StringContent(response) } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var page = adapter.Read("own", "profile", new AccountHealth("error", true), new()).RequirePayload<InstagramProviderListAccountHealthResponse>();
        Assert.Empty(page.Data);
        Assert.Equal("next", page.Pagination.NextCursor);
        Assert.Equal("atLeast", page.Summary!.Precision.Value);
        Assert.Contains("include=summary", handler.Path);
        adapter.Read("own", "profile", new AccountHealth("error", true), new("next"));
        Assert.DoesNotContain("include=", handler.Path);
        response = "{\"data\":[" + """{"id":"own","platform":"instagram","username":"shop","displayName":null,"profileId":"profile","ownerUserId":"owner","status":"healthy","needsReconnect":false,"canPost":true,"canFetchAnalytics":true,"analyticsSupported":true,"scopeAreas":null,"tokenValid":true,"tokenExpiresAt":null,"tokenExpiresIn":null,"tokenNeedsRefresh":false,"issues":[],"messagingRestriction":null,"publishingRestriction":null,"analyticsSync":null,"analyticsOff":null,"inboundActivity":null,"coexistenceHistorySync":null,"postingDelay":null,"disconnectReason":null,"disconnectionType":null,"unhealthySince":null,"providerError":null}""" + "],\"pagination\":{\"nextCursor\":null,\"hasMore\":false}}";
        Assert.Single(adapter.Read("own", "profile", new AccountHealth(), new()).RequirePayload<InstagramProviderListAccountHealthResponse>().Data);
        response = response.Replace("\"profileId\":\"profile\"", "\"profileId\":\"foreign\"");
        Assert.Equal("instagram_account_scope_mismatch", Assert.Throws<SocialProviderException>(() =>
            adapter.Read("own", "profile", new AccountHealth(), new())).Code);
        var calls = handler.Calls;
        Assert.Throws<SocialProviderException>(() => adapter.Read("own", "profile", new AccountHealth("unknown"), new()));
        Assert.Equal(calls, handler.Calls);
    }


    [Fact]
    public void InvitationsBindProfileAndReconnectAccountAndRejectForeignMutation()
    {
        var invite = """{"id":"invite","platform":"instagram","profileId":"profile","accountId":"own","loginMethod":"facebook_login","status":"pending","inviteUrl":"https://zernio.com/invite/fictional","expiresAt":"2026-12-20T00:00:00Z","usedAt":null,"createdAt":"2026-12-14T00:00:00Z"}""";
        var response = invite;
        var handler = new Handler { Respond = request => new(HttpStatusCode.OK) { Content = new StringContent(request.Method == HttpMethod.Delete ? "{}" : response) } };
        var adapter = new ZernioOperatingPort(Client(handler, new(new())));
        var created = adapter.Execute("own", "profile", new CreateConnectionInvitation(InstagramConnectionLogin.Facebook, 14, true), "stable-invitation");
        Assert.Equal("invite", created.ResourceId);
        Assert.Equal("stable-invitation", handler.Key);
        using (var body = JsonDocument.Parse(handler.Body!))
        {
            Assert.Equal("profile", body.RootElement.GetProperty("profileId").GetString());
            Assert.Equal("own", body.RootElement.GetProperty("accountId").GetString());
            Assert.Equal("instagram", body.RootElement.GetProperty("platform").GetString());
            Assert.Equal("facebook_login", body.RootElement.GetProperty("loginMethod").GetString());
            Assert.Equal(14, body.RootElement.GetProperty("expiresInDays").GetInt32());
        }
        response = "{\"data\":[" + invite + "],\"pagination\":{\"nextCursor\":\"next\",\"hasMore\":true}}";
        var page = adapter.Read("own", "profile", new ConnectionInvitations(), new("next cursor", 7)).RequirePayload<InstagramProviderListConnectionInvitesResponse>();
        Assert.Equal("next", page.Pagination.NextCursor);
        Assert.Contains("profileId=profile", handler.Path);
        Assert.Contains("cursor=next%20cursor", handler.Path);
        Assert.DoesNotContain("accountId=", handler.Path);
        response = invite.Replace("\"profileId\":\"profile\"", "\"profileId\":\"foreign\"");
        var before = handler.Calls;
        Assert.Equal("instagram_invitation_scope_mismatch", Assert.Throws<SocialProviderException>(() => adapter.Execute("own", "profile", new RevokeConnectionInvitation("invite"), "revoke")).Code);
        Assert.Equal(before + 1, handler.Calls); // Ownership read only: no destructive request.
        Assert.Equal(HttpMethod.Get, handler.Method);
        response = invite.Replace("\"status\":\"pending\"", "\"status\":\"used\"");
        Assert.Equal("instagram_invitation_not_pending", Assert.Throws<SocialProviderException>(() => adapter.Execute("own", "profile", new RevokeConnectionInvitation("invite"), "revoke")).Code);
        response = invite;
        Assert.Equal("invite", adapter.Execute("own", "profile", new RevokeConnectionInvitation("invite"), "revoke").ResourceId);
        Assert.Equal(HttpMethod.Delete, handler.Method);
        Assert.Equal("revoke", handler.Key);
        before = handler.Calls;
        Assert.Throws<SocialProviderException>(() => adapter.Execute("own", "profile", new CreateConnectionInvitation(ExpiresInDays: 31), "invalid"));
        Assert.Throws<SocialProviderException>(() => adapter.Read("own", "profile", new ConnectionInvitation(" "), new()));
        Assert.Equal(before, handler.Calls);
        response = invite.Replace("\"id\":\"invite\"", "\"id\":\"other\"");
        Assert.Throws<SocialProviderException>(() => adapter.Read("own", "profile", new ConnectionInvitation("invite"), new()));
        response = "{\"data\":[" + invite.Replace("\"profileId\":\"profile\"", "\"profileId\":\"foreign\"") + "],\"pagination\":{\"nextCursor\":null,\"hasMore\":false}}";
        Assert.Throws<SocialProviderException>(() => adapter.Read("own", "profile", new ConnectionInvitations(), new()));
    }

    private static ZernioV2Client Client(Handler handler, SocialRequestBudget budget) => new(new Factory(handler),ZernioV2Contract.FromConfiguration(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["ZERNIO_API_KEY"] = "test" }).Build()),budget);
    private sealed class Factory(Handler handler) : IHttpClientFactory { public HttpClient CreateClient(string name) => new(handler,false); }
    private sealed class Handler : HttpMessageHandler
    {
        internal int Calls; internal string? Body; internal string? Path; internal string? Key;
        internal HttpMethod? Method;
        internal Func<HttpRequestMessage, HttpResponseMessage>? Respond;
        internal HttpResponseMessage Response = new(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"resource\"}") };
        protected override HttpResponseMessage Send(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            Calls++; Method = request.Method; Path = request.RequestUri!.AbsoluteUri;
            Body = request.Content?.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
            Key = request.Headers.TryGetValues("Idempotency-Key",out var values) ? values.Single() : null;
            return Respond?.Invoke(request) ?? Response;
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) => Task.FromResult(Send(request,cancellationToken));
    }
}
