using System.Text.Json;
using Xunit;
namespace Vitreum.Social.Tests;
public sealed class InstagramCapabilityMappingTests
{
    [Theory]
    [InlineData("""{"data":{"platforms":[{"platform":"instagram","accountId":"ours"}]}}""", true)]
    [InlineData("""{"data":{"platforms":[{"platform":"instagram","accountId":"theirs"}]}}""", false)]
    [InlineData("""{"data":{"platforms":[{"platform":"facebook","accountId":"ours"}]}}""", false)]
    [InlineData("""{"data":{"platforms":[{"platform":"instagram","accountId":"ours"},{"platform":"facebook","accountId":"theirs"}]}}""", false)]
    public void PostOperationsRequireAnUnambiguousBoundInstagramAccount(string response, bool owned)
    {
        using var document = JsonDocument.Parse(response);
        if (owned)
        {
            ZernioOperatingPort.RequireOwnedPost(document.RootElement, "ours");
            return;
        }
        var error = Assert.Throws<SocialProviderException>(
            () => ZernioOperatingPort.RequireOwnedPost(document.RootElement, "ours"));
        Assert.Equal("instagram_post_not_found", error.Code);
        Assert.True(error.Details?.RefusedBeforeExecution);
    }

    [Fact]
    public void EveryConcreteOperatingRequestHasAnExecutableMappingAndTypedResponse()
    {
        InstagramRead[] reads =
        [
            new BusinessPartners(), new Businesses(), new PageUsers("123", "456"), new ConnectionAdAccounts(),
            new AccountConnection(), new AccountConnections(), new ConnectionInvitations(), new ConnectionInvitation("invite"), new AccountCapabilities(), new AccountHealth(), new AccountPosts(), new AccountStories(), new PublishingQueueJob("job"),
            new BoundAccountHealth(), new CheckAccountHealth(),
            new AccountRelationship("person"), new AccountMention("mention", InstagramMentionKind.Comment), new AccountMentions(),
            new AccountProfileLookup("user"), new MessagingProfile(), new WebhookSubscription(),
            new ValidateMedia("https://media.example/photo.jpg"), new ValidatePost(new("", InstagramPostKind.Feed, [])),
            new MediaUploadLink("link"), new MediaPreparationStatus("job"),
            new PublishingLimits(), new DailyUsage(),
            new AccountSounds(), new AccountSound("sound"), new CollaborationInvites(), new PostCollaborators("post"),
            new HashtagPosts("tag"), new Post("post"), new PostPoll("post"), new Posts(), new ExternalPosts(), new ExternalPostsSyncStatus("job"),
            new PublishingQueues(), new PublishingQueueDetails("queue"), new PublishingQueueSlots("queue"), new NextPublishingQueueSlot("queue"),
            new Conversations(), new FindConversations("person"), new Conversation("thread"), new Messages("thread"),
            new FindMessages("text", DateTimeOffset.UnixEpoch), new Attachment("thread", "message", 0),
            new CommentedPosts(), new Comments("post"), new Mentions(), new MentionsSyncStatus("job"), new CommentAutomations(), new CommentAutomation("automation"), new MetricCatalog(),
            new CommentAutomationRuns("automation"), new AutomationRun("automation", "run"), new AutomationJob("job"), new AutomationRunEvents("automation", "run"),
            new AccountMetrics(), new PostMetrics(), new Insights(), new InboxMetrics(),
            new PostWindow("window"), new PostWindows(), new Job("job")
        ];
        var post = new InstagramPost("caption", InstagramPostKind.Feed, [new("https://media.example/photo.jpg", "image/jpeg")]);
        InstagramCommand[] commands =
        [
            new ShareBusinessPartner("123"), new CreateConnectionInvitation(), new RevokeConnectionInvitation("invite"), new RepairWebhookSubscription(), new UpdateAccountSettings(DisplayName: "Brand"),
            new UpdateMessagingProfileSettings(ClearMenu: true), new CreateMediaUploadLink(), new SetPostCommentSettings("post", true),
            new BeginUpload("photo.jpg", "image/jpeg"),
            new CompleteUpload("upload"), new PrepareMedia("https://media.example/photo.jpg"),
            new CreatePost(post), new UpdatePost("post", post), new ReviewPost("post", true),
            new HidePostFromPublishingHistory("post"), new SetPostRecycling("post", new(Enabled: true)), new StopPostRecycling("post"),
            new CreatePublishingQueueCommand(new("Weekdays", "Europe/Paris", [new(DayOfWeek.Monday, new(9, 0))])),
            new UpdatePublishingQueueCommand("queue", new(MakeDefault: true)), new DeletePublishingQueueCommand("queue"), new DeleteAllPublishingQueues(),
            new RescheduleQueuedPosts("queue"),
            new RespondToCollaborationInvite("media", true), new DeletePost("post"), new RetryPost("post"),
            new DeletePlatformPost("post"), new SyncExternalPosts(), new SetConversationStatus("thread", "archived"), new DeleteInboxCopy("thread"),
            new MarkRead("thread"), new Typing("thread"), new ThreadControl("thread", InstagramThreadControlAction.Take),
            new SendMessage("thread", "Hello"), new ReplyToMessageRequest("person", "Hello"),
            new EditMessage("thread", "message", "Edited"), new DeleteMessage("thread", "message"),
            new React("thread", "message", "❤️"), new RemoveReaction("thread", "message"),
            new Comment("post", "Comment"), new ReplyComment("account:post:comment", "Reply"),
            new PrivateReply("account:post:comment", "Reply"), new ModerateComment("account:post:comment", Hidden: true),
            new DeleteComment("account:post:comment"), new LikePost("post"), new UnlikePost("post"),
            new SyncMentions(), new ReplyMediaMention("media", "Reply"), new ReplyMention("mention", "Reply"), new CreatePostWindow(),
            new DeletePostWindow("window"), new ActivateCommentAutomation("automation"), new StartAutomationManualRun("automation", "conversation"),
            new EnrollAutomationContacts("automation", ["contact"]), new RemoveAutomationEnrollment("automation", "contact"), new TakeOverAutomation("automation"), new PauseCommentAutomation("automation"),
            new DeleteCommentAutomation("automation"), new DuplicateCommentAutomation("automation"),
            new CreateKeywordCommentAutomation("post", "Guide", ["guide"], "Here is your guide."),
            new MetricReport("ad", new(2026, 1, 1), new(2026, 1, 2), "instagram")
        ];

        AssertAllRequestTypesCovered(reads, commands);
        var readOperations = reads.Select(read => ZernioOperatingPort.MapRead("account", "profile", read).Operation);
        var commandOperations = commands.Select(command => ZernioOperatingPort.Map("account", "profile", command).Operation);
        foreach (var operation in readOperations.Concat(commandOperations))
        {
            Assert.NotNull(InstagramProviderResponseRegistry.ResponseType(operation));
            Assert.True(ZernioOperationCosts.Get(operation) > 0);
        }
    }

    private static void AssertAllRequestTypesCovered(InstagramRead[] reads, InstagramCommand[] commands)
    {
        var requests = typeof(InstagramRead).Assembly.GetTypes().Where(type => !type.IsAbstract &&
            (type.IsSubclassOf(typeof(InstagramRead)) || type.IsSubclassOf(typeof(InstagramCommand))));
        var examples = reads.Select(x => x.GetType()).Concat(commands.Select(x => x.GetType()));
        Assert.Equal(requests.OrderBy(t => t.Name), examples.OrderBy(t => t.Name));
    }

    public static IEnumerable<object[]> Writes()
    {
        yield return [new BeginUpload("a.jpg","image/jpeg"), "/media/uploads", "filename"];
        yield return [new PrepareMedia("https://example.test/a"), "/media/preparations", "target"];
        yield return [new CreatePost(new("hello", InstagramPostKind.Feed, [])), "/posts", "platforms"];
        yield return [new UpdatePost("p",new("edit",InstagramPostKind.Feed,[])), "/posts/p", "content"];
        yield return [new SendMessage("c","hi"), "/messages", "message"];
        yield return [new React("c","m","❤️"), "/conversations/c/messages/m/reactions", "emoji"];
        yield return [new ThreadControl("c", InstagramThreadControlAction.Take), "/conversations/c/thread-control", "action"];
        yield return [new PrivateReply("c","hello"), "/comments/c/private-replies", "text"];
        yield return [new ModerateComment("c", Hidden:true), "/comments/c", "hidden"];
        yield return [new ReplyMention("m","hello"), "/mentions/m/replies", "text"];
        yield return [new SyncExternalPosts(), "/accounts/a/external-posts/syncs", "postId"];
        yield return [new DuplicateCommentAutomation("automation", "Paused copy"), "/automations/automation/duplicate", "name"];
        yield return [new MetricReport("ad",new(2026,1,1),new(2026,1,2),"instagram"), "/metrics/jobs", "source"];
    }
    [Fact]
    public void CommandsMapToCuratedPathAndBody()
    {
        foreach (var row in Writes())
        {
        var command = (InstagramCommand)row[0]; var path = (string)row[1]; var field = (string)row[2];
        var mapped = ZernioOperatingPort.Map("a","profile",command);
        Assert.Equal(path,mapped.Path);
        var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions);
        // Optional null fields are omitted by the transport.
        if (command is not SyncExternalPosts) Assert.True(body.TryGetProperty(field,out _));
        }
    }
    [Fact]
    public void BodylessOperationsAndEscapedIdsStayBodyless()
    {
        foreach (var command in new InstagramCommand[] { new MarkRead("c/x"), new Typing("c/x"), new CompleteUpload("c/x"), new DeletePost("c/x"), new RemoveReaction("c/x","m") })
        {
            var mapped = ZernioOperatingPort.Map("a","p",command);
            Assert.Contains("c%2Fx",mapped.Path); Assert.Null(mapped.Body);
        }
    }

    [Fact]
    public void CommentSubtypesStayDistinct()
    {
        var first = ZernioOperatingPort.Map("a", "p", new Comment("post-1", "first"));
        var reply = ZernioOperatingPort.Map("a", "p", new ReplyComment("comment-1", "reply"));
        var privateReply = ZernioOperatingPort.Map("a", "p", new PrivateReply("comment-1", "private"));
        var moderation = ZernioOperatingPort.Map("a", "p", new ModerateComment("comment-1", Hidden: true));
        var deletion = ZernioOperatingPort.Map("a", "p", new DeleteComment("comment-1"));

        Assert.Equal("createComment", first.Operation);
        Assert.Equal("/comments", first.Path);
        var firstBody = JsonSerializer.SerializeToElement(first.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("post-1", firstBody.GetProperty("postId").GetString());
        Assert.Equal("createCommentReply", reply.Operation);
        Assert.Equal("/comments/comment-1/replies", reply.Path);
        Assert.Equal("createCommentPrivateReply", privateReply.Operation);
        Assert.Equal("/comments/comment-1/private-replies", privateReply.Path);
        Assert.Equal("updateComment", moderation.Operation);
        Assert.Equal("/comments/comment-1", moderation.Path);
        Assert.Equal("deleteComment", deletion.Operation);
        Assert.Equal("/comments/comment-1", deletion.Path);
    }

    [Fact]
    public void PostWindowCommandsUseDedicatedMetricsOperations()
    {
        var create = ZernioOperatingPort.Map(
            "account-1",
            "profile-1",
            new CreatePostWindow("post-1", null, 7, "growth-coach"));
        var delete = ZernioOperatingPort.Map(
            "account-1",
            "profile-1",
            new DeletePostWindow("window-1"));

        Assert.Equal("createPostWindow", create.Operation);
        Assert.Equal("/metrics/post-windows", create.Path);
        using (var body = JsonDocument.Parse(
            JsonSerializer.Serialize(create.Body, ZernioV2Client.JsonOptions)))
        {
            Assert.Equal("post-1", body.RootElement.GetProperty("postId").GetString());
            Assert.False(body.RootElement.TryGetProperty("accountId", out _));
            Assert.Equal(7, body.RootElement.GetProperty("trackingDays").GetInt32());
        }

        Assert.Equal("deletePostWindow", delete.Operation);
        Assert.Equal("/metrics/post-windows/window-1", delete.Path);
        Assert.Null(delete.Body);
    }

    [Fact]
    public void RecyclingMapsIntervalCaptionsAndExplicitNullLimits()
    {
        var settings = new InstagramPostRecycling(Enabled: true, Gap: 2, Interval: InstagramRecyclingInterval.Week,
            CaptionVariations: ["First", "Second"], ClearMaximumCopies: true, ClearEndDate: true);
        var write = ZernioOperatingPort.Map("account", "profile", new SetPostRecycling("post", settings));
        var stop = ZernioOperatingPort.Map("account", "profile", new StopPostRecycling("post"));
        var body = JsonSerializer.SerializeToElement(write.Body, ZernioV2Client.JsonOptions);
        Assert.Equal(HttpMethod.Patch, write.Method);
        Assert.Equal("updatePostRecycling", write.Operation);
        Assert.Equal("/posts/post/recycling", write.Path);
        Assert.True(body.GetProperty("enabled").GetBoolean());
        Assert.Equal(2, body.GetProperty("gap").GetInt64());
        Assert.Equal("week", body.GetProperty("gapFreq").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("expireCount").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("expireDate").ValueKind);
        Assert.Equal("Second", body.GetProperty("contentVariations")[1].GetString());
        Assert.Equal(HttpMethod.Delete, stop.Method);
        Assert.Equal("deletePostRecycling", stop.Operation);
        Assert.Equal(write.Path, stop.Path);
        Assert.Null(stop.Body);
    }

    [Fact]
    public void RetryAndPostCommentSettingsUseOnlyTheBoundInstagramAccount()
    {
        var retry = ZernioOperatingPort.Map("bound-account", "profile", new RetryPost("post"));
        var comments = ZernioOperatingPort.Map("bound-account", "profile", new SetPostCommentSettings("post", false));
        var target = JsonSerializer.SerializeToElement(retry.Body, ZernioV2Client.JsonOptions).GetProperty("platforms")[0];
        var settings = JsonSerializer.SerializeToElement(comments.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("createPostRetry", retry.Operation);
        Assert.Equal("/posts/post/retries", retry.Path);
        Assert.Equal("instagram", target.GetProperty("platform").GetString());
        Assert.Equal("bound-account", target.GetProperty("accountId").GetString());
        Assert.Equal("updatePostCommentSettings", comments.Operation);
        Assert.Equal("/posts/post/comment-settings", comments.Path);
        Assert.Equal("instagram", settings.GetProperty("platform").GetString());
        Assert.Equal("bound-account", settings.GetProperty("accountId").GetString());
        Assert.False(settings.GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public void ReelPublishesTypedOptionsAndKeepsBoundDestination()
    {
        var post = new InstagramPost("caption", InstagramPostKind.Reel,
            [new("https://media.example/reel.mp4", "video/mp4")],
            Options: new(ShareReelToFeed: false, FirstComment: "More details",
                TrialGraduation: InstagramTrialGraduation.Performance,
                CatalogAudio: new("track", 75, 20), CoverImageUrl: "https://media.example/cover.jpg",
                CoverFrameMilliseconds: 2400, AudioName: "Original track", Collaborators: ["collaborator"],
                IsPaidPartnership: true, BrandedContentSponsors: ["sponsor"],
                UserTags: [new("featured")], ProductTags: [new("123", 0.1m, 0.5m)],
                IsAiGenerated: true, CommentsEnabled: false, IsDraft: true));

        var mapped = ZernioOperatingPort.Map("bound-account", "bound-profile", new CreatePost(post));
        var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions);
        Assert.False(body.GetProperty("publishNow").GetBoolean());
        Assert.True(body.GetProperty("isDraft").GetBoolean());
        var destination = body.GetProperty("platforms")[0];
        Assert.Equal("bound-account", destination.GetProperty("accountId").GetString());
        var options = destination.GetProperty("platformOptions");
        Assert.False(options.GetProperty("shareToFeed").GetBoolean());
        Assert.False(options.GetProperty("commentsEnabled").GetBoolean());
        Assert.Equal("SS_PERFORMANCE", options.GetProperty("trialParams").GetProperty("graduationStrategy").GetString());
        Assert.Equal(75, options.GetProperty("audioConfiguration").GetProperty("audioVolume").GetInt32());
        Assert.Equal("https://media.example/cover.jpg", options.GetProperty("thumbnailUrl").GetString());
        Assert.False(options.TryGetProperty("thumbOffset", out _));
        Assert.Equal("More details", options.GetProperty("firstComment").GetString());
        Assert.Equal("Original track", options.GetProperty("audioName").GetString());
        Assert.Equal("collaborator", options.GetProperty("collaborators")[0].GetString());
        Assert.True(options.GetProperty("isPaidPartnership").GetBoolean());
        Assert.Equal("sponsor", options.GetProperty("brandedContentSponsors")[0].GetString());
        Assert.Equal("featured", options.GetProperty("userTags")[0].GetProperty("username").GetString());
        Assert.Equal(0.1m, options.GetProperty("productTags")[0].GetProperty("x").GetDecimal());
        Assert.True(options.GetProperty("isAiGenerated").GetBoolean());
    }

    [Fact]
    public void RichInstagramMessagesSeparateConversationAndRequestAddressing()
    {
        var send = new SendMessage("conversation", "", ReplyTo: "legacy-quote",
            Options: new(Cards: [new("Card", Buttons: [new(InstagramMessageButtonType.Postback, "Choose", Payload: "choice")])],
                HumanAgent: true));
        var mapped = ZernioOperatingPort.Map("account", "profile", send);
        var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("conversation", body.GetProperty("conversationId").GetString());
        Assert.False(body.TryGetProperty("accountId", out _));
        Assert.False(body.TryGetProperty("replyTo", out _));
        Assert.Equal("HUMAN_AGENT", body.GetProperty("messageTag").GetString());
        var template = body.GetProperty("template");
        Assert.Equal("generic", template.GetProperty("type").GetString());
        Assert.Equal("choice", template.GetProperty("elements")[0].GetProperty("buttons")[0].GetProperty("payload").GetString());

        var request = new ReplyToMessageRequest("person-id", "Hi");
        var requestBody = JsonSerializer.SerializeToElement(
            ZernioOperatingPort.Map("account", "profile", request).Body, ZernioV2Client.JsonOptions);
        Assert.Equal("account", requestBody.GetProperty("accountId").GetString());
        Assert.Equal("person-id", requestBody.GetProperty("platformConversationId").GetString());
        Assert.False(requestBody.TryGetProperty("conversationId", out _));
    }

    [Fact]
    public void PrivateReplySupportsQuickRepliesAndRejectsAnIncompatibleButton()
    {
        var replies = new InstagramInteractiveMessage(QuickReplies: [new("Yes", "confirm")]);
        var mapped = ZernioOperatingPort.Map("a", "p", new PrivateReply("a:post:comment", "Reply", replies));
        var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("confirm", body.GetProperty("quickReplies")[0].GetProperty("payload").GetString());
        var mixed = replies with { Buttons = [new(InstagramMessageButtonType.Postback, "No", Payload: "decline")] };
        var error = Assert.Throws<SocialProviderException>(() =>
            ZernioOperatingPort.Map("a", "p", new PrivateReply("a:post:comment", "Reply", mixed)));
        Assert.True(error.Details?.RefusedBeforeExecution == true);
    }

    [Fact]
    public void MessagingProfileDistinguishesKeepingClearingAndSettingAField()
    {
        var command = new UpdateMessagingProfileSettings(
            IceBreakers: [new("What are your hours?", "hours")], ClearMenu: true);
        var body = JsonSerializer.SerializeToElement(
            ZernioOperatingPort.Map("bound", "profile", command).Body, ZernioV2Client.JsonOptions);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("menu").ValueKind);
        Assert.Equal("default", body.GetProperty("iceBreakers")[0].GetProperty("locale").GetString());
        Assert.Equal("hours", body.GetProperty("iceBreakers")[0].GetProperty("questions")[0].GetProperty("payload").GetString());
        Assert.False(body.TryGetProperty("greeting", out _));
        var link = new InstagramMenuButton(InstagramMessageButtonType.Link, "View hours",
            "https://example.test/hours", WebviewHeight: InstagramWebviewHeight.Compact, MessengerExtensions: true,
            FallbackUrl: "https://example.test/fallback", HideWebviewShareButton: true);
        var menu = new UpdateMessagingProfileSettings(Menu: [new("default", [link], true, ["customer_chat_plugin"]), new("es_ES", [])]);
        var mappedMenu = JsonSerializer.SerializeToElement(
            ZernioOperatingPort.Map("bound", "profile", menu).Body, ZernioV2Client.JsonOptions);
        Assert.True(mappedMenu.GetProperty("menu")[0].GetProperty("composerInputDisabled").GetBoolean());
        Assert.Equal("es_ES", mappedMenu.GetProperty("menu")[1].GetProperty("locale").GetString());
        Assert.Empty(mappedMenu.GetProperty("menu")[1].GetProperty("buttons").EnumerateArray());
        Assert.Equal("customer_chat_plugin", mappedMenu.GetProperty("menu")[0].GetProperty("disabledSurfaces")[0].GetString());
        Assert.True(mappedMenu.GetProperty("menu")[0].GetProperty("buttons")[0].GetProperty("messengerExtensions").GetBoolean());
        Assert.Equal("hide", mappedMenu.GetProperty("menu")[0].GetProperty("buttons")[0].GetProperty("webviewShareButton").GetString());
        Assert.Equal("compact", mappedMenu.GetProperty("menu")[1].GetProperty("buttons")[0].GetProperty("webviewHeightRatio").GetString());
    }

    [Fact]
    public void QueuedPostUsesBoundProfileAndConvertsRecurringLimits()
    {
        var post = new InstagramPost("caption", InstagramPostKind.Feed,
            [new("https://media.example/photo.jpg", "image/jpeg")],
            Options: new(PublishingQueueId: "queue", Recycling: new(Enabled: true, Gap: 2,
                Interval: InstagramRecyclingInterval.Week, ClearMaximumCopies: true)));
        var mapped = ZernioOperatingPort.Map("bound-account", "bound-profile", new CreatePost(post));
        var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions);
        Assert.False(body.GetProperty("publishNow").GetBoolean());
        Assert.Equal("bound-profile", body.GetProperty("queuedFromProfile").GetString());
        Assert.Equal("queue", body.GetProperty("queueId").GetString());
        Assert.Equal("week", body.GetProperty("recycling").GetProperty("gapFreq").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("recycling").GetProperty("expireCount").ValueKind);
    }
}
