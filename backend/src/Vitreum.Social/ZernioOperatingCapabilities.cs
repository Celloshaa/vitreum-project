using System.Text.Json;
namespace Vitreum.Social;
internal sealed partial class ZernioOperatingPort
{
    internal static (HttpMethod Method, string Path, string Operation, object? Body) Map(string accountId, string profileId, InstagramCommand command) => command switch
    {
        // Zernio: createConnectionInvite — POST /connections/invites.
        // Use: Single-use official Instagram connection/reconnect link for the tenant profile; 1–30 days, Facebook Login needs a linked Page.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createConnectionInvite
        CreateConnectionInvitation c => (HttpMethod.Post, "/connections/invites", "createConnectionInvite",
            new { profileId, platform = "instagram", accountId = c.Reconnect ? accountId : null,
                loginMethod = c.Login == InstagramConnectionLogin.Facebook ? "facebook_login" : "instagram_login", c.ExpiresInDays }),
        // Zernio: deleteConnectionInvite — DELETE /connections/invites/{inviteId}.
        // Use: Revoke a verified tenant-owned pending link; used invitations are refused by Zernio with 409 invalid_resource_state.
        // Ref: https://zernio.com/openapi-v2.json — operationId=deleteConnectionInvite
        RevokeConnectionInvitation c => (HttpMethod.Delete, $"/connections/invites/{Escape(c.InvitationId)}", "deleteConnectionInvite", null),
        RepairWebhookSubscription => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/webhook-subscription/repairs", "createWebhookSubscriptionRepair", null),
        // Zernio: updateAccount — PATCH /accounts/{accountId}.
        // Use: Updates this bound account's display-name/username overrides, not its Instagram profile; send at least one 1–255 character field.
        // Ref: https://zernio.com/openapi-v2.json — operationId=updateAccount
        UpdateAccountSettings c => (HttpMethod.Patch, $"/accounts/{Escape(accountId)}", "updateAccount",
            new { c.DisplayName, c.Username }),
        UpdateMessagingProfileSettings c => (HttpMethod.Patch, $"/accounts/{Escape(accountId)}/messaging-profile",
            "updateMessagingProfile", MessagingProfileBody(c)),
        // Zernio: createMediaUploadLink — POST /media/upload-links.
        // Use: Creates a scoped owner upload link; its receipt binds subsequent reads to this tenant/account.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createMediaUploadLink
        CreateMediaUploadLink => (new HttpMethod("POST"), "/media/upload-links", "createMediaUploadLink", null),
        SetPostCommentSettings c => (new HttpMethod("PATCH"), $"/posts/{Escape(c.PostId)}/comment-settings", "updatePostCommentSettings", new { platform = "instagram", accountId, enabled = c.Enabled }),
        // Zernio: createMediaUpload — POST /media/uploads.
        // Use: Starts a direct media transfer; retain the provider-confirmed HTTPS ticket and expiry for idempotent retry.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createMediaUpload
        BeginUpload c => (new HttpMethod("POST"), $"/media/uploads", "createMediaUpload", new { filename = c.Filename, contentType = c.ContentType, size = c.Size }),
        // Zernio: completeMediaUpload — POST /media/uploads/{uploadId}/complete.
        // Use: Confirms an upload created by this bound account; require the matching provider ID and media URL.
        // Ref: https://zernio.com/openapi-v2.json — operationId=completeMediaUpload
        CompleteUpload c => (new HttpMethod("POST"), $"/media/uploads/{Escape(c.UploadId)}/complete", "completeMediaUpload", null),
        PrepareMedia c => (new HttpMethod("POST"), $"/media/preparations", "createMediaPreparation", new { url = c.Url, target = c.Kind == InstagramPostKind.Story ? "instagram_story" : "instagram" }),
        CreatePost c => (new HttpMethod("POST"), $"/posts", "createPost", PostBody(accountId, profileId, c.Post)),
        // Zernio: createBusinessPartner — POST /accounts/{accountId}/business-partners. Shares the linked Facebook Page with a Meta portfolio.
        // Use: explicit bound Instagram business delegation. Requires Facebook Login, business-owned Page and business_management/admin permission.
        // An existing share is unchanged; changing tasks requires removing that share first. Instagram itself has no direct sharing API.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createBusinessPartner
        ShareBusinessPartner c => (HttpMethod.Post, $"/accounts/{Escape(accountId)}/business-partners", "createBusinessPartner", new { c.BusinessId, c.Tasks }),
        UpdatePost c => (HttpMethod.Patch, $"/posts/{Escape(c.PostId)}", "updatePost", UpdateBody(accountId, profileId, c)),
        ReviewPost c => (HttpMethod.Post, $"/posts/{Escape(c.PostId)}/reviews", "createPostReview",
            new { decision = c.Approve ? "approve" : "reject", comment = c.Comment }),
        HidePostFromPublishingHistory c => (HttpMethod.Post, $"/posts/{Escape(c.PostId)}/hide", "hidePost", null),
        SetPostRecycling c => (HttpMethod.Patch, $"/posts/{Escape(c.PostId)}/recycling", "updatePostRecycling", RecyclingBody(c.Settings)),
        StopPostRecycling c => (HttpMethod.Delete, $"/posts/{Escape(c.PostId)}/recycling", "deletePostRecycling", null),
        CreatePublishingQueueCommand c => (HttpMethod.Post, QueuePath(profileId), "createQueue", new
        {
            c.Settings.Name, timezone = c.Settings.TimeZone, slots = c.Settings.Slots.Select(QueueSlot),
            c.Settings.Description, c.Settings.Active
        }),
        UpdatePublishingQueueCommand c => (HttpMethod.Patch, QueuePath(profileId, c.QueueId), "updateQueue", QueuePatch(c.Changes)),
        DeletePublishingQueueCommand c => (HttpMethod.Delete, QueuePath(profileId, c.QueueId), "deleteQueue", null),
        DeleteAllPublishingQueues => (HttpMethod.Delete, QueuePath(profileId), "deleteQueues", null),
        RescheduleQueuedPosts c => (HttpMethod.Post, "/post-jobs", "createPostJob", new { type = "queue_reshuffle", profileId, c.QueueId }),
        RespondToCollaborationInvite c => (HttpMethod.Post, $"/accounts/{Escape(accountId)}/collaboration-invites/{Escape(c.MediaId)}/responses",
            "createCollaborationInviteResponse", new { action = c.Accept ? "accept" : "decline" }),
        DeletePost c => (new HttpMethod("DELETE"), $"/posts/{Escape(c.PostId)}", "deletePost", null),
        RetryPost c => (new HttpMethod("POST"), $"/posts/{Escape(c.PostId)}/retries", "createPostRetry", new { platforms = new[] { new { platform = "instagram", accountId } } }),
        DeletePlatformPost c => (new HttpMethod("POST"), $"/posts/{Escape(c.PostId)}/platform-deletions", "createPostPlatformDeletion", new { platform = "instagram" }),
        SyncExternalPosts c => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/external-posts/syncs", "createExternalPostsSync", new { postId = c.PostId, url = c.Url }),
        SetConversationStatus c => (new HttpMethod("PATCH"), $"/conversations/{Escape(c.ConversationId)}", "updateConversation", new { status = c.Status }),
        // Zernio: deleteConversation — DELETE /conversations/{conversationId}.
        // Use: Removes only the provider inbox copy after ownership checks; preserve its confirmed deletion count on replay.
        // Ref: https://zernio.com/openapi-v2.json — operationId=deleteConversation
        DeleteInboxCopy c => (HttpMethod.Delete, $"/conversations/{Escape(c.ConversationId)}", "deleteConversation", null),
        MarkRead c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/reads", "createConversationRead", null),
        // Zernio: createTypingIndicator — POST /conversations/{conversationId}/typing-indicators.
        // Use: Sends typing for the owned Instagram conversation; best-effort sent=false remains a valid provider result.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createTypingIndicator
        Typing c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/typing-indicators", "createTypingIndicator", null),
        // Zernio: createThreadControlChange — POST /conversations/{conversationId}/thread-control.
        // Use: Routes the owned thread; pass requires a Meta app ID, take/request require Facebook Login; ai_agent is WhatsApp-only.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createThreadControlChange
        ThreadControl c => (HttpMethod.Post, $"/conversations/{Escape(c.ConversationId)}/thread-control", "createThreadControlChange", ThreadControlBody(c)),
        SendMessage c => (HttpMethod.Post, "/messages", "sendMessage",
            MessageBody(c.ConversationId, null, null, c.Text, c.AttachmentUrl, c.AttachmentType, c.Options)),
        ReplyToMessageRequest c => (HttpMethod.Post, "/messages", "sendMessage",
            MessageBody(null, accountId, c.PlatformConversationId, c.Text, c.AttachmentUrl, c.AttachmentType, c.Options)),
        EditMessage c => (new HttpMethod("PATCH"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}", "updateMessage", new { text = c.Text }),
        DeleteMessage c => (new HttpMethod("DELETE"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}", "deleteMessage", null),
        React c => (new HttpMethod("POST"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}/reactions", "createMessageReaction", new { emoji = c.Emoji }),
        RemoveReaction c => (new HttpMethod("DELETE"), $"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}/reactions", "deleteMessageReaction", null),
        Comment c => (new HttpMethod("POST"), $"/comments", "createComment", new { accountId, postId = c.PostId, text = c.Text }),
        ReplyComment c => (new HttpMethod("POST"), $"/comments/{Escape(c.CommentId)}/replies", "createCommentReply", new { text = c.Text }),
        PrivateReply c => (HttpMethod.Post, $"/comments/{Escape(c.CommentId)}/private-replies", "createCommentPrivateReply", PrivateReplyBody(c)),
        ModerateComment c => (new HttpMethod("PATCH"), $"/comments/{Escape(c.CommentId)}", "updateComment", new { hidden = c.Hidden, liked = c.Liked, pinned = c.Pinned, banAuthor = c.BanAuthor }),
        DeleteComment c => (new HttpMethod("DELETE"), $"/comments/{Escape(c.CommentId)}", "deleteComment", null),
        LikePost c => (new HttpMethod("POST"), $"/accounts/{Escape(accountId)}/posts/{Escape(c.PostId)}/like", "likePost", null),
        UnlikePost c => (new HttpMethod("DELETE"), $"/accounts/{Escape(accountId)}/posts/{Escape(c.PostId)}/like", "unlikePost", null),
        SyncMentions => (HttpMethod.Post, "/mentions/syncs", "syncMentions", new { accountId }),
        // Zernio: createMediaMentionReply — POST /mentions/replies. Reply using Instagram media/comment IDs, including old/webhook-only mentions.
        // Use: inject the bound mentioned account; Inbox access required (legacy plans need Inbox add-on); story mentions unsupported.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createMediaMentionReply
        ReplyMediaMention c => (HttpMethod.Post, "/mentions/replies", "createMediaMentionReply", new { accountId, c.MediaId, c.CommentId, c.Text }),
        ReplyMention c => (new HttpMethod("POST"), $"/mentions/{Escape(c.MentionId)}/replies", "createMentionReply", new { text = c.Text }),
        CreatePostWindow c => (HttpMethod.Post, "/metrics/post-windows", "createPostWindow",
            new { postId = c.PostId, accountId = c.Url is not null ? accountId : null, url = c.Url, trackingDays = c.TrackingDays, requestedBy = c.RequestedBy }),
        DeletePostWindow c => (new HttpMethod("DELETE"), $"/metrics/post-windows/{Escape(c.WindowId)}", "deletePostWindow", null),
        // Zernio: activateAutomation — POST /automations/{automationId}/activate.
        // Use: Activate a bound automation; explicit keyword-comment rewind may process up to 168 prior hours and returns a job. Cross-account automation is refused.
        // Ref: https://zernio.com/openapi-v2.json — operationId=activateAutomation
        ActivateCommentAutomation c => (HttpMethod.Post, $"/automations/{Escape(c.AutomationId)}/activate", "activateAutomation", new { c.Rewind }),
        // Zernio: startAutomationManualRun — POST /automations/{automationId}/manual-runs.
        // Use: Explicitly test an owned workflow with real messages; one account-owned conversation/contact, runnable graph and provider run allowance required.
        // Ref: https://zernio.com/openapi-v2.json — operationId=startAutomationManualRun
        StartAutomationManualRun c => (HttpMethod.Post, $"/automations/{Escape(c.AutomationId)}/manual-runs", "startAutomationManualRun",
            new { c.ConversationId, c.ContactId, c.Text }),
        // Zernio: createAutomationEnrollment — POST /automations/{automationId}/enrollments.
        // Use: Enroll contacts on the bound sequence account; inbox access, runnable sequence and provider allowance required. Returns an asynchronous job.
        // Ref: https://zernio.com/openapi-v2.json — operationId=createAutomationEnrollment
        EnrollAutomationContacts c => (HttpMethod.Post, $"/automations/{Escape(c.AutomationId)}/enrollments", "createAutomationEnrollment", new { c.ContactIds, c.ChannelIds }),
        // Zernio: deleteAutomationEnrollment — DELETE /automations/{automationId}/enrollments/{contactId}.
        // Use: Stop future sequence messages for a contact in the bound account; provider returns 404 if not enrolled and 409 for other kinds.
        // Ref: https://zernio.com/openapi-v2.json — operationId=deleteAutomationEnrollment
        RemoveAutomationEnrollment c => (HttpMethod.Delete, $"/automations/{Escape(c.AutomationId)}/enrollments/{Escape(c.ContactId)}", "deleteAutomationEnrollment", null),
        // Zernio: takeOverAutomation — POST /automations/{automationId}/take-over.
        // Use: Recover an owned Instagram automation after its provider owner left; workspace owner/admin credential required, comment/ad-rule kinds excluded.
        // Ref: https://zernio.com/openapi-v2.json — operationId=takeOverAutomation
        TakeOverAutomation c => (HttpMethod.Post, $"/automations/{Escape(c.AutomationId)}/take-over", "takeOverAutomation", null),
        // Zernio: pauseAutomation — POST /automations/{automationId}/pause.
        // Use: Pause a bound Instagram automation after verifying its account/profile scope.
        // Ref: https://zernio.com/openapi-v2.json — operationId=pauseAutomation
        PauseCommentAutomation c => (HttpMethod.Post, $"/automations/{Escape(c.AutomationId)}/pause", "pauseAutomation", null),
        // Zernio: deleteAutomation — DELETE /automations/{automationId}.
        // Use: Delete a bound Instagram automation after verifying its account/profile scope.
        // Ref: https://zernio.com/openapi-v2.json — operationId=deleteAutomation
        DeleteCommentAutomation c => (HttpMethod.Delete, $"/automations/{Escape(c.AutomationId)}", "deleteAutomation", null),
        // Zernio: duplicateAutomation — POST /automations/{automationId}/duplicate.
        // Use: Copy a bound Instagram automation; the provider leaves the copy paused.
        // Ref: https://zernio.com/openapi-v2.json — operationId=duplicateAutomation
        DuplicateCommentAutomation c => (HttpMethod.Post, $"/automations/{Escape(c.AutomationId)}/duplicate", "duplicateAutomation",
            new InstagramProviderDuplicateAutomationRequest { Name = c.Name }),
        CreateKeywordCommentAutomation c => (HttpMethod.Post, "/automations", "createAutomation",
            KeywordCommentAutomationBody(accountId, profileId, c)),
        MetricReport c => (new HttpMethod("POST"), $"/metrics/jobs", "createMetricReport", new { accountId, adAccountId = c.AdAccountId, fromDate = c.From, toDate = c.To, source = c.Source }),
        _ => throw new ArgumentException("Unsupported Instagram command.")
    };
    public InstagramWriteResult Execute(string accountId, string profileId, InstagramCommand command, string idempotencyKey)
    {
        try
        {
            return ExecuteMapped(accountId, profileId, command, idempotencyKey);
        }
        catch (ZernioGatewayException e) when (command is RepairWebhookSubscription && e.ProviderCode == "feature_not_available")
        {
            throw Refused("instagram_webhook_subscription_unavailable");
        }
        catch (ZernioGatewayException e) { throw Neutral(e); }
    }

    private InstagramWriteResult ExecuteMapped(string accountId, string profileId, InstagramCommand command, string idempotencyKey)
    {
        if (command is CreateConnectionInvitation createInvite && (string.IsNullOrWhiteSpace(profileId) ||
            !Enum.IsDefined(createInvite.Login) || createInvite.ExpiresInDays is < 1 or > 30))
            throw Refused("instagram_invitation_invalid");
        if (command is RevokeConnectionInvitation revoke)
        {
            var invite = Read(accountId, profileId, new ConnectionInvitation(revoke.InvitationId), new())
                .RequirePayload<InstagramProviderConnectInvite>();
            if (invite.Status.Value != "pending") throw Refused("instagram_invitation_not_pending");
        }
        if (command is UpdateAccountSettings settings &&
            ((settings.DisplayName is null && settings.Username is null) ||
             settings.DisplayName is { } display && (string.IsNullOrWhiteSpace(display) || display.Length > 255) ||
             settings.Username is { } username && (string.IsNullOrWhiteSpace(username) || username.Length > 255)))
            throw Refused("instagram_account_settings_invalid");
        var commentId = command switch
        {
            ReplyComment reply => reply.CommentId,
            PrivateReply reply => reply.CommentId,
            ModerateComment moderation => moderation.CommentId,
            DeleteComment deletion => deletion.CommentId,
            _ => null
        };
        if (commentId is not null && !BelongsToInstagramAccount(commentId, accountId))
            throw Refused("instagram_comment_not_found");

        var thread = command switch
        {
            StartAutomationManualRun manual => manual.ConversationId,
            SendMessage send => send.ConversationId,
            DeleteInboxCopy delete => delete.ConversationId,
            SetConversationStatus status => status.ConversationId,
            MarkRead read => read.ConversationId,
            Typing typing => typing.ConversationId,
            ThreadControl control => control.ConversationId,
            EditMessage edit => edit.ConversationId,
            DeleteMessage delete => delete.ConversationId,
            React react => react.ConversationId,
            RemoveReaction reaction => reaction.ConversationId,
            _ => null
        };
        if (thread is not null)
        {
            var conversation = client.Send<JsonElement>(HttpMethod.Get,
                $"/conversations/{Escape(thread)}", "getConversation");
            var ownedId = OwnedConversationId(conversation, accountId);
            command = command switch
            {
                StartAutomationManualRun manual => manual with { ConversationId = ownedId },
                SendMessage send => send with { ConversationId = ownedId },
                DeleteInboxCopy delete => delete with { ConversationId = ownedId },
                MarkRead read => read with { ConversationId = ownedId },
                SetConversationStatus status => status with { ConversationId = ownedId },
                Typing typing => typing with { ConversationId = ownedId },
                ThreadControl control => control with { ConversationId = ownedId },
                React reaction => reaction with { ConversationId = ownedId },
                RemoveReaction reaction => reaction with { ConversationId = ownedId },
                _ => command
            };
        }
        var automationId = command switch
        {
            StartAutomationManualRun manual => manual.AutomationId,
            EnrollAutomationContacts enrolling => enrolling.AutomationId,
            RemoveAutomationEnrollment enrollment => enrollment.AutomationId,
            TakeOverAutomation takeover => takeover.AutomationId,
            ActivateCommentAutomation activate => activate.AutomationId,
            PauseCommentAutomation pause => pause.AutomationId,
            DeleteCommentAutomation delete => delete.AutomationId,
            DuplicateCommentAutomation duplicate => duplicate.AutomationId,
            _ => null
        };
        if (automationId is not null)
        {
            if (command is DuplicateCommentAutomation { Name.Length: < 1 or > 200 })
                throw Refused("instagram_automation_invalid_name");
            var automation = RequireOwnedInstagramAutomation(automationId, accountId, profileId);
            if (command is StartAutomationManualRun manualRun &&
                (automation.Kind.Value != "workflow" ||
                 (string.IsNullOrWhiteSpace(manualRun.ConversationId) == string.IsNullOrWhiteSpace(manualRun.ContactId)) ||
                 manualRun.Text?.Length > 4096))
                throw Refused("instagram_automation_invalid_manual_run");
            if (command is EnrollAutomationContacts enroll &&
                (automation.Kind.Value != "sequence" || enroll.ContactIds.Count is < 1 or > 5000 ||
                 enroll.ContactIds.Any(string.IsNullOrWhiteSpace) || enroll.ChannelIds?.Count > 5000 ||
                 enroll.ChannelIds?.Any(string.IsNullOrWhiteSpace) == true))
                throw Refused("instagram_automation_invalid_enrollment");
            if (command is RemoveAutomationEnrollment enrollment &&
                (automation.Kind.Value != "sequence" || string.IsNullOrWhiteSpace(enrollment.ContactId)))
                throw Refused("instagram_automation_invalid_enrollment");
            if (command is TakeOverAutomation && automation.Kind.Value == "comment")
                throw Refused("instagram_automation_takeover_unsupported");
            if (command is ActivateCommentAutomation { Rewind: { } rewind } &&
                (rewind.WindowHours is < 1 or > 168 || rewind.Enabled &&
                    (automation.Kind.Value != "comment" || automation.ExtensionData is not { } fields ||
                     !fields.TryGetValue("trigger", out var trigger) || Read(trigger, "type") != "comment.keyword")))
                throw Refused("instagram_automation_invalid_rewind");
        }

        var ownedPost = command switch
        {
            UpdatePost update => update.PostId,
            DeletePost delete => delete.PostId,
            RetryPost retry => retry.PostId,
            DeletePlatformPost delete => delete.PostId,
            ReviewPost review => review.PostId,
            HidePostFromPublishingHistory hide => hide.PostId,
            SetPostCommentSettings comments => comments.PostId,
            SetPostRecycling recycling => recycling.PostId,
            StopPostRecycling recycling => recycling.PostId,
            _ => null
        };
        if (ownedPost is not null)
        {
            var post = client.Send<JsonElement>(HttpMethod.Get, $"/posts/{Escape(ownedPost)}", "getPost");
            RequireOwnedPost(post, accountId);
            if (command is UpdatePost)
            {
                var existing = ResponseResource(post);
                if (Read(existing, "id") != ownedPost)
                    throw Refused("instagram_post_not_found");
                var correlationOnly = command is UpdatePost { Post: null, Changes: { } patch } &&
                    patch == new InstagramPostChanges(ExternalReference: patch.ExternalReference,
                        ClearExternalReference: patch.ClearExternalReference) &&
                    (patch.ExternalReference is not null || patch.ClearExternalReference);
                if (!correlationOnly && Read(existing, "status") is not ("draft" or "scheduled" or "failed" or "partial" or "cancelled"))
                    throw Refused("instagram_post_not_editable");
            }
        }
        if (command is CreateKeywordCommentAutomation create)
        {
            if (string.IsNullOrWhiteSpace(profileId))
                throw Refused("instagram_automation_invalid_query");
            var post = client.Send<JsonElement>(HttpMethod.Get, $"/posts/{Escape(create.PostId)}", "getPost");
            RequireOwnedPost(post, accountId);
            var item = ResponseResource(post);
            if (Read(item, "id") != create.PostId ||
                Read(item.GetProperty("platforms")[0], "status") != "published" ||
                Read(item.GetProperty("platforms")[0], "platformPostId") is not { Length: > 0 } platformPostId)
                throw Refused("instagram_post_not_found");
            command = create with { PostId = platformPostId };
        }
        if (command is ShareBusinessPartner share &&
            (!ValidMetaIdentifier(share.BusinessId) || share.Tasks is { Count: 0 } ||
             share.Tasks?.Any(task => !InstagramPageTasks.Contains(task)) == true))
            throw Refused("instagram_business_share_invalid");
        if (command is ReplyMediaMention mediaMention &&
            (string.IsNullOrWhiteSpace(mediaMention.MediaId) || mediaMention.MediaId.Length > 255 ||
             mediaMention.CommentId is { } mentionCommentId && (string.IsNullOrWhiteSpace(mentionCommentId) || mentionCommentId.Length > 255) ||
             string.IsNullOrWhiteSpace(mediaMention.Text) || mediaMention.Text.Length > 2200))
            throw Refused("instagram_mention_invalid_reply");
        if (command is ReplyMention mention)
        {
            if (string.IsNullOrWhiteSpace(mention.Text) || mention.Text.Length > 2200)
                throw Refused("instagram_mention_invalid_reply");
            var mentions = Read(accountId, profileId, new Mentions(mention.OldestFirst), new(mention.Cursor, mention.Limit))
                .RequirePayload<InstagramProviderListMentionsResponse>();
            if (!mentions.Data.Any(item => item.Id == mention.MentionId && item.Type?.Value is "comment" or "caption"))
                throw Refused("instagram_mention_not_found");
        }

        if (command is RepairWebhookSubscription repair)
            Read(accountId, profileId, new WebhookSubscription(repair.ExpectedPlatformUserId), new());
        if (command is DeletePostWindow deleteWindow)
            Read(accountId, profileId, new PostWindow(deleteWindow.WindowId), new());
        if (command is CreatePostWindow createWindow)
        {
            if ((createWindow.PostId is null) == (createWindow.Url is null) || createWindow.TrackingDays is < 1 or > 90)
                throw Refused("instagram_tracking_window_invalid");
            if (createWindow.PostId is { } trackingPostId)
            {
                var lookup = createWindow.NativeId ? new PostMetrics(PlatformPostId: trackingPostId) : new PostMetrics(PostId: trackingPostId);
                InstagramProviderGetPostMetricsResponse evidence;
                try
                {
                    evidence = Read(accountId, profileId, lookup, new()).RequirePayload<InstagramProviderGetPostMetricsResponse>();
                }
                catch (SocialProviderException error) when (error.Code == "instagram_post_metric_scope_mismatch")
                {
                    throw Refused("instagram_tracking_post_not_found");
                }
                if (!evidence.Data.Any(row => row.Option1 is { IsOwner: true } candidate &&
                    (createWindow.NativeId ? candidate.PlatformPostId == trackingPostId : candidate.ExternalPostId == trackingPostId)))
                    throw Refused("instagram_tracking_post_not_found");
            }
        }
        var mapped = Map(accountId, profileId, command);
        if (mapped.Body is not null && command is CreatePost)
        {
            var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions).EnumerateObject().ToDictionary(x => x.Name, x => (object?)x.Value.Clone());
            if (!body.ContainsKey("externalId")) body["externalId"] = idempotencyKey;
            mapped.Body = body;
        }
        var response = client.Send<JsonElement>(mapped.Method, mapped.Path, mapped.Operation, mapped.Body, idempotencyKey);
        var result = ResponseResource(response);
        var projection = ProjectResponse(mapped.Operation, response);
        if (command is ActivateCommentAutomation activationReceipt)
        {
            var activated = projection.RequirePayload<InstagramProviderActivatedAutomation>();
            if (activated.Id != activationReceipt.AutomationId || activated.Status != "active" ||
                activationReceipt.Rewind?.Enabled == true && string.IsNullOrWhiteSpace(activated.Rewind?.JobId))
                throw new SocialProviderException("instagram_automation_activation_unconfirmed");
            return new(activated.Rewind?.JobId ?? activated.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is StartAutomationManualRun manualReceipt)
        {
            var run = projection.RequirePayload<InstagramProviderStartAutomationManualRunResponse>();
            if (run.AutomationId != manualReceipt.AutomationId || string.IsNullOrWhiteSpace(run.RunId))
                throw new SocialProviderException("instagram_automation_manual_run_unconfirmed");
            return new(run.RunId, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is EnrollAutomationContacts)
        {
            var job = projection.RequirePayload<InstagramProviderSequenceEnrollmentJob>();
            if (string.IsNullOrWhiteSpace(job.Id) || job.Type != "sequence_enrollment")
                throw new SocialProviderException("instagram_automation_enrollment_unconfirmed");
            return new(job.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is RemoveAutomationEnrollment removedEnrollment)
        {
            var removed = projection.RequirePayload<InstagramProviderDeletedResource>();
            if (removed.Id != removedEnrollment.ContactId || !removed.Deleted)
                throw new SocialProviderException("instagram_automation_enrollment_unconfirmed");
        }
        if (command is TakeOverAutomation takeoverReceipt)
        {
            var recovered = projection.RequirePayload<InstagramProviderTakeOverAutomationResponse>();
            if (recovered.Id != takeoverReceipt.AutomationId || string.IsNullOrWhiteSpace(recovered.UserId))
                throw new SocialProviderException("instagram_automation_takeover_unconfirmed");
        }
        if (command is CreateConnectionInvitation createdInvite)
        {
            var invite = projection.RequirePayload<InstagramProviderConnectInvite>();
            RequireInvitation(invite, profileId);
            if (invite.AccountId != (createdInvite.Reconnect ? accountId : null) ||
                invite.LoginMethod != (createdInvite.Login == InstagramConnectionLogin.Facebook ? "facebook_login" : "instagram_login"))
                throw Refused("instagram_invitation_scope_mismatch");
            return new(invite.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is RevokeConnectionInvitation revoked)
            return new(revoked.InvitationId, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        if (command is UpdateAccountSettings)
        {
            var account = projection.RequirePayload<InstagramProviderAccount>();
            if (account.Id != accountId || account.ProfileId != profileId || account.Platform != "instagram")
                throw Refused("instagram_account_scope_mismatch");
            return new(account.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is BeginUpload)
        {
            var upload = projection.RequirePayload<InstagramProviderMediaUpload>();
            if (string.IsNullOrWhiteSpace(upload.Id) || !HttpsAddress(upload.UploadUrl) || !HttpsAddress(upload.Url) ||
                upload.ExpiresIn is <= 0 or > 86_400)
                throw new SocialProviderException("instagram_media_upload_unconfirmed");
            return new(upload.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId,
                Media: new(upload.Url, upload.UploadUrl, DateTimeOffset.UtcNow.AddSeconds((double)upload.ExpiresIn)));
        }
        if (command is CompleteUpload complete)
        {
            var upload = projection.RequirePayload<InstagramProviderCompletedMediaUpload>();
            if (upload.Id != complete.UploadId || !HttpsAddress(upload.Url) || string.IsNullOrWhiteSpace(upload.Status))
                throw new SocialProviderException("instagram_media_upload_unconfirmed");
            return new(upload.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId, Media: new(upload.Url, Status: upload.Status));
        }
        if (command is Typing typingRequest)
        {
            var typing = projection.RequirePayload<InstagramProviderTypingIndicator>();
            if (typing.ConversationId != typingRequest.ConversationId)
                throw new SocialProviderException("instagram_thread_change_unconfirmed");
            return new(typing.ConversationId, "succeeded", RequestId: SocialProviderCallContext.RequestId, Inbox: new(TypingSent: typing.Sent));
        }
        if (command is ThreadControl controlRequest)
        {
            var control = projection.RequirePayload<InstagramProviderThreadControlChange>();
            if (control.ConversationId != controlRequest.ConversationId || string.IsNullOrWhiteSpace(control.Control.Owner.Value))
                throw new SocialProviderException("instagram_thread_change_unconfirmed");
            return new(control.ConversationId, "succeeded", RequestId: SocialProviderCallContext.RequestId,
                Inbox: new(ThreadOwner: control.Control.Owner.Value, ThreadOwnerAppId: control.Control.OwnerAppId));
        }
        if (command is DeleteInboxCopy deleteCopy)
        {
            var removed = projection.RequirePayload<InstagramProviderDeletedConversation>();
            if (!removed.Deleted || removed.Id != deleteCopy.ConversationId)
                throw new SocialProviderException("instagram_conversation_removal_unconfirmed");
            return new(removed.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId,
                Inbox: new(DeletedMessages: removed.DeletedMessages));
        }
        if (command is ShareBusinessPartner shared)
        {
            if (!response.TryGetProperty("partner", out var partner) || Read(partner, "businessId") != shared.BusinessId)
                throw new SocialProviderException("instagram_business_share_unconfirmed");
            // alreadyShared deliberately retains Meta's current tasks; never claim that a repeated share changed permissions.
            return new(shared.BusinessId, "succeeded", projection, SocialProviderCallContext.RequestId);
        }
        if (command is UpdatePost updatedPost)
        {
            var updated = projection.RequirePayload<InstagramProviderPost>();
            if (updated.Id != updatedPost.PostId || updated.Platforms is not [{ Option2: { Platform: "instagram" } destination }] ||
                destination.AccountId != accountId)
                throw new SocialProviderException("instagram_post_edit_unconfirmed");
            return new(updated.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is CreatePostWindow)
        {
            var tracking = projection.RequirePayload<InstagramProviderCreatePostWindowResponseUnion>();
            if (tracking.Option1 is { Platform: "instagram" } window && window.AccountId == accountId && !string.IsNullOrWhiteSpace(window.Id))
                return new(window.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
            if (tracking.Option2 is { Type: "external_posts_sync" } sync && !string.IsNullOrWhiteSpace(sync.Id))
                return new(sync.Id, "awaiting_post_sync", RequestId: SocialProviderCallContext.RequestId);
            throw new SocialProviderException("instagram_tracking_window_unconfirmed");
        }
        if (command is DeletePostWindow completedWindow)
        {
            var window = projection.RequirePayload<InstagramProviderPostWindow>();
            if (window.Id != completedWindow.WindowId || window.AccountId != accountId || window.Platform != "instagram" ||
                window.Status.Value is not ("cancelled" or "completing" or "completed"))
                throw new SocialProviderException("instagram_tracking_window_unconfirmed");
            return new(window.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is RepairWebhookSubscription repairRequest)
        {
            if (projection.RequirePayload<InstagramProviderWebhookSubscriptionRepair>().Option2 is not { Resubscribed: true } repaired ||
                repaired.Platform != "instagram" || repaired.InstagramUserId != repairRequest.ExpectedPlatformUserId)
                throw new SocialProviderException("instagram_webhook_repair_unconfirmed");
            return new(null, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is SyncExternalPosts)
        {
            var job = projection.RequirePayload<InstagramProviderExternalPostsSyncJob>();
            if (string.IsNullOrWhiteSpace(job.Id) || job.Type != "external_posts_sync")
                throw new SocialProviderException("instagram_external_sync_unconfirmed");
            return new(job.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is SyncMentions)
        {
            var job = projection.RequirePayload<InstagramProviderMentionsSyncJob>();
            if (string.IsNullOrWhiteSpace(job.Id) || job.Type != "mentions_sync")
                throw new SocialProviderException("instagram_mention_sync_unconfirmed");
            return new(job.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is PrepareMedia)
        {
            var job = projection.RequirePayload<InstagramProviderMediaPreparationJob>();
            if (string.IsNullOrWhiteSpace(job.Id) || job.Type != "media_preparation")
                throw new SocialProviderException("instagram_media_preparation_unconfirmed");
            return new(job.Id, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        if (command is CreateKeywordCommentAutomation)
        {
            var automation = projection.RequirePayload<InstagramProviderAutomation>();
            if (string.IsNullOrWhiteSpace(automation.Id) || automation.Status != "paused" ||
                (automation.Kind.Value != "comment" || !OwnsInstagramAutomation(automation, accountId, profileId)))
                throw new SocialProviderException("instagram_automation_creation_unconfirmed");
        }
        if (command is CreatePublishingQueueCommand or UpdatePublishingQueueCommand)
        {
            var queue = projection.RequirePayload<InstagramProviderQueue>();
            if (string.IsNullOrWhiteSpace(queue.Id) || queue.ProfileId != profileId ||
                (command is UpdatePublishingQueueCommand updateQueue && queue.Id != updateQueue.QueueId))
                throw new SocialProviderException("instagram_queue_change_unconfirmed");
        }
        if (command is DeletePublishingQueueCommand or DeleteAllPublishingQueues or RescheduleQueuedPosts)
        {
            var job = projection.Payload switch
            {
                InstagramProviderQueueDeleteJob { Type: "queue_delete" } deleted when command is DeletePublishingQueueCommand => deleted.Id,
                InstagramProviderQueueDeleteAllJob { Type: "queue_delete_all" } deleted when command is DeleteAllPublishingQueues => deleted.Id,
                InstagramProviderCreatePostJobResponseUnion { Option3: { Type: "queue_reshuffle" } reshuffled } when command is RescheduleQueuedPosts
                    => reshuffled.Id,
                _ => null
            };
            if (string.IsNullOrWhiteSpace(job))
                throw new SocialProviderException("instagram_queue_change_unconfirmed");
            return new(job, "succeeded", RequestId: SocialProviderCallContext.RequestId);
        }
        return new(ResourceId(result), "succeeded",
            automationId is null && command is not CreateKeywordCommentAutomation ? projection : null, SocialProviderCallContext.RequestId);
    }
    internal static (string Path, string Operation) MapRead(string accountId, string profileId, InstagramRead request) => request switch
    {
        // Zernio: listConnectionInvites — GET /connections/invites.
        // Use: Tenant-profile invitation inventory, cursor pagination retained even when a page has no Instagram links.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listConnectionInvites
        ConnectionInvitations => ("/connections/invites", "listConnectionInvites"),
        // Zernio: getConnectionInvite — GET /connections/invites/{inviteId}.
        // Use: Read a single-use link/status only after checking its exact ID, Instagram platform and tenant profile.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getConnectionInvite
        ConnectionInvitation r => ($"/connections/invites/{Escape(r.InvitationId)}", "getConnectionInvite"),
        // Zernio: getAccount — GET /accounts/{accountId}.
        // Use: Reads the connected Instagram account, permissions and inbound activity without reconnecting it; requires the tenant-owned binding.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getAccount
        AccountConnection => ($"/accounts/{Escape(accountId)}", "getAccount"),
        // Zernio: listAccounts — GET /accounts.
        // Use: Lists Instagram connections in the tenant-owned provider profile, including parked/over-limit accounts when requested; cursor queries must stay unchanged.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listAccounts
        AccountConnections => ("/accounts", "listAccounts"),
        AccountCapabilities => ($"/accounts/{Escape(accountId)}/capabilities", "getAccountCapabilities"),
        // Zernio: listAccountHealth — GET /account-health.
        // Use: Reads tenant-profile Instagram health and optional first-page summary; status filtering can leave empty pages with a next cursor.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listAccountHealth
        AccountHealth => ("/account-health", "listAccountHealth"),
        BoundAccountHealth => ($"/accounts/{Escape(accountId)}/health", "getAccountHealth"),
        CheckAccountHealth => ($"/accounts/{Escape(accountId)}/health-checks", "createAccountHealthCheck"),
        // Zernio: listBusinessPartners — GET /accounts/{accountId}/business-partners. Reads Page ownership and partner permissions.
        // Use: inspect the bound Instagram account's linked Page; Facebook Login and a linked Page are required (422 otherwise).
        // Ref: https://zernio.com/openapi-v2.json — operationId=listBusinessPartners
        BusinessPartners => ($"/accounts/{Escape(accountId)}/business-partners", "listBusinessPartners"),
        // Zernio: listBusinesses — GET /accounts/{accountId}/businesses. Reads the connecting user's Meta portfolios.
        // Use: bound Instagram business administration; Meta business permissions are required, cursor retained.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listBusinesses
        Businesses => ($"/accounts/{Escape(accountId)}/businesses", "listBusinesses"),
        // Zernio: listPageUsers — GET /accounts/{accountId}/pages/{pageId}/users. Reads portfolio users assigned to a Page.
        // Use: inspect only the Page verified as linked to the bound Instagram account; businessId selects its owning/partner portfolio.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listPageUsers
        PageUsers c => ($"/accounts/{Escape(accountId)}/pages/{Escape(c.PageId)}/users", "listPageUsers"),
        // Zernio: listConnectionAdAccounts — GET /accounts/{accountId}/ad-accounts. Discovers ad accounts reachable through this connection.
        // Use: bound Instagram business diagnostics/selection, not an Ads connection or ad creation; Meta may return selectable=false.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listConnectionAdAccounts
        ConnectionAdAccounts => ($"/accounts/{Escape(accountId)}/ad-accounts", "listConnectionAdAccounts"),
        AccountPosts => ($"/accounts/{Escape(accountId)}/posts", "listAccountPosts"),
        AccountStories => ($"/accounts/{Escape(accountId)}/stories", "listAccountStories"),
        // Zernio: getAccountRelationship — GET /accounts/{accountId}/relationships/{userId}.
        // Use: Reads the bound account's message/comment author relationship; Meta needs prior DM consent and may return an unknown result.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getAccountRelationship
        AccountRelationship { UserId: { } userId } => ($"/accounts/{Escape(accountId)}/relationships/{Escape(userId)}", "getAccountRelationship"),
        AccountMention c => ($"/accounts/{Escape(accountId)}/mentions/{Escape(c.MentionId)}", "getAccountMention"),
        AccountMentions => ($"/accounts/{Escape(accountId)}/mentions", "listAccountMentions"),
        AccountProfileLookup => ($"/accounts/{Escape(accountId)}/profile-lookups", "getProfileLookup"),
        MessagingProfile => ($"/accounts/{Escape(accountId)}/messaging-profile", "getMessagingProfile"),
        WebhookSubscription => ($"/accounts/{Escape(accountId)}/webhook-subscription", "getWebhookSubscription"),
        ValidateMedia => ("/media/validations", "validateMedia"),
        // Zernio: getMediaUploadLink — GET /media/upload-links/{uploadLinkId}.
        // Use: Reads a link previously created by this bound tenant/account; require the matching provider ID.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getMediaUploadLink
        MediaUploadLink c => ($"/media/upload-links/{Escape(c.UploadLinkId)}", "getMediaUploadLink"),
        MediaPreparationStatus c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
        PublishingLimits => ($"/accounts/{Escape(accountId)}/publishing-limits", "getPublishingLimits"),
        DailyUsage c => ($"/accounts/{Escape(accountId)}/daily-post-usage", "getAccountDailyPostUsage"),
        AccountSounds => ($"/accounts/{Escape(accountId)}/sounds", "listSounds"),
        AccountSound c => ($"/accounts/{Escape(accountId)}/sounds/{Escape(c.SoundId)}", "getSound"),
        CollaborationInvites => ($"/accounts/{Escape(accountId)}/collaboration-invites", "listCollaborationInvites"),
        PostCollaborators c => ($"/accounts/{Escape(accountId)}/posts/{Escape(c.PlatformPostId)}/collaborators", "listPostCollaborators"),
        HashtagPosts c => ($"/accounts/{Escape(accountId)}/hashtags/{Escape(c.Hashtag)}", "getHashtag"),
        // Zernio: getPost — GET /posts/{postId}. Reads a Zernio-created post and optional metadata/platform options.
        // Use: bound post inspection; every returned destination must belong to this Instagram account. External posts use external-sync/metrics.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getPost
        Post c => ($"/posts/{Escape(c.PostId)}", "getPost"),
        ValidatePost => ("/posts/validations", "validatePost"),
        PostPoll c => ($"/posts/{Escape(c.PostId)}/poll", "getPostPoll"),
        // Zernio: listPosts — GET /posts. Lists provider-created Instagram posts with metadata/platform options and optional totals.
        // Use: account/profile-scoped publishing inspection; bounded dates and stable include flags must be preserved with cursors.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listPosts
        Posts c => ($"/posts", "listPosts"),
        ExternalPosts c => ($"/accounts/{Escape(accountId)}/external-posts", "listExternalPosts"),
        ExternalPostsSyncStatus c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
        PublishingQueues => (QueuePath(profileId), "listQueues"),
        PublishingQueueDetails c => (QueuePath(profileId, c.QueueId), "getQueue"),
        PublishingQueueSlots c => ($"{QueuePath(profileId, c.QueueId)}/slots", "listQueueSlots"),
        NextPublishingQueueSlot c => ($"{QueuePath(profileId, c.QueueId)}/slots/next", "getNextQueueSlot"),
        PublishingQueueJob c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
        // Zernio: listConversations — GET /conversations. Lists inbox threads with referral/ad attribution and capped counts.
        // Use: bound Instagram inbox inspection; incremental sync filters remain compatible. Instagram does not support the requests folder.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listConversations
        Conversations c => ($"/conversations", "listConversations"),
        FindConversations c => ($"/conversations/search" + "?participant=" + Escape(c.Search), "searchConversations"),
        // Zernio: getConversation — GET /conversations/{conversationId}.
        // Use: Reads the bound Instagram conversation, participants and referral; resolve native IDs before customer actions.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getConversation
        Conversation c => ($"/conversations/{Escape(c.ConversationId)}", "getConversation"),
        // Zernio: listConversationMessages — GET /conversations/{conversationId}/messages. Reads messages and optional edit history, metadata and totals.
        // Use: bound conversation history; preserve sort/include with pagination, never send a read receipt from a read.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listConversationMessages
        Messages c => ($"/conversations/{Escape(c.ConversationId)}/messages", "listConversationMessages"),
        FindMessages c => ($"/messages/search" + "?query=" + Escape(c.Search), "searchMessages"),
        Attachment c => ($"/conversations/{Escape(c.ConversationId)}/messages/{Escape(c.MessageId)}/attachments/{Escape(c.Index)}", "getMessageAttachment"),
        CommentedPosts c => ($"/comments/posts", "listCommentedPosts"),
        Comments c => ($"/comments?postId=" + Escape(c.PostId), "listPostComments"),
        Mentions c => ($"/mentions", "listMentions"),
        MentionsSyncStatus c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
        // Zernio: listAutomations — GET /automations.
        // Use: List one kind under the tenant profile, filtering to its bound Instagram account; ad rules use a separately connected Ads account.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listAutomations
        CommentAutomations => ("/automations", "listAutomations"),
        // Zernio: getAutomation — GET /automations/{automationId}.
        // Use: Inspect a bound Instagram automation; the kind-specific account/profile scope is verified before exposing it.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getAutomation
        CommentAutomation c => ($"/automations/{Escape(c.AutomationId)}", "getAutomation"),
        // Zernio: listAutomationRuns — GET /automations/{automationId}/runs.
        // Use: Inspect owned Instagram automation runs, optionally since a timestamp or including no-op checks; inbox access is required.
        // Ref: https://zernio.com/openapi-v2.json — operationId=listAutomationRuns
        CommentAutomationRuns c => ($"/automations/{Escape(c.AutomationId)}/runs", "listAutomationRuns"),
        // Zernio: getAutomationRun — GET /automations/{automationId}/runs/{runId}.
        // Use: Inspect a tenant-owned automation run and its stored trace; some stores do not retain traces.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getAutomationRun
        AutomationRun c => ($"/automations/{Escape(c.AutomationId)}/runs/{Escape(c.RunId)}", "getAutomationRun"),
        // Zernio: listAutomationRunEvents — GET /automations/{automationId}/runs/{runId}/events.
        // Use: Inspect up to 2,000 timed events on an owned flow run; only workflow runs support this (90-day retention, messages scope/inbox access).
        // Ref: https://zernio.com/openapi-v2.json — operationId=listAutomationRunEvents
        AutomationRunEvents c => ($"/automations/{Escape(c.AutomationId)}/runs/{Escape(c.RunId)}/events", "listAutomationRunEvents"),
        // Zernio: getMetricsCatalog — GET /metrics/catalog. Reads supported metrics and query limits.
        // Use: Instagram account/post/insight/inbox/tracking definitions; Ads entities require a separate Ads connection.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getMetricsCatalog
        MetricCatalog c => ($"/metrics/catalog", "getMetricsCatalog"),
        AccountMetrics c => ($"/metrics/accounts", "getAccountMetrics"),
        PostMetrics c => ($"/metrics/posts", "getPostMetrics"),
        Insights c => ($"/metrics/insights", "getInsightsMetrics"),
        InboxMetrics c => ($"/metrics/inbox", "getInboxMetrics"),
        PostWindow c => ($"/metrics/post-windows/{Escape(c.WindowId)}", "getPostWindow"),
        PostWindows => ("/metrics/post-windows", "listPostWindows"),
        // Zernio: getJob — GET /jobs/{jobId}.
        // Use: Observe enrollment/explicit rewind jobs after the operating plane verifies the exact successful tenant/account command receipt.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getJob
        AutomationJob c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
        // Zernio: getJob — GET /jobs/{jobId}. Reads asynchronous execution progress, typed results and failures.
        // Use: the operating plane requires a successful tenant/account command receipt or ownership of job_post_{postId}.
        // Non-resource jobs expire after at least 72 hours; job webhooks are preferred to polling.
        // Ref: https://zernio.com/openapi-v2.json — operationId=getJob
        Job c => ($"/jobs/{Escape(c.JobId)}", "getJob"),
        _ => throw new ArgumentException("Unsupported Instagram read.")
    };

    public InstagramProviderResult Read(string accountId, string profileId, InstagramRead request, SocialPageRequest page)
    {
        page.Validate();
        if (request is AccountRelationship relationshipRequest)
        {
            if (relationshipRequest.ConversationId is { } conversation)
            {
                if (relationshipRequest.UserId is not null)
                    throw Refused("instagram_relationship_invalid_scope");
                var thread = Read(accountId, profileId, new Conversation(conversation), new())
                    .RequirePayload<InstagramProviderConversationDetail>();
                if (string.IsNullOrWhiteSpace(thread.ParticipantId))
                    throw Refused("instagram_relationship_participant_unavailable");
                request = relationshipRequest with { UserId = thread.ParticipantId, ConversationId = null };
            }
            else if (relationshipRequest.UserId is not { Length: >= 1 and <= 30 } userId || !userId.All(char.IsAsciiDigit))
                throw Refused("instagram_relationship_invalid_scope");
        }
        if (request is ConnectionInvitations or ConnectionInvitation)
        {
            if (string.IsNullOrWhiteSpace(profileId) || request is ConnectionInvitation { InvitationId: var invitationId } &&
                (string.IsNullOrWhiteSpace(invitationId) || invitationId.Length > 255))
                throw Refused("instagram_invitation_invalid");
        }
        if (request is PageUsers users)
        {
            if (!ValidMetaIdentifier(users.PageId) || !ValidMetaIdentifier(users.BusinessId))
                throw Refused("instagram_business_page_invalid");
            var partners = client.Send<JsonElement>(HttpMethod.Get, $"/accounts/{Escape(accountId)}/business-partners", "listBusinessPartners");
            // Validate the contract as well as the Page relationship before allowing a team-key read by arbitrary Page id.
            ProjectResponse("listBusinessPartners", partners);
            if (!partners.TryGetProperty("page", out var linkedPage) || Read(linkedPage, "id") != users.PageId)
                throw Refused("instagram_business_page_not_found");
        }
        if (request is ConnectionAdAccounts { } discovery &&
            (discovery.Limit is < 1 or > 1000 || discovery.AdAccountId is { } adId && (string.IsNullOrWhiteSpace(adId) || adId.Length > 200)))
            throw Refused("instagram_business_ad_filter_invalid");
        var mapped = MapRead(accountId, profileId, request);
        var query = new Dictionary<string, string?> { ["accountId"] = accountId, ["platform"] = "instagram", ["limit"] = page.Size.ToString(System.Globalization.CultureInfo.InvariantCulture), ["cursor"] = page.Cursor };
        if (request is ConnectionInvitations) query["profileId"] = profileId;
        if ((request is Posts or Conversations) && !string.IsNullOrEmpty(profileId)) query["profileId"] = profileId;
        if (request is Posts publishingPosts)
        {
            if (!publishingPosts.Valid())
                throw Refused("instagram_post_filter_invalid");
            query["status"] = publishingPosts.Status is InstagramPostStatus.PendingApproval ? "pending_approval" :
                publishingPosts.Status?.ToString().ToLowerInvariant();
            query["fromDate"] = publishingPosts.From?.ToString("O");
            query["toDate"] = publishingPosts.To?.ToString("O");
            query["sort"] = publishingPosts.OldestFirst ? "scheduled-asc" : "scheduled-desc";
            query["include"] = IncludeFields((publishingPosts.IncludeMetadata, "metadata"),
                (publishingPosts.IncludePlatformOptions, "platformOptions"), (publishingPosts.IncludeTotal, "total"));
            query["createdBy"] = publishingPosts.CreatedBy;
            query["includeHidden"] = publishingPosts.IncludeHidden ? "true" : null;
            query["fields"] = publishingPosts.Fields is { Count: > 0 }
                ? string.Join(',', publishingPosts.Fields.Distinct(StringComparer.Ordinal)) : null;
            query["search"] = publishingPosts.Search;
            query["tags"] = publishingPosts.Tags is { Count: > 0 } tags
                ? string.Join(',', tags.Distinct(StringComparer.Ordinal)) : null;
            query["updatedSince"] = publishingPosts.UpdatedSince?.ToString("O");
        }
        if (request is PageUsers pageUsers) query["businessId"] = pageUsers.BusinessId;
        if (request is ConnectionAdAccounts adAccounts)
        {
            query["selectedOnly"] = adAccounts.SelectedOnly?.ToString().ToLowerInvariant();
            query["adAccountId"] = adAccounts.AdAccountId;
            query["limit"] = (adAccounts.Limit ?? page.Size).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (request is Post postDetails)
            query["include"] = IncludeFields((postDetails.IncludeMetadata, "metadata"), (postDetails.IncludePlatformOptions, "platformOptions"));
        if ((request is AccountConnection or AccountConnections or AccountHealth) && string.IsNullOrWhiteSpace(profileId))
            throw Refused("instagram_account_scope_mismatch");
        if (request is AccountConnection or AccountConnections)
            query["include"] = "permissions,inboundActivity,profile";
        if (request is AccountConnections connections)
        {
            if (connections.Status is not (null or "connected" or "disconnected" or "parked") ||
                connections.Search is { Length: < 1 or > 100 } || connections.Search is not null && string.IsNullOrWhiteSpace(connections.Search))
                throw Refused("instagram_account_query_invalid");
            query["profileId"] = profileId;
            query["status"] = connections.Status;
            query["search"] = connections.Search;
            query["category"] = "social";
            query["excludeHidden"] = connections.ExcludeHidden ? "true" : "false";
            query["includeOverLimit"] = connections.IncludeOverLimit ? "true" : "false";
        }
        if (request is AccountHealth health)
        {
            if (health.Status is not (null or "healthy" or "warning" or "error"))
                throw Refused("instagram_account_query_invalid");
            query["profileId"] = profileId;
            query["status"] = health.Status;
            query["include"] = health.IncludeSummary && page.Cursor is null ? "summary" : null;
        }
        if (request is AccountStories stories)
        {
            if (!Enum.IsDefined(stories.Feed) || stories.RetainedLimit is < 1 or > 500 ||
                (stories.Feed == InstagramStoryFeed.Live && stories.IncludeExpired) ||
                (stories.RetainedLimit.HasValue && !stories.IncludeExpired))
                throw Refused("instagram_story_invalid_query");
            query["type"] = stories.Feed == InstagramStoryFeed.Live ? "live" : "story";
            query["includeExpired"] = stories.IncludeExpired ? "true" : null;
            query["limit"] = stories.RetainedLimit?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (request is AccountRelationship relationship) query["refresh"] = relationship.Refresh ? "true" : null;
        if (request is AccountMention mention)
            query["kind"] = mention.Kind switch
            {
                InstagramMentionKind.Media => "media",
                InstagramMentionKind.Comment => "comment",
                _ => throw Refused("instagram_mention_kind_invalid")
            };
        if (request is AccountMentions)
        {
            query["type"] = "tagged";
            query["limit"] = Math.Min(50, page.Size).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (request is AccountProfileLookup lookup)
        {
            if (lookup.Username.Length is < 1 or > 30 ||
                lookup.Username.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('.' or '_')))
                throw Refused("instagram_profile_lookup_invalid");
            query["username"] = lookup.Username;
            query["limit"] = Math.Min(25, page.Size).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (request is DailyUsage usage) query["date"] = usage.Date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (request is PublishingQueueSlots slots)
        {
            if (slots.Count is < 1 or > 100)
                throw Refused("instagram_queue_invalid_query");
            query["count"] = slots.Count?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (request is AccountSounds sounds)
        {
            query["type"] = sounds.Kind == InstagramSoundKind.OriginalSound ? "original_sound" : "music";
            query["q"] = sounds.Search;
        }
        if (request is CollaborationInvites or HashtagPosts)
            query["limit"] = Math.Min(page.Size, 50).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (request is MetricCatalog { Area: { } area })
        {
            if (!Enum.IsDefined(area))
                throw Refused("instagram_metric_invalid_query");
            query["entity"] = area.ToString().ToLowerInvariant();
        }
        if (request is AccountMetrics accountMetrics)
            ApplyAccountMetricFilters(accountMetrics, query);
        if (request is PostMetrics postMetrics)
            ApplyPostMetricFilters(profileId, postMetrics, page, query);
        if (request is Insights insights)
            ApplyInsightFilters(insights, query);
        if (request is InboxMetrics inbox)
            ApplyInboxMetricFilters(accountId, profileId, inbox, page, query);
        if (request is PostWindows { Status: { } windowStatus })
        {
            if (!Enum.IsDefined(windowStatus))
                throw Refused("instagram_tracking_status_invalid");
            query["status"] = windowStatus.ToString().ToLowerInvariant();
        }
        if (request is ExternalPosts { IncludeTotal: true } && page.Cursor is null)
            query["include"] = "total";
        if (request is CommentAutomations automations)
        {
            if (string.IsNullOrWhiteSpace(profileId) || automations.Search is { Length: < 2 or > 100 } || !Enum.IsDefined(automations.Kind))
                throw Refused("instagram_automation_invalid_query");
            // Zernio: listAutomations — GET /automations. Filters the tenant-owned automation catalog.
            // Use: bound Instagram account and workflow/sequence state; adAccountId belongs to the separate Ads setup.
            // Ref: https://zernio.com/openapi-v2.json — operationId=listAutomations
            if (automations.Status is { } state && (!Enum.IsDefined(state) || automations.Kind is not (InstagramAutomationKind.Workflow or InstagramAutomationKind.Sequence)))
                throw Refused("instagram_automation_invalid_query");
            query["accountId"] = accountId;
            query["status"] = automations.Status?.ToString().ToLowerInvariant();
            query["kind"] = automations.Kind.ToString().ToLowerInvariant();
            query["profileId"] = profileId;
            query["q"] = automations.Search;
        }
        if (request is CommentAutomation automation && automation.IncludeKeywordMisses)
            query["include"] = "keywordMisses";
        if (request is CommentAutomationRuns { Status: { } status })
        {
            if (!Enum.IsDefined(status))
                throw Refused("instagram_automation_invalid_query");
            query["status"] = status.ToString().ToLowerInvariant();
        }
        if (request is CommentAutomationRuns runFilters)
        {
            query["since"] = runFilters.Since?.ToString("O");
            query["checks"] = runFilters.IncludeChecks ? "true" : null;
        }
        if (request is AutomationRunEvents events)
        {
            if (events.Limit is < 1 or > 2000)
                throw Refused("instagram_automation_invalid_query");
            query["limit"] = events.Limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        ApplyInboxReadFilters(request, query);
        var allowed = ZernioReadParameters.For(mapped.Operation);
        var suffix = string.Join("&", query.Where(x => x.Value is not null && allowed.Contains(x.Key)).Select(x => Escape(x.Key) + "=" + Escape(x.Value!)));
        var path = mapped.Path + (suffix.Length == 0 ? "" : (mapped.Path.Contains('?') ? "&" : "?") + suffix);
        try
        {
            InstagramProviderAutomation? runParent = request switch
            {
                CommentAutomationRuns runPage => RequireOwnedInstagramAutomation(runPage.AutomationId, accountId, profileId),
                AutomationRun run => RequireOwnedInstagramAutomation(run.AutomationId, accountId, profileId),
                AutomationRunEvents eventRead => RequireOwnedInstagramAutomation(eventRead.AutomationId, accountId, profileId),
                _ => null
            };
            if (request is AutomationRunEvents runEvents)
            {
                if (runParent?.Kind.Value != "workflow")
                    throw Refused("instagram_automation_events_require_workflow");
                var runDetail = client.Send<JsonElement>(HttpMethod.Get,
                    $"/automations/{Escape(runEvents.AutomationId)}/runs/{Escape(runEvents.RunId)}", "getAutomationRun");
                RequireMatchingAutomationRun(ProjectResponse("getAutomationRun", runDetail)
                    .RequirePayload<InstagramProviderAutomationRunDetail>(), runEvents.AutomationId, runEvents.RunId, "workflow");
            }
            var conversationId = request switch
            {
                Messages messages => messages.ConversationId,
                Attachment attachment => attachment.ConversationId,
                _ => null
            };
            if (conversationId is not null)
            {
                var conversation = client.Send<JsonElement>(HttpMethod.Get,
                    $"/conversations/{Escape(conversationId)}", "getConversation");
                var ownedId = OwnedConversationId(conversation, accountId);
                if (request is Attachment attachment && attachment.ConversationId != ownedId)
                    path = $"/conversations/{Escape(ownedId)}/messages/{Escape(attachment.MessageId)}/attachments/{Escape(attachment.Index)}";
            }
            // These provider POST endpoints inspect a request or account without changing Instagram state.
            var response = request switch
            {
                ValidateMedia media => client.Send<JsonElement>(HttpMethod.Post, path, mapped.Operation, new { url = media.Url }),
                ValidatePost post => client.Send<JsonElement>(HttpMethod.Post, path, mapped.Operation, PostBody(accountId, profileId, post.Post)),
                CheckAccountHealth => client.Send<JsonElement>(HttpMethod.Post, path, mapped.Operation),
                _ => client.Send<JsonElement>(HttpMethod.Get, path, mapped.Operation)
            };
            if (request is Conversation)
                OwnedConversationId(response, accountId);
            if (request is Post)
                RequireOwnedPost(response, accountId);
            if (request is Posts && response.ValueKind == JsonValueKind.Object &&
                response.TryGetProperty("data", out var returnedPosts) &&
                returnedPosts.ValueKind == JsonValueKind.Array)
                foreach (var item in returnedPosts.EnumerateArray())
                    RequireOwnedPost(item, accountId);
            if (request is BoundAccountHealth or CheckAccountHealth)
            {
                var account = ResponseResource(response);
                if (Read(account, "id") != accountId || Read(account, "platform") != "instagram" ||
                    (request is BoundAccountHealth && Read(account, "profileId") != profileId))
                    throw Refused("instagram_account_scope_mismatch");
            }
            if (request is AccountCapabilities)
            {
                var account = ResponseResource(response);
                if (Read(account, "accountId") != accountId || Read(account, "platform") != "instagram")
                    throw Refused("instagram_account_scope_mismatch");
            }
            if (request is Job requestedJob && Read(ResponseResource(response), "id") != requestedJob.JobId)
                throw Refused("instagram_job_not_found");
            var projected = ProjectResponse(mapped.Operation, response);
            if (request is ConnectionInvitation requestedInvite)
            {
                var invite = projected.RequirePayload<InstagramProviderConnectInvite>();
                RequireInvitation(invite, profileId);
                if (invite.Id != requestedInvite.InvitationId) throw Refused("instagram_invitation_scope_mismatch");
            }
            if (request is ConnectionInvitations)
            {
                var invitations = projected.RequirePayload<InstagramProviderListConnectionInvitesResponse>();
                if (invitations.Data.Any(invite => invite.ProfileId != profileId))
                    throw Refused("instagram_invitation_scope_mismatch");
                foreach (var invite in invitations.Data.Where(invite => invite.Platform == "instagram")) RequireInvitation(invite, profileId);
            }
            if (request is AccountConnection)
            {
                var connection = projected.RequirePayload<InstagramProviderAccount>();
                if (connection.Id != accountId || connection.ProfileId != profileId || connection.Platform != "instagram" ||
                    connection.Profile is { } profile && profile.Id != profileId)
                    throw Refused("instagram_account_scope_mismatch");
            }
            // Profiles are created per tenant by InstagramConnectionService. Never accept a team-wide or other-platform response.
            if (request is AccountConnections && projected.RequirePayload<InstagramProviderListAccountsResponse>().Data.Any(
                    account => account.ProfileId != profileId || account.Platform != "instagram" ||
                        account.Profile is { } profile && profile.Id != profileId) ||
                request is AccountHealth && projected.RequirePayload<InstagramProviderListAccountHealthResponse>().Data.Any(
                    account => account.ProfileId != profileId || account.Platform != "instagram"))
                throw Refused("instagram_account_scope_mismatch");
            if (request is MediaUploadLink link && projected.RequirePayload<InstagramProviderMediaUploadLink>().Id != link.UploadLinkId)
                throw Refused("instagram_media_upload_not_found");
            if (request is PostMetrics postReport)
                RequireScopedPostMetrics(postReport, accountId, profileId, projected.RequirePayload<InstagramProviderGetPostMetricsResponse>());
            if (request is InboxMetrics)
            {
                var scopedConversations = query.GetValueOrDefault("conversationId")?.Split(',');
                if (projected.RequirePayload<InstagramProviderGetInboxMetricsResponse>().Data.Any(
                        row => (row.AccountId is not null && row.AccountId != accountId) ||
                               (row.Platform is not null && row.Platform != "instagram") ||
                               (scopedConversations is not null && !scopedConversations.Contains(row.ConversationId))))
                    throw Refused("instagram_inbox_metric_scope_mismatch");
            }
            if (request is PostWindow windowRead)
            {
                var window = projected.RequirePayload<InstagramProviderPostWindow>();
                if (window.Id != windowRead.WindowId || window.AccountId != accountId || window.Platform != "instagram")
                    throw Refused("instagram_tracking_window_not_found");
            }
            if (request is PostWindows && projected.RequirePayload<InstagramProviderListPostWindowsResponse>().Data.Any(
                    window => window.AccountId != accountId || window.Platform != "instagram"))
                throw Refused("instagram_tracking_window_scope_mismatch");
            if (request is AccountMention liveMention)
            {
                var match = projected.RequirePayload<InstagramProviderGetAccountMentionResponse>();
                if (match.Id != liveMention.MentionId)
                    throw Refused("instagram_mention_not_found");
                return projected with { Payload = ProjectLiveMention(ResponseResource(response), liveMention.Kind, match.Id) };
            }
            if (request is AccountProfileLookup profileLookup)
            {
                var match = projected.RequirePayload<InstagramProviderProfileLookup>().Option1;
                if (match is null || match.Platform != "instagram" ||
                    !string.Equals(match.Profile.Username, profileLookup.Username, StringComparison.OrdinalIgnoreCase))
                    throw Refused("instagram_profile_lookup_mismatch");
                try
                {
                    var source = ResponseResource(response);
                    var matchedProfile = source.GetProperty("profile").Deserialize<InstagramDiscoveredProfile>(ZernioV2Client.JsonOptions)!;
                    var media = source.GetProperty("media").Deserialize<InstagramDiscoveredMedia[]>(ZernioV2Client.JsonOptions)!;
                    return projected with { Payload = new InstagramProfileDiscovery(matchedProfile, media, match.Pagination.NextCursor) };
                }
                catch (JsonException)
                {
                    throw Refused("instagram_profile_lookup_schema_drift");
                }
            }
            if (request is ValidatePost)
            {
                var validation = projected.RequirePayload<InstagramProviderPostValidation>();
                if (validation.Destinations is not [{ Platform: "instagram", AccountId: var destination }] ||
                    destination != accountId || validation.Issues.Any(issue => issue.Platform != "instagram"))
                    throw Refused("instagram_post_validation_scope_mismatch");
            }
            if (request is PostPoll pollRead)
            {
                var poll = projected.RequirePayload<InstagramProviderPostPoll>();
                if (poll.PostId != pollRead.PostId || poll.AccountId != accountId || poll.Platform != "instagram")
                    throw Refused("instagram_post_not_found");
            }
            if (request is WebhookSubscription subscription &&
                (projected.RequirePayload<InstagramProviderWebhookSubscription>().Option2 is not { } found ||
                 string.IsNullOrWhiteSpace(subscription.ExpectedPlatformUserId) ||
                 found.Platform != "instagram" || found.InstagramUserId != subscription.ExpectedPlatformUserId))
                throw Refused("instagram_webhook_subscription_scope_mismatch");
            if (request is AccountRelationship person)
            {
                var relationshipResult = projected.RequirePayload<InstagramProviderAccountRelationship>();
                if (relationshipResult.AccountId != accountId || relationshipResult.UserId != person.UserId)
                    throw Refused("instagram_relationship_scope_mismatch");
            }
            var wrongQueue = (request, projected.Payload) switch
            {
                (PublishingQueues, InstagramProviderListQueuesResponse queues) => queues.Data.Any(queue => queue.ProfileId != profileId),
                (PublishingQueueDetails queueRequest, InstagramProviderQueue queue) => queue.ProfileId != profileId || queue.Id != queueRequest.QueueId,
                (PublishingQueueSlots slotsRequest, InstagramProviderQueueSlotPreview preview) => preview.QueueId != slotsRequest.QueueId,
                (NextPublishingQueueSlot next, InstagramProviderNextQueueSlot preview) => preview.QueueId != next.QueueId,
                _ => false
            };
            if (wrongQueue)
                throw Refused("instagram_queue_scope_mismatch");
            if (request is PublishingQueueJob queueJob)
            {
                var matching = projected.RequirePayload<InstagramProviderJob>() switch
                {
                    { QueueDeleteJob: { Type: "queue_delete" } deleted } => deleted.Id == queueJob.JobId,
                    { QueueDeleteAllJob: { Type: "queue_delete_all" } deleted } => deleted.Id == queueJob.JobId &&
                        (deleted.Result is null || deleted.Result.ProfileId == profileId),
                    { QueueReshuffleJob: { Type: "queue_reshuffle" } reshuffled } => reshuffled.Id == queueJob.JobId,
                    _ => false
                };
                if (!matching)
                    throw Refused("instagram_queue_job_not_found");
            }
            if (request is AccountMetrics &&
                projected.RequirePayload<InstagramProviderGetAccountMetricsResponse>().Data.Any(row =>
                    row.AccountId is not null && row.AccountId != accountId || row.ProfileId is not null && row.ProfileId != profileId ||
                    row.Platform is not null && row.Platform != "instagram"))
                throw Refused("instagram_metrics_scope_mismatch");
            if (request is Insights requestedInsights)
            {
                var meta = projected.RequirePayload<InstagramProviderGetInsightsMetricsResponse>().Meta;
                if (meta.AccountId != accountId || meta.Platform != "instagram" || meta.PlatformPostId != requestedInsights.PlatformPostId)
                    throw Refused("instagram_metrics_scope_mismatch");
            }
            if (request is ExternalPosts &&
                projected.RequirePayload<InstagramProviderListExternalPostsResponse>().Data.Any(post => post.Platform != "instagram"))
                throw Refused("instagram_external_post_scope_mismatch");
            if (request is AccountPosts &&
                projected.RequirePayload<InstagramProviderListAccountPostsResponse>().Data.Any(post => post.Platform != "instagram"))
                throw Refused("instagram_native_media_scope_mismatch");
            if (request is AccountMentions &&
                projected.RequirePayload<InstagramProviderListAccountMentionsResponse>().Data.Any(
                    post => post.Platform.Value != "instagram" || post.Type.Value != "tagged"))
                throw Refused("instagram_native_media_scope_mismatch");
            if (request is ExternalPostsSyncStatus sync &&
                (projected.RequirePayload<InstagramProviderJob>().ExternalPostsSyncJob is not { } job || job.Id != sync.JobId ||
                 job.Type != "external_posts_sync"))
                throw Refused("instagram_external_sync_not_found");
            if (request is MediaPreparationStatus mediaStatusRequest &&
                (projected.RequirePayload<InstagramProviderJob>().MediaPreparationJob is not { } preparation || preparation.Id != mediaStatusRequest.JobId ||
                 preparation.Type != "media_preparation" ||
                 preparation.Result is { } output && output.Target.Value is not ("instagram" or "instagram_story")))
                throw Refused("instagram_media_preparation_not_found");
            if (request is Mentions &&
                projected.RequirePayload<InstagramProviderListMentionsResponse>().Data.Any(
                    item => item.AccountId != accountId || item.Platform.Value != "instagram"))
                throw Refused("instagram_mention_scope_mismatch");
            if (request is MentionsSyncStatus mentionSync &&
                (projected.RequirePayload<InstagramProviderJob>().MentionsSyncJob is not { } mentionJob ||
                 mentionJob.Id != mentionSync.JobId || mentionJob.Type != "mentions_sync" ||
                 (mentionJob.Result is not null && mentionJob.Result.AccountId != accountId)))
                throw Refused("instagram_mention_sync_not_found");
            if (request is CommentAutomation detail)
            {
                var item = projected.RequirePayload<InstagramProviderAutomation>();
                if (item.Id != detail.AutomationId || !OwnsInstagramAutomation(item, accountId, profileId))
                    throw Refused("instagram_automation_not_found");
            }
            if (request is CommentAutomations)
            {
                var pageOfAutomations = projected.RequirePayload<InstagramProviderListAutomationsResponse>();
                projected = projected with
                {
                    Payload = new InstagramProviderListAutomationsResponse
                    {
                        Data = pageOfAutomations.Data.Where(item => OwnsInstagramAutomation(item, accountId, profileId) &&
                            string.Equals(item.Kind.Value, ((CommentAutomations)request).Kind.ToString(), StringComparison.OrdinalIgnoreCase)).ToList(),
                        Pagination = pageOfAutomations.Pagination
                    }
                };
            }
            if (request is CommentAutomationRuns runs &&
                projected.RequirePayload<InstagramProviderListAutomationRunsResponse>().Data.Any(
                    item => item.AutomationId != runs.AutomationId || item.Kind.Value != runParent?.Kind.Value))
                throw Refused("instagram_automation_run_scope_mismatch");
            if (request is AutomationRun requestedRun)
                RequireMatchingAutomationRun(projected.RequirePayload<InstagramProviderAutomationRunDetail>(),
                    requestedRun.AutomationId, requestedRun.RunId, runParent!.Kind.Value);
            if ((projected.Payload is InstagramProviderListConversationsResponse conversations &&
                 conversations.Data.Any(item => item.AccountId != accountId || item.Platform != "instagram")) ||
                (projected.Payload is InstagramProviderListConversationMessagesResponse messagesPage &&
                 messagesPage.Data.Any(item => item.AccountId != accountId || item.Platform != "instagram")) ||
                (projected.Payload is InstagramProviderSearchConversationsResponse matches &&
                 matches.Data.Any(item => item.AccountId != accountId || item.Platform != "instagram")) ||
                (projected.Payload is InstagramProviderSearchMessagesResponse hits &&
                 hits.Data.Any(item => item.AccountId != accountId || item.Platform != "instagram")))
                throw Refused("instagram_inbox_scope_mismatch");
            if ((projected.Payload is InstagramProviderListCommentedPostsResponse commentedPosts &&
                 commentedPosts.Data.Any(item => item.AccountId != accountId || item.Platform != "instagram")) ||
                (projected.Payload is InstagramProviderListPostCommentsResponse comments &&
                 (comments.Meta.Platform != "instagram" || !AreOwnedInstagramComments(comments.Data, accountId))))
                throw Refused("instagram_comment_scope_mismatch");
            return projected;
        }
        catch (ZernioGatewayException e) when (request is PostPoll && e.ProviderCode == "instagram_poll_requires_facebook_login")
        {
            throw Refused("instagram_poll_account_unsupported");
        }
        catch (ZernioGatewayException e) when (request is WebhookSubscription && e.ProviderCode == "feature_not_available")
        {
            throw Refused("instagram_webhook_subscription_unavailable");
        }
        catch (ZernioGatewayException e) { throw Neutral(e); }
    }

    // Current provider authority: GET /automations/catalog supplies the kind-specific scope schema.
    // Account-bound reads/actions must not reach an automation spanning another account, even in the same profile.
    private static bool OwnsInstagramAutomation(InstagramProviderAutomation automation, string accountId, string profileId)
    {
        if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(profileId) ||
            automation.ExtensionData is not { } fields || !fields.TryGetValue("trigger", out var trigger))
            return false;
        if (automation.Kind.Value is "comment" or "sequence")
            return Read(trigger, "accountId") == accountId && Read(trigger, "profileId") == profileId;
        if (automation.Kind.Value == "workflow")
            return Read(trigger, "accountId") == accountId;
        var scope = automation.Kind.Value switch
        {
            "event" => trigger,
            "scheduled" when fields.TryGetValue("subjects", out var subjects) => subjects,
            _ => default
        };
        return scope.ValueKind == JsonValueKind.Object && Read(scope, "profileId") == profileId &&
            scope.TryGetProperty("accountIds", out var accounts) && accounts.ValueKind == JsonValueKind.Array &&
            accounts.GetArrayLength() == 1 && accounts[0].ValueKind == JsonValueKind.String && accounts[0].GetString() == accountId;
    }

    private InstagramProviderAutomation RequireOwnedInstagramAutomation(string id, string accountId, string profileId)
    {
        var response = client.Send<JsonElement>(HttpMethod.Get, $"/automations/{Escape(id)}", "getAutomation");
        var automation = ProjectResponse("getAutomation", response).RequirePayload<InstagramProviderAutomation>();
        if (automation.Id != id || !OwnsInstagramAutomation(automation, accountId, profileId))
            throw Refused("instagram_automation_not_found");
        return automation;
    }

    private static void RequireMatchingAutomationRun(InstagramProviderAutomationRunDetail run, string automationId,
        string runId, string kind)
    {
        if (run.AutomationId != automationId || run.Id != runId || run.Kind.Value != kind)
            throw Refused("instagram_automation_run_scope_mismatch");
    }

    private static object KeywordCommentAutomationBody(string accountId, string profileId, CreateKeywordCommentAutomation command) => new
    {
        command.Name,
        status = "paused",
        trigger = new
        {
            type = "comment.keyword",
            profileId,
            accountId,
            platformPostId = command.PostId,
            filter = new
            {
                left = new Dictionary<string, string> { ["var"] = "comment.text" },
                op = "matches_text",
                right = new { command.Keywords, mode = "word" }
            },
            entry = new[] { "dm" }
        },
        graph = new
        {
            nodes = new[] { new { id = "dm", type = "messages.send", config = new { via = "trigger", text = command.DirectMessage } } },
            edges = Array.Empty<object>()
        },
        limits = new { repeat = new { mode = "once" } }
    };

    private static bool ValidMetaIdentifier(string? value) => value is { Length: >= 1 and <= 200 } &&
        value[0] != '0' && value.All(char.IsAsciiDigit);
    private static readonly HashSet<string> InstagramPageTasks = new(StringComparer.Ordinal)
    {
        "MANAGE",
        "CREATE_CONTENT",
        "MODERATE",
        "MESSAGING",
        "ADVERTISE",
        "ANALYZE",
        "MODERATE_COMMUNITY",
        "MANAGE_JOBS",
        "PAGES_MESSAGING",
        "PAGES_MESSAGING_SUBSCRIPTIONS",
        "READ_PAGE_MAILBOXES",
        "VIEW_MONETIZATION_INSIGHTS",
        "MANAGE_LEADS",
        "CASHIER_ROLE",
        "GLOBAL_STRUCTURE_MANAGEMENT",
        "PROFILE_PLUS_FULL_CONTROL",
        "PROFILE_PLUS_MANAGE",
        "PROFILE_PLUS_FACEBOOK_ACCESS",
        "PROFILE_PLUS_CREATE_CONTENT",
        "PROFILE_PLUS_MODERATE",
        "PROFILE_PLUS_MODERATE_DELEGATE_COMMUNITY",
        "PROFILE_PLUS_MESSAGING",
        "PROFILE_PLUS_ADVERTISE",
        "PROFILE_PLUS_ANALYZE",
        "PROFILE_PLUS_REVENUE",
        "PROFILE_PLUS_MANAGE_LEADS",
        "PROFILE_PLUS_CREATIVE_MANAGEMENT",
        "PROFILE_PLUS_CREATOR_MANAGEMENT",
        "PROFILE_PLUS_GLOBAL_STRUCTURE_MANAGEMENT",
    };

    private static string? IncludeFields(params (bool Enabled, string Field)[] fields)
    {
        var selected = fields.Where(field => field.Enabled).Select(field => field.Field).ToArray();
        return selected.Length == 0 ? null : string.Join(',', selected);
    }

    private static void ApplyInboxReadFilters(InstagramRead request, Dictionary<string, string?> query)
    {
        switch (request)
        {
            case Conversations conversations:
                if (conversations.UpdatedSince is not null &&
                    (conversations.OnlyUnread || conversations.OldestFirst || conversations.IncludeTotal))
                    throw Refused("instagram_inbox_sync_filter_conflict");
                if (conversations.Tags is { Count: > 20 } ||
                    conversations.Tags?.Any(tag => string.IsNullOrWhiteSpace(tag) || tag.Contains(',')) == true)
                    throw Refused("instagram_inbox_invalid_tags");
                query["status"] = conversations.Status switch
                {
                    InstagramInboxStatus.Active => "active",
                    InstagramInboxStatus.Archived => "archived",
                    null => null,
                    _ => throw Refused("instagram_inbox_invalid_status")
                };
                query["updatedSince"] = conversations.UpdatedSince?.ToString("O");
                query["unread"] = conversations.OnlyUnread ? "true" : null;
                query["sort"] = conversations.OldestFirst ? "last-message-asc" : null;
                query["include"] = IncludeFields((conversations.IncludeTotal, "total"), (conversations.IncludeUnreadCount, "unreadCount"),
                    (conversations.IncludeReferral, "referral"), (conversations.IncludeAdAttribution, "adAttribution"));
                query["tags"] = conversations.Tags is { Count: > 0 } tags ? string.Join(',', tags) : null;
                break;
            case Messages messages:
                query["sort"] = messages.NewestFirst ? "sent-desc" : null;
                query["include"] = IncludeFields((messages.IncludeMetadata, "metadata"),
                    (messages.IncludeEditHistory, "editHistory"), (messages.IncludeTotal, "total"));
                break;
            case FindMessages search:
                query["fromDate"] = search.From.ToString("O");
                query["toDate"] = search.To?.ToString("O");
                query["direction"] = search.Direction switch
                {
                    InstagramInboxDirection.Incoming => "incoming",
                    InstagramInboxDirection.Outgoing => "outgoing",
                    null => null,
                    _ => throw Refused("instagram_inbox_invalid_direction")
                };
                break;
            case CommentedPosts posts:
                if (posts.MinimumComments is < 0 or > 9_007_199_254_740_991L)
                    throw Refused("instagram_commented_posts_invalid_minimum");
                query["minComments"] = posts.MinimumComments?.ToString(System.Globalization.CultureInfo.InvariantCulture);
                query["since"] = posts.Since?.ToString("O");
                query["sort"] = posts.Sort switch
                {
                    InstagramCommentedPostSort.Newest => "created-desc",
                    InstagramCommentedPostSort.Oldest => "created-asc",
                    InstagramCommentedPostSort.MostComments => "comments-desc",
                    InstagramCommentedPostSort.FewestComments => "comments-asc",
                    null => null,
                    _ => throw Refused("instagram_commented_posts_invalid_sort")
                };
                break;
            case Comments comments:
                query["parentCommentId"] = comments.ParentCommentId;
                break;
            case Mentions mentions:
                query["order"] = mentions.OldestFirst ? "asc" : null;
                break;
        }
    }

    // Zernio: getAccountMetrics — GET /metrics/accounts. Reads account counters with optional publishing-origin totals.
    // Use: bound Instagram analytics; profile/platform-wide reads are deliberately narrowed to the connected account.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getAccountMetrics
    private static void ApplyAccountMetricFilters(AccountMetrics request, Dictionary<string, string?> query)
    {
        var maximumDays = request.Attribution == InstagramMetricAttribution.Received ? 92 : 366;
        if ((request.From is { } from && request.To is { } to &&
             (from > to || to.DayNumber - from.DayNumber >= maximumDays)) ||
            (request.Period is { } period && !Enum.IsDefined(period)) ||
            (request.Group is { } group && !Enum.IsDefined(group)) ||
            (request.Attribution is { } attribution && !Enum.IsDefined(attribution)) ||
            (request.Origin is { } origin && !Enum.IsDefined(origin)) ||
            !ValidMetricNames(request.Metrics))
            throw Refused("instagram_metric_invalid_query");

        // Account and profile are mutually exclusive. The platform option only applies to profile scope.
        query.Remove("platform");
        query["fromDate"] = request.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["toDate"] = request.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["metrics"] = request.Metrics is { Count: > 0 } ? string.Join(',', request.Metrics.Distinct(StringComparer.Ordinal)) : null;
        query["granularity"] = request.Period?.ToString().ToLowerInvariant();
        query["groupBy"] = request.Group?.ToString().ToLowerInvariant();
        query["attribution"] = request.Attribution?.ToString().ToLowerInvariant();
        query["origin"] = request.Origin?.ToString().ToLowerInvariant();
    }

    // Zernio: getPostMetrics — GET /metrics/posts. Reads post metrics, bounded samples and stored authenticity filters.
    // Use: account-isolated analytics; samples require explicit post IDs and scores require account-list scope.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getPostMetrics
    private static void ApplyPostMetricFilters(string profileId, PostMetrics request, SocialPageRequest page,
        Dictionary<string, string?> query)
    {
        string[] sorts = ["published-desc", "published-asc", "impressions-desc", "reach-desc", "likes-desc", "comments-desc",
            "shares-desc", "saves-desc", "clicks-desc", "views-desc", "engagement-desc", "follows-desc", "profileViews-desc",
            "websiteClicks-desc", "reposts-desc", "averageWatchTime-desc", "totalWatchTime-desc", "skipRate-desc", "completionRate-desc"];
        sorts = sorts.Concat(sorts.Where(value => value != "published-asc" && value != "published-desc")
            .Select(value => value.Replace("-desc", "-asc", StringComparison.Ordinal)))
            .Concat(["engagementWithViews-desc", "engagementWithViews-asc"]).ToArray();
        var ids = (request.PostId ?? request.PlatformPostId)?.Split(',');
        var grouped = request.Group is InstagramPostMetricGroup.PublishingHour or InstagramPostMetricGroup.PostAge or InstagramPostMetricGroup.Format;
        var list = ids is null && request.ChangedSince is null;
        var maximumDays = grouped || request.Includes?.Contains("total") == true ? 92 : 366;
        if (request.SamplesLimit is { } samples && (samples < 1 || samples > (ids?.Length == 1 ? 2000 : 500) || request.Includes?.Contains("samples") != true) ||
            request.MinimumAuthenticityScore is { } minimum && (minimum is < 0 or > 100 || !list) ||
            request.MaximumAuthenticityScore is { } maximum && (maximum is < 0 or > 100 || !list) ||
            request.MinimumAuthenticityScore > request.MaximumAuthenticityScore ||
            (request.ScoredFrom is not null || request.ScoredTo is not null) && !list ||
            request.ScoredFrom > request.ScoredTo ||
            request.PostId is not null && request.PlatformPostId is not null ||
            ids is { Length: > 100 } || ids?.Any(id => id.Length is < 1 or > 200 ||
                id.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch is not '_' and not '-' and not ':')) == true ||
            request.From is { } from && request.To is { } to && (from > to || to.DayNumber - from.DayNumber >= maximumDays) ||
            request.Period is { } period && !Enum.IsDefined(period) ||
            request.Period == InstagramInsightPeriod.Day && (ids?.Length != 1 || request.Group is not null) ||
            request.Group is { } group && (!Enum.IsDefined(group) || grouped && !list) ||
            request.Origin is { } origin && (!Enum.IsDefined(origin) || !list) ||
            request.Tags is { Count: > 0 } tags && (!list || request.Origin == InstagramPostMetricOrigin.External ||
                tags.Count > 20 || tags.Any(tag => string.IsNullOrWhiteSpace(tag) || tag.Length > 200 || tag.Contains(','))) ||
            request.Sort is { } sort && (!list || grouped || !sorts.Contains(sort)) ||
            request.Includes?.Any(include => include switch
            {
                "post" or "authenticity" => request.ChangedSince is not null || request.Group is not null,
                "total" => !list || grouped,
                "samples" => ids is not { Length: <= 10 } || request.Period == InstagramInsightPeriod.Day || request.Group is not null,
                _ => true
            }) == true ||
            request.SyncedOnly && (!list || request.Group is not null) ||
            page.Cursor is not null && (!list || grouped) || !ValidMetricNames(request.Metrics))
            throw Refused("instagram_metric_invalid_query");

        query.Remove("platform");
        if (!list)
            query.Remove("accountId");
        if (ids is not null || grouped)
            query.Remove("limit");
        if (request.ChangedSince is { } change)
        {
            if (change.Length is < 1 or > 4096 || string.IsNullOrEmpty(profileId) || ids is not null ||
                request.Group is not null || request.From is not null || request.To is not null || request.Period is not null)
                throw Refused("instagram_metric_invalid_query");
            query["profileId"] = profileId;
            query["platform"] = "instagram";
            query["changedSince"] = change;
        }
        query["postId"] = request.PostId;
        query["platformPostId"] = request.PlatformPostId;
        query["fromDate"] = request.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["toDate"] = request.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["metrics"] = request.Metrics is { Count: > 0 } ? string.Join(',', request.Metrics.Distinct(StringComparer.Ordinal)) : null;
        query["groupBy"] = request.Group switch
        {
            InstagramPostMetricGroup.Post => "post",
            InstagramPostMetricGroup.PublishingHour => "dayOfWeek,hour",
            InstagramPostMetricGroup.PostAge => "postAge",
            InstagramPostMetricGroup.Format => "format",
            _ => null
        };
        query["granularity"] = request.Period?.ToString().ToLowerInvariant();
        query["origin"] = request.Origin?.ToString().ToLowerInvariant();
        query["tags"] = request.Tags is { Count: > 0 } ? string.Join(',', request.Tags.Distinct(StringComparer.Ordinal)) : null;
        query["samplesLimit"] = request.SamplesLimit?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        query["minAuthenticityScore"] = request.MinimumAuthenticityScore?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        query["maxAuthenticityScore"] = request.MaximumAuthenticityScore?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        query["scoredFrom"] = request.ScoredFrom?.ToString("O");
        query["scoredTo"] = request.ScoredTo?.ToString("O");
        query["sort"] = request.Sort;
        query["include"] = request.Includes is { Count: > 0 } ? string.Join(',', request.Includes.Distinct(StringComparer.Ordinal)) : null;
        query["syncStatus"] = request.SyncedOnly ? "synced" : null;
    }

    private static void RequireScopedPostMetrics(PostMetrics request, string accountId, string profileId,
        InstagramProviderGetPostMetricsResponse response)
    {
        var ids = (request.PostId ?? request.PlatformPostId)?.Split(',');
        if (response.Meta.SyncRequestedAccountIds?.Any(account => account != accountId) == true ||
            response.Data.Any(row => request.ChangedSince is not null
            ? row.Option6 is not { Platform: "instagram" } change || change.AccountId != accountId || change.ProfileId != profileId
            : request.Group switch
            {
                InstagramPostMetricGroup.PublishingHour => row.Option3 is null,
                InstagramPostMetricGroup.PostAge => row.Option4 is null,
                InstagramPostMetricGroup.Format => row.Option5 is null,
                InstagramPostMetricGroup.Post => row.Option2 is not { } group || group.Platforms.Count == 0 ||
                    group.Platforms.Any(platform => platform != "instagram") || group.AccountIds.Count == 0 ||
                    group.AccountIds.Any(account => account != accountId) ||
                    ids is not null && request.PlatformPostId is null && !ids.Contains(group.ExternalPostId) && !ids.Contains(group.PostId),
                _ => row.Option1 is not { Platform: "instagram" } item || item.AccountId != accountId ||
                    ids is not null && (request.PlatformPostId is not null ? !ids.Contains(item.PlatformPostId) :
                        !ids.Contains(item.ExternalPostId) && !ids.Contains(item.PostId))
            }))
            throw Refused("instagram_post_metric_scope_mismatch");
    }

    private static void ApplyInsightFilters(Insights request, Dictionary<string, string?> query)
    {
        if ((request.From is { } from && request.To is { } to && from > to) ||
            (request.Period is { } period && !Enum.IsDefined(period)) ||
            request.PlatformPostId is { Length: 0 or > 200 } ||
            (request.PlatformPostId is not null && request.Group.HasValue) ||
            ((request.Breakdown is { Count: > 0 } || request.Timeframe.HasValue) && request.Group != InstagramInsightGroup.Demographic) ||
            (request.Timeframe is { } timeframe && !Enum.IsDefined(timeframe)) ||
            (request.Period == InstagramInsightPeriod.Day &&
             request.Group is InstagramInsightGroup.MediaProductType or InstagramInsightGroup.FollowType or InstagramInsightGroup.ContactButtonType) ||
            !ValidMetricNames(request.Metrics) || !ValidMetricNames(request.Breakdown))
            throw Refused("instagram_metric_invalid_query");

        query.Remove("limit");
        query.Remove("cursor");
        query["platformPostId"] = request.PlatformPostId;
        query["fromDate"] = request.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["toDate"] = request.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["metrics"] = request.Metrics is { Count: > 0 } ? string.Join(',', request.Metrics.Distinct(StringComparer.Ordinal)) : null;
        query["granularity"] = request.Period?.ToString().ToLowerInvariant();
        query["groupBy"] = request.Group switch
        {
            null => null,
            InstagramInsightGroup.Demographic => "demographic",
            InstagramInsightGroup.Hour => "hour",
            InstagramInsightGroup.MediaProductType => "mediaProductType",
            InstagramInsightGroup.FollowType => "followType",
            InstagramInsightGroup.ContactButtonType => "contactButtonType",
            _ => throw Refused("instagram_metric_invalid_query")
        };
        query["breakdown"] = request.Breakdown is { Count: > 0 } ? string.Join(',', request.Breakdown.Distinct(StringComparer.Ordinal)) : null;
        query["timeframe"] = request.Timeframe switch
        {
            InstagramInsightTimeframe.ThisWeek => "this_week",
            InstagramInsightTimeframe.ThisMonth => "this_month",
            _ => null
        };
    }

    private void ApplyInboxMetricFilters(string accountId, string profileId, InboxMetrics request, SocialPageRequest page,
        Dictionary<string, string?> query)
    {
        string[] groups = ["account", "conversation", "platform", "source", "hourOfWeek", "responseTimeBucket"];
        string[] sorts = ["received-desc", "sent-desc", "messages-desc", "read-desc", "failed-desc", "conversations-desc",
            "lastMessage-desc", "lastMessage-asc", "firstMessage-desc", "firstMessage-asc", "received-asc", "sent-asc",
            "messages-asc", "read-asc", "failed-asc"];
        var byAccount = request.Groups?.Contains("account") == true;
        var byConversation = request.Groups?.Contains("conversation") == true;
        if ((request.From is { } from && request.To is { } to &&
                (from > to || to.DayNumber - from.DayNumber >= 90)) ||
            request.Period is not (null or InstagramMetricPeriod.Total or InstagramMetricPeriod.Day or InstagramMetricPeriod.Week) ||
            !ValidMetricNames(request.Metrics) || request.ConversationIds is { Count: > 25 } ||
            request.Groups is { Count: > 2 } || request.Groups?.Any(group => !groups.Contains(group)) == true ||
            request.Sort is { } sort && (!sorts.Contains(sort) || request.Period is InstagramMetricPeriod.Day or InstagramMetricPeriod.Week) ||
            request.Source is { } source && (source.Length is < 1 or > 40 ||
                source.Any(ch => !char.IsAsciiLetterLower(ch) && ch is not '_' and not '-') ||
                request.Metrics?.Any(metric => metric.StartsWith("responseTime", StringComparison.Ordinal)) == true) ||
            request.Includes?.Any(include => include switch
            {
                "account" => !byAccount,
                "total" => !byConversation,
                "conversation" => !byConversation && request.ConversationIds is not { Count: > 0 },
                _ => true
            }) == true ||
            request.Groups?.Contains("responseTimeBucket") == true && request.Metrics?.Contains("replied") != true ||
            page.Cursor is not null && !byConversation ||
            request.Limit is < 1 || request.Limit > (byConversation ? 1000 : 100))
            throw Refused("instagram_metric_invalid_query");

        if (request.ConversationIds is { Count: > 0 } conversationIds)
        {
            if (conversationIds.Any(id => id.Length is < 1 or > 256 ||
                    id.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch is not '_' and not '-' and not ':')))
                throw Refused("instagram_metric_invalid_query");
            var verified = conversationIds.Distinct(StringComparer.Ordinal).Select(id =>
                Read(accountId, profileId, new Conversation(id), new()).RequirePayload<InstagramProviderConversationDetail>().Id);
            query["conversationId"] = string.Join(',', verified);
        }
        if (!byAccount && !byConversation)
            query.Remove("limit");
        else
            query["limit"] = request.Limit?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        query["fromDate"] = request.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["toDate"] = request.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        query["metrics"] = request.Metrics is { Count: > 0 } ? string.Join(',', request.Metrics.Distinct(StringComparer.Ordinal)) : null;
        query["groupBy"] = request.Groups is { Count: > 0 } ? string.Join(',', request.Groups.Distinct(StringComparer.Ordinal)) : null;
        query["include"] = request.Includes is { Count: > 0 } ? string.Join(',', request.Includes.Distinct(StringComparer.Ordinal)) : null;
        query["source"] = request.Source;
        query["sort"] = request.Sort;
        query["granularity"] = request.Period?.ToString().ToLowerInvariant();
    }

    private static bool ValidMetricNames(IReadOnlyList<string>? names) =>
        names is null || names.Count <= 64 && names.All(name => !string.IsNullOrEmpty(name) && name.Length <= 64 &&
            name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_'));

    private static void RequireInvitation(InstagramProviderConnectInvite invite, string profileId)
    {
        if (invite.ProfileId != profileId || invite.Platform != "instagram" || string.IsNullOrWhiteSpace(invite.Id) ||
            !Uri.TryCreate(invite.InviteUrl, UriKind.Absolute, out var url) || url.Scheme != "https" || !string.IsNullOrEmpty(url.UserInfo))
            throw Refused("instagram_invitation_scope_mismatch");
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
        Read(value, "id") ?? Read(value, "jobId") ?? Read(value, "uploadId") ?? Read(value, "windowId") ?? Read(value, "messageId");

    // Zernio: updatePost — PATCH /posts/{postId}. Edits an owned draft/scheduled post, or only externalId on a published post.
    // Use: full replacement or typed patch with explicit schedule/correlation clearing. One bound Instagram destination uses top-level
    // content/media/schedule instead of duplicating per-destination overrides. Published content edits use createPostEdit separately.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updatePost
    private static Dictionary<string, JsonElement> UpdateBody(string accountId, string profileId, UpdatePost request)
    {
        if (request.Post is { } post && request.Changes is null)
            return JsonSerializer.SerializeToElement(PostBody(accountId, profileId, post), ZernioV2Client.JsonOptions)
                .EnumerateObject().Where(field => field.Name != "profileId").ToDictionary(field => field.Name, field => field.Value.Clone());
        if (request.Post is not null || request.Changes is not { } changes ||
            changes is { Text: null, Title: null, ScheduledFor: null, IsDraft: null, PublishNow: null, TimeZone: null,
                Tags: null, Hashtags: null, Mentions: null, ClearSchedule: false, ExternalReference: null, ClearExternalReference: false, Visibility: null } ||
            changes.ClearSchedule && (changes.ScheduledFor is not null || changes.PublishNow == true || changes.IsDraft == false) ||
            changes.ClearExternalReference && changes.ExternalReference is not null ||
            changes.ExternalReference is { } reference && (string.IsNullOrWhiteSpace(reference) || reference.Length > 255) ||
            changes.Visibility is { } visibility && !Enum.IsDefined(visibility) ||
            changes.ScheduledFor is not null && changes.PublishNow == true ||
            changes.IsDraft == true && (changes.PublishNow == true || changes.ScheduledFor is not null) ||
            changes.IsDraft == false && changes.ScheduledFor is null && changes.PublishNow != true ||
            changes.Text?.Length > 2200 || changes.Title?.Length > 2200 || !ValidPublicationMetadata(changes.TimeZone,
                changes.Tags, changes.Hashtags, changes.Mentions))
            throw Refused("instagram_post_invalid_changes");
        var body = new
        {
            content = changes.Text,
            title = changes.Title,
            scheduledFor = changes.ScheduledFor,
            isDraft = changes.IsDraft ?? (changes.ClearSchedule ? true : changes.ScheduledFor is not null || changes.PublishNow == true ? false : (bool?)null),
            publishNow = changes.PublishNow,
            timezone = changes.TimeZone,
            tags = changes.Tags,
            hashtags = changes.Hashtags,
            mentions = changes.Mentions,
            externalId = changes.ExternalReference,
            visibility = changes.Visibility?.ToString().ToLowerInvariant()
        };
        var fields = JsonSerializer.SerializeToElement(body, ZernioV2Client.JsonOptions)
            .EnumerateObject().ToDictionary(field => field.Name, field => field.Value.Clone());
        if (changes.ClearSchedule) fields["scheduledFor"] = JsonSerializer.SerializeToElement<object?>(null);
        if (changes.ClearExternalReference) fields["externalId"] = JsonSerializer.SerializeToElement<object?>(null);
        return fields;
    }
    private static string Escape(object value) => Uri.EscapeDataString(value.ToString()!);
    private static bool HttpsAddress(string value) =>
        value.Length <= 4096 && Uri.TryCreate(value, UriKind.Absolute, out var address) &&
        address.Scheme == Uri.UriSchemeHttps && address.UserInfo.Length == 0;

    private static object ThreadControlBody(ThreadControl request)
    {
        if (!Enum.IsDefined(request.Action) || request.Metadata?.Length > 2000 ||
            (request.Action == InstagramThreadControlAction.Pass
                ? request.TargetAppId is not { Length: >= 1 and <= 32 } || !request.TargetAppId.All(char.IsAsciiDigit)
                : request.TargetAppId is not null))
            throw Refused("instagram_thread_control_invalid");
        return new { action = request.Action.ToString().ToLowerInvariant(), targetAppId = request.TargetAppId, metadata = request.Metadata };
    }

    private static SocialProviderException Neutral(ZernioGatewayException e) => new(e.Code, new(e.Code, e.ProviderRequestId, e.RetryAfter));
}
