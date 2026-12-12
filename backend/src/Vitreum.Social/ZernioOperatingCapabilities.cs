using System.Text.Json;
namespace Vitreum.Social;
internal sealed partial class ZernioOperatingPort
{
    internal static (HttpMethod Method, string Path, string Operation, object? Body) Map(string accountId, string profileId, InstagramCommand command) => command switch
    {
        CheckAccountHealth => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/health-checks", "createAccountHealthCheck", null),
        RepairWebhookSubscription => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/webhook-subscription/repairs", "createWebhookSubscriptionRepair", null),
        UpdateAccountSettings c => (new HttpMethod("PATCH"), $"/accounts/{Escape(accountId)}", "updateAccount", c.Request),
        UpdateMessagingProfileSettings c => (new HttpMethod("PATCH"), $"/accounts/{Escape(accountId)}/messaging-profile", "updateMessagingProfile", c.Request),
        CreateMediaUploadLink => (new HttpMethod("POST"), "/media/upload-links", "createMediaUploadLink", null),
        SetPostCommentSettings c => (new HttpMethod("PATCH"), $"/posts/{Escape(c.PostId)}/comment-settings", "updatePostCommentSettings", new { platform = "instagram", accountId, enabled = c.Enabled }),
        ValidateMedia c => (new HttpMethod("POST"), $"/media/validations", "validateMedia", new { url = c.Url }),
        BeginUpload c => (new HttpMethod("POST"), $"/media/uploads", "createMediaUpload", new { filename = c.Filename, contentType = c.ContentType, size = c.Size }),
        CompleteUpload c => (new HttpMethod("POST"), $"/media/uploads/{Escape(c.UploadId)}/complete", "completeMediaUpload", null),
        PrepareMedia c => (new HttpMethod("POST"), $"/media/preparations", "createMediaPreparation", new { url = c.Url, target = c.Kind == InstagramPostKind.Story ? "instagram_story" : "instagram" }),
        ValidatePost c => (new HttpMethod("POST"), $"/posts/validations", "validatePost", PostBody(accountId, profileId, c.Post)),
        CreatePost c => (new HttpMethod("POST"), $"/posts", "createPost", PostBody(accountId, profileId, c.Post)),
        UpdatePost c => (new HttpMethod("PATCH"), $"/posts/{Escape(c.PostId)}", "updatePost", UpdateBody(accountId, profileId, c.Post)),
        DeletePost c => (new HttpMethod("DELETE"), $"/posts/{Escape(c.PostId)}", "deletePost", null),
        RetryPost c => (new HttpMethod("POST"), $"/posts/{Escape(c.PostId)}/retries", "createPostRetry", new { }),
        DeletePlatformPost c => (new HttpMethod("POST"), $"/posts/{Escape(c.PostId)}/platform-deletions", "createPostPlatformDeletion", new { platform = "instagram" }),
        SyncExternalPosts c => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/external-posts/syncs", "createExternalPostsSync", new { postId = c.PostId, url = c.Url }),
        SetConversationStatus c => (new HttpMethod("PATCH"), $"/conversations/{Escape(c.ConversationId)}", "updateConversation", new { status = c.Status }),
        MarkRead c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/reads", "createConversationRead", null),
        Typing c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/typing-indicators", "createTypingIndicator", null),
        ThreadControl c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/thread-control", "createThreadControlChange", new { action = c.Action, targetAppId = c.TargetAppId }),
        SendMessage c => (new HttpMethod("POST"), $"/messages", "sendMessage", new { accountId, conversationId = c.ConversationId, message = c.Text, attachmentUrl = c.AttachmentUrl, attachmentType = c.AttachmentType, replyTo = c.ReplyTo }),
        EditMessage c => (new HttpMethod("PATCH"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}", "updateMessage", new { text = c.Text }),
        DeleteMessage c => (new HttpMethod("DELETE"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}", "deleteMessage", null),
        React c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}/reactions", "createMessageReaction", new { emoji = c.Emoji }),
        RemoveReaction c => (new HttpMethod("DELETE"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}/reactions", "deleteMessageReaction", null),
        Comment c => (new HttpMethod("POST"), $"/comments", "createComment", new { accountId, postId = c.PostId, text = c.Text }),
        ReplyComment c => (new HttpMethod("POST"), $"/comments/{Escape(c.CommentId)}/replies", "createCommentReply", new { text = c.Text }),
        PrivateReply c => (new HttpMethod("POST"), $"/comments/{Escape(c.CommentId)}/private-replies", "createCommentPrivateReply", new { text = c.Text }),
        ModerateComment c => (new HttpMethod("PATCH"), $"/comments/{Escape(c.CommentId)}", "updateComment", new { hidden = c.Hidden, liked = c.Liked, pinned = c.Pinned, banAuthor = c.BanAuthor }),
        DeleteComment c => (new HttpMethod("DELETE"), $"/comments/{Escape(c.CommentId)}", "deleteComment", null),
        LikePost c => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/posts/{Escape(c.PostId)}/like", "likePost", null),
        UnlikePost c => (new HttpMethod("DELETE"), $"/accounts/{Escape(accountId)}/posts/{Escape(c.PostId)}/like", "unlikePost", null),
        SyncMentions c => (new HttpMethod("POST"), $"/mentions/syncs", "syncMentions", new { accountId, profileId }),
        ReplyMention c => (new HttpMethod("POST"), $"/mentions/{Escape(c.MentionId)}/replies", "createMentionReply", new { text = c.Text }),
        CreatePostWindow c => (new HttpMethod("POST"), "/metrics/post-windows", "createPostWindow", new { postId = c.PostId, accountId, url = c.Url, trackingDays = c.TrackingDays, requestedBy = c.RequestedBy }),
        DeletePostWindow c => (new HttpMethod("DELETE"), $"/metrics/post-windows/{Escape(c.WindowId)}", "deletePostWindow", null),
        MetricReport c => (new HttpMethod("POST"), $"/metrics/jobs", "createMetricReport", new { accountId, adAccountId = c.AdAccountId, fromDate = c.From, toDate = c.To, source = c.Source }),
        _ => throw new ArgumentException("Unsupported Instagram command.")
    };
    public InstagramWriteResult Execute(string accountId, string profileId, InstagramCommand command, string idempotencyKey)
    {
        var mapped = Map(accountId, profileId, command);
        if (mapped.Body is not null && command is CreatePost)
        {
            var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions).EnumerateObject().ToDictionary(x => x.Name, x => (object?)x.Value.Clone());
            body["externalId"] = idempotencyKey;
            mapped.Body = body;
        }
        try
        {
            var response = client.Send<JsonElement>(mapped.Method, mapped.Path, mapped.Operation, mapped.Body, idempotencyKey);
            var resource = ResponseResource(response);
            return new(
                ResourceId(resource),
                "succeeded",
                ProjectResponse(mapped.Operation, response),
                SocialProviderCallContext.RequestId);
        }
        catch (ZernioGatewayException e) { throw Neutral(e); }
    }
    public InstagramProviderResult Read(string accountId, string profileId, InstagramRead request, SocialPageRequest page)
    {
        page.Validate();
        var mapped = request switch
        {
            AccountCapabilities => ($"/accounts/{Escape(accountId)}/capabilities", "getAccountCapabilities"),
            AccountHealth => ("/account-health", "listAccountHealth"),
            AccountPosts => ($"/accounts/{Escape(accountId)}/posts", "listAccountPosts"),
            AccountStories => ($"/accounts/{Escape(accountId)}/stories", "listAccountStories"),
            AccountRelationship c => ($"/accounts/{Escape(accountId)}/relationships/{Escape(c.UserId)}", "getAccountRelationship"),
            AccountMention c => ($"/accounts/{Escape(accountId)}/mentions/{Escape(c.MentionId)}", "getAccountMention"),
            AccountMentions => ($"/accounts/{Escape(accountId)}/mentions", "listAccountMentions"),
            AccountProfileLookup => ($"/accounts/{Escape(accountId)}/profile-lookups", "getProfileLookup"),
            MessagingProfile => ($"/accounts/{Escape(accountId)}/messaging-profile", "getMessagingProfile"),
            WebhookSubscription => ($"/accounts/{Escape(accountId)}/webhook-subscription", "getWebhookSubscription"),
            MediaUploadLink c => ($"/media/upload-links/{Escape(c.UploadLinkId)}", "getMediaUploadLink"),
            PublishingLimits => ($"/accounts/{Escape(accountId)}/publishing-limits", "getPublishingLimits"),
            DailyUsage c => ($"/accounts/{Escape(accountId)}/daily-post-usage", "getAccountDailyPostUsage"),
            Post c => ($"/posts/{Escape(c.PostId)}", "getPost"),
            Posts c => ($"/posts", "listPosts"),
            ExternalPosts c => ($"/accounts/{Escape(accountId)}/external-posts", "listExternalPosts"),
            Conversations c => ($"/conversations", "listConversations"),
            FindConversations c => ($"/conversations/search" + "?participant=" + Escape(c.Search), "searchConversations"),
            Conversation c => ($"/conversations/{Escape(c.ConversationId)}", "getConversation"),
            Messages c => ($"/conversations/{Escape(c.ConversationId)}/messages", "listConversationMessages"),
            FindMessages c => ($"/messages/search" + "?query=" + Escape(c.Search), "searchMessages"),
            Attachment c => ($"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}/attachments/{Escape(c.Index)}", "getMessageAttachment"),
            CommentedPosts c => ($"/comments/posts", "listCommentedPosts"),
            Comments c => ($"/comments?postId=" + Escape(c.PostId), "listPostComments"),
            Mentions c => ($"/mentions", "listMentions"),
            MetricCatalog c => ($"/metrics/catalog", "getMetricsCatalog"),
            AccountMetrics c => ($"/metrics/accounts", "getAccountMetrics"),
            PostMetrics c => ($"/metrics/posts", "getPostMetrics"),
            Insights c => ($"/metrics/insights", "getInsightsMetrics"),
            InboxMetrics c => ($"/metrics/inbox", "getInboxMetrics"),
            PostWindow c => ($"/metrics/post-windows/{Escape(c.WindowId)}", "getPostWindow"),
            PostWindows => ("/metrics/post-windows", "listPostWindows"),
            Job c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
            _ => throw new ArgumentException("Unsupported Instagram read.")
        };
        var query = new Dictionary<string, string?> { ["accountId"] = accountId, ["platform"] = "instagram", ["limit"] = page.Size.ToString(System.Globalization.CultureInfo.InvariantCulture), ["cursor"] = page.Cursor };
        if (request is AccountHealth health) { query["profileId"] = profileId; query["status"] = health.Status; query["include"] = health.IncludeSummary ? "summary" : null; }
        if (request is AccountStories stories) { query["type"] = stories.Type; query["includeExpired"] = stories.IncludeExpired ? "true" : null; }
        if (request is AccountRelationship relationship) query["refresh"] = relationship.Refresh ? "true" : null;
        if (request is AccountMention mention) query["kind"] = mention.Kind;
        if (request is AccountMentions mentions) query["type"] = mentions.Type;
        if (request is AccountProfileLookup lookup) query["username"] = lookup.Username;
        if (request is AccountMetrics a) { query["fromDate"] = a.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); query["toDate"] = a.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        if (request is PostMetrics p) { query["postId"] = p.PostId; query["fromDate"] = p.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); query["toDate"] = p.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        if (request is Insights i) { query["fromDate"] = i.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); query["toDate"] = i.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        if (request is InboxMetrics inbox) { query["fromDate"] = inbox.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); query["toDate"] = inbox.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        if (request is PostWindows windows) query["status"] = windows.Status;
        if (request is FindMessages search) { query["fromDate"] = search.From.ToString("O"); query["toDate"] = search.To?.ToString("O"); }
        var allowed = ZernioReadParameters.For(mapped.Item2);
        var suffix = string.Join("&", query.Where(x => x.Value is not null && allowed.Contains(x.Key)).Select(x => Escape(x.Key) + "=" + Escape(x.Value!)));
        var path = mapped.Item1 + (suffix.Length == 0 ? "" : (mapped.Item1.Contains('?') ? "&" : "?") + suffix);
        try
        {
            var response = client.Send<JsonElement>(HttpMethod.Get, path, mapped.Item2);
            return ProjectResponse(mapped.Item2, response);
        }
        catch (ZernioGatewayException e) { throw Neutral(e); }
    }
    private static InstagramProviderResult ProjectResponse(string operationId, JsonElement response)
    {
        var resource = ResponseResource(response);
        return new(
            operationId,
            InstagramProviderResponseRegistry.DeserializeResponse(operationId, response),
            ResourceId(resource),
            Read(resource, "externalId"));
    }

    private static JsonElement ResponseResource(JsonElement response) =>
        response.ValueKind == JsonValueKind.Object &&
        response.TryGetProperty("data", out var data) &&
        data.ValueKind == JsonValueKind.Object
            ? data
            : response;

    private static string? ResourceId(JsonElement value) =>
        Read(value, "id") ?? Read(value, "jobId") ?? Read(value, "uploadId") ?? Read(value, "windowId");

    private static Dictionary<string, JsonElement> UpdateBody(string accountId, string profileId, InstagramPost post) => JsonSerializer.SerializeToElement(PostBody(accountId,profileId,post),ZernioV2Client.JsonOptions)
        .EnumerateObject().Where(x => x.Name != "profileId").ToDictionary(x => x.Name,x => x.Value.Clone());
    private static string Escape(object value) => Uri.EscapeDataString(value.ToString()!);
    private static SocialProviderException Neutral(ZernioGatewayException e) => new(e.Code, new(e.Code, e.ProviderRequestId, e.RetryAfter));
    private static object PostBody(string accountId, string profileId, InstagramPost post) => new
    {
        profileId, content = post.Text, publishNow = post.ScheduledFor is null, scheduledFor = post.ScheduledFor,
        platforms = new[] { new { platform = "instagram", accountId, platformOptions = post.Kind == InstagramPostKind.Story ? new { contentType = "story" } : null } },
        mediaItems = post.Media.Select(x => new { url = x.Url, type = x.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? "video" : "image", mimeType = x.ContentType })
    };
}
