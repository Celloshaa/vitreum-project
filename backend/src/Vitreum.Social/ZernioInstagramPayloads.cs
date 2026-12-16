using System.Text.Json;
using System.Globalization;

namespace Vitreum.Social;

internal sealed partial class ZernioOperatingPort
{
    internal static string OwnedConversationId(JsonElement response, string accountId)
    {
        var item = ResponseResource(response);
        if (Read(item, "accountId") != accountId || Read(item, "platform") != "instagram" ||
            Read(item, "id") is not { Length: > 0 } id)
            throw Refused("instagram_conversation_not_found");
        return id;
    }

    internal static void RequireOwnedPost(JsonElement response, string accountId)
    {
        var item = ResponseResource(response);
        if (item.ValueKind != JsonValueKind.Object ||
            !item.TryGetProperty("platforms", out var platforms) ||
            platforms.ValueKind != JsonValueKind.Array || platforms.GetArrayLength() != 1 ||
            Read(platforms[0], "platform") != "instagram" || Read(platforms[0], "accountId") != accountId)
            throw Refused("instagram_post_not_found");
    }

    private static SocialProviderException Refused(string code) =>
        new(code, new(code, RefusedBeforeExecution: true));

    private static bool BelongsToInstagramAccount(string commentId, string accountId)
    {
        // Zernio v2 returns {accountId}:{platformPostId}:{platformCommentId}.
        var parts = commentId.Split(':');
        return parts is [var account, { Length: > 0 }, { Length: > 0 }] &&
            string.Equals(account, accountId, StringComparison.Ordinal);
    }

    private static bool AreOwnedInstagramComments(IEnumerable<InstagramProviderComment>? comments, string accountId) =>
        comments?.All(comment => comment.Platform == "instagram" && BelongsToInstagramAccount(comment.Id, accountId) &&
            AreOwnedInstagramComments(comment.Replies, accountId)) ?? true;

    // The v2 operation replaces the documented v1 Instagram media/comment lookups.
    private static InstagramLiveMention ProjectLiveMention(JsonElement source, InstagramMentionKind kind, string id)
    {
        static long? Count(JsonElement source, string name) =>
            source.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
                value.TryGetInt64(out var count) ? count : null;

        if (kind == InstagramMentionKind.Comment)
        {
            var mediaId = source.TryGetProperty("media", out var media) ? Read(media, "id") : null;
            return new(id, Read(source, "text"), null, Read(source, "timestamp"), mediaId, null, null, Count(source, "likeCount"), null);
        }
        return new(id, Read(source, "caption"), Read(source, "username"), Read(source, "timestamp"), id,
            Read(source, "mediaType"), Read(source, "mediaUrl"), Count(source, "likeCount"), Count(source, "commentsCount"));
    }

    private static bool ValidTagPosition(InstagramPost post, int? mediaIndex, decimal? x, decimal? y) =>
        (mediaIndex ?? 0) >= 0 && (mediaIndex ?? 0) < post.Media.Count &&
        ((mediaIndex ?? 0) == 0 || post.Kind == InstagramPostKind.Carousel) &&
        x is not (< 0 or > 1) && y is not (< 0 or > 1);

    private static bool VisibleUserTag(InstagramPost post, InstagramUserTag tag)
    {
        if (string.IsNullOrWhiteSpace(tag.Username) || !ValidTagPosition(post, tag.MediaIndex, tag.X, tag.Y))
            return false;
        var image = post.Media[tag.MediaIndex ?? 0].ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        var requiresPosition = post.Kind == InstagramPostKind.Story ? !image : image;
        return !requiresPosition || tag.X.HasValue && tag.Y.HasValue;
    }

    // Zernio: createPost / validatePost — POST /posts and POST /posts/validations. Publishes or validates the bound Instagram destination.
    // Use: full Instagram options, media and scheduling through the operating plane; externalId is caller correlation, not deduplication.
    // Stable Idempotency-Key remains command-owned. Visibility is a provider post field, not a promise of Instagram account privacy.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createPost, operationId=validatePost
    private static object PostBody(string accountId, string profileId, InstagramPost post)
    {
        var options = post.Options;
        if (options?.ExternalReference is { } reference && (string.IsNullOrWhiteSpace(reference) || reference.Length > 255) ||
            options?.Visibility is { } visibility && !Enum.IsDefined(visibility))
            throw Refused("instagram_invalid_publishing_options");
        var queue = options?.UsePublishingQueue == true || options?.PublishingQueueId is not null;
        if (options?.RequiresApproval == true && (post.ScheduledFor is null || options.IsDraft == true || queue))
            throw Refused("instagram_post_review_requires_schedule");
        if (queue && (post.ScheduledFor is not null || options?.IsDraft == true))
            throw Refused("instagram_post_schedule_conflict");
        if (options?.Poll is { } poll && (post.Kind == InstagramPostKind.Story || string.IsNullOrWhiteSpace(post.Text) ||
            poll.Options is not { Count: >= 2 and <= 4 } ||
            poll.Options.Any(choice => string.IsNullOrWhiteSpace(choice) || new StringInfo(choice).LengthInTextElements > 25)))
            throw Refused("instagram_invalid_caption_poll");
        if (options is not null &&
            (options.Collaborators is { Count: > 3 } ||
             options.BrandedContentSponsors is { Count: > 2 } ||
             options.UserTags?.Any(tag => !VisibleUserTag(post, tag)) == true ||
             options.ProductTags?.Any(tag => string.IsNullOrWhiteSpace(tag.ProductId) || !tag.ProductId.All(char.IsAsciiDigit) ||
                 !ValidTagPosition(post, tag.MediaIndex, tag.X, tag.Y)) == true ||
             options.CoverFrameMilliseconds is < 0 ||
             options.FirstComment?.Length > 2200 ||
             post.Kind != InstagramPostKind.Reel && (options.CoverFrameMilliseconds is not null || options.AudioName is not null) ||
             post.Kind == InstagramPostKind.Story && (options.FirstComment is not null || options.Collaborators is { Count: > 0 } ||
                 options.IsPaidPartnership == true || options.BrandedContentSponsors is { Count: > 0 })))
            throw Refused("instagram_invalid_publishing_options");
        if (options is not null && !ValidPublicationMetadata(options.TimeZone, options.Tags, options.Hashtags, options.Mentions))
            throw Refused("instagram_invalid_publishing_options");
        var platformOptions = options is null && post.Kind != InstagramPostKind.Story ? null : new
        {
            contentType = post.Kind == InstagramPostKind.Story ? "story" : null,
            shareToFeed = options?.ShareReelToFeed,
            collaborators = options?.Collaborators,
            firstComment = options?.FirstComment,
            trialParams = options?.TrialGraduation switch
            {
                InstagramTrialGraduation.Manual => new { graduationStrategy = "MANUAL" },
                InstagramTrialGraduation.Performance => new { graduationStrategy = "SS_PERFORMANCE" },
                null => null,
                _ => throw Refused("instagram_invalid_trial_graduation")
            },
            userTags = options?.UserTags,
            productTags = options?.ProductTags,
            audioName = options?.AudioName,
            audioConfiguration = options?.CatalogAudio,
            muteAudio = options?.MuteAudio,
            thumbOffset = options?.CoverImageUrl is null ? options?.CoverFrameMilliseconds : null,
            thumbnailUrl = options?.CoverImageUrl,
            isAiGenerated = options?.IsAiGenerated,
            isPaidPartnership = options?.IsPaidPartnership,
            brandedContentSponsors = options?.BrandedContentSponsors,
            commentsEnabled = options?.CommentsEnabled,
            locationId = options?.LocationId,
            poll = options?.Poll
        };
        return new
        {
            profileId,
            content = post.Text,
            publishNow = post.ScheduledFor is null && options?.IsDraft != true && options?.RequiresApproval != true && !queue,
            scheduledFor = post.ScheduledFor,
            platforms = new[] { new { platform = "instagram", accountId, platformOptions } },
            title = options?.Title,
            externalId = options?.ExternalReference,
            visibility = options?.Visibility?.ToString().ToLowerInvariant(),
            isDraft = options?.IsDraft,
            requiresApproval = options?.RequiresApproval,
            timezone = options?.TimeZone,
            tags = options?.Tags,
            hashtags = options?.Hashtags,
            mentions = options?.Mentions,
            queuedFromProfile = queue ? profileId : null,
            queueId = options?.PublishingQueueId,
            recycling = options?.Recycling is { } recycling ? RecyclingBody(recycling) : null,
            mediaItems = post.Media.Select(x => new
            {
                url = x.Url,
                type = x.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? "video" : "image",
                mimeType = x.ContentType,
                filename = x.Details?.Filename,
                size = x.Details?.Size,
                width = x.Details?.Width,
                height = x.Details?.Height,
                title = x.Details?.Title,
                altText = x.Details?.AltText,
                duration = x.Details?.Duration,
                thumbnail = x.Details?.Thumbnail
            })
        };
    }

    private static bool ValidPublicationMetadata(string? timeZone, IReadOnlyList<string>? tags,
        IReadOnlyList<string>? hashtags, IReadOnlyList<string>? mentions) =>
        (timeZone is null || timeZone.Length is >= 1 and <= 128 && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _)) &&
        ValidPublicationLabels(tags) && ValidPublicationLabels(hashtags) && ValidPublicationLabels(mentions);

    private static bool ValidPublicationLabels(IReadOnlyList<string>? labels) =>
        labels is null || labels.Count <= 100 && labels.All(label => !string.IsNullOrWhiteSpace(label) &&
            label.Length <= 200 && label.All(ch => !char.IsControl(ch)));

    private static Dictionary<string, object?> RecyclingBody(InstagramPostRecycling request)
    {
        const long maxSafeInteger = 9_007_199_254_740_991;
        if (request.Gap is <= 0 or > maxSafeInteger || request.MaximumCopies is <= 0 or > maxSafeInteger ||
            request.Interval is { } intervalValue && !Enum.IsDefined(intervalValue) ||
            request.ClearMaximumCopies && request.MaximumCopies is not null ||
            request.ClearEndDate && request.EndDate is not null ||
            request.CaptionVariations is { Count: 1 or > 20 })
            throw Refused("instagram_invalid_recycling");

        var body = new Dictionary<string, object?>();
        if (request.Enabled is { } enabled) body["enabled"] = enabled;
        if (request.Gap is { } gap) body["gap"] = gap;
        if (request.Interval is { } interval) body["gapFreq"] = interval.ToString().ToLowerInvariant();
        if (request.StartDate is { } start) body["startDate"] = start.UtcDateTime;
        if (request.EndDate is { } end) body["expireDate"] = end.UtcDateTime;
        if (request.MaximumCopies is { } count) body["expireCount"] = count;
        if (request.CaptionVariations is { } captions) body["contentVariations"] = captions;
        if (request.ClearMaximumCopies) body["expireCount"] = JsonSerializer.SerializeToElement<object?>(null);
        if (request.ClearEndDate) body["expireDate"] = JsonSerializer.SerializeToElement<object?>(null);
        return body;
    }

    private static string QueuePath(string profileId, string? queueId = null) =>
        $"/profiles/{Escape(profileId)}/queues" + (queueId is null ? "" : $"/{Escape(queueId)}");

    private static object QueueSlot(InstagramQueueSlot slot) => new
    {
        dayOfWeek = (int)slot.Day,
        time = slot.Time.ToString("HH:mm", CultureInfo.InvariantCulture)
    };

    private static Dictionary<string, object?> QueuePatch(InstagramQueueChanges request)
    {
        if (request.ClearDescription && request.Description is not null)
            throw Refused("instagram_invalid_queue_description");
        var body = new Dictionary<string, object?>();
        if (request.Name is { } name) body["name"] = name;
        if (request.TimeZone is { } timezone) body["timezone"] = timezone;
        if (request.Slots is { } slots) body["slots"] = slots.Select(QueueSlot);
        if (request.Active is { } active) body["active"] = active;
        if (request.Description is { } description) body["description"] = description;
        if (request.ClearDescription) body["description"] = JsonSerializer.SerializeToElement<object?>(null);
        if (request.MakeDefault) body["isDefault"] = true;
        return body;
    }

    // Zernio: sendMessage — POST /messages. Sends Instagram text/media, quick replies, buttons, carousel, own-media share or heart sticker.
    // Use: the existing bound operating-plane command; sharedMediaId and sticker are standalone body shapes, Meta enforces media ownership.
    // HUMAN_AGENT is only for human replies within Meta's window, never automated sends.
    // Ref: https://docs.zernio.com/messages/send-inbox-message — operationId=sendMessage
    private static object MessageBody(string? conversationId, string? accountId, string? platformConversationId,
        string text, string? attachmentUrl, string? attachmentType, InstagramMessageOptions? options)
    {
        var interactive = options?.Interactive;
        var cards = options?.Cards;
        if (options?.SharedMediaId is { } mediaId && (string.IsNullOrWhiteSpace(mediaId) || !mediaId.All(char.IsAsciiDigit)) ||
            options is { HeartSticker: true, SharedMediaId: not null } ||
            (options?.SharedMediaId is not null || options?.HeartSticker == true) &&
                (!string.IsNullOrEmpty(text) || attachmentUrl is not null || attachmentType is not null ||
                 options.AttachmentName is not null || interactive is not null || cards is not null))
            throw Refused("instagram_invalid_message_body");
        ValidateInteractive(interactive);
        if (cards is { Count: < 1 or > 10 } || cards is not null && interactive?.Buttons is not null ||
            interactive?.Buttons is not null && (string.IsNullOrWhiteSpace(text) || text.Length > 640))
            throw Refused("instagram_invalid_message_template");
        if (cards is not null)
        {
            foreach (var card in cards)
            {
                if (card.Title.Length is < 1 or > 80 || card.Subtitle?.Length > 80)
                    throw Refused("instagram_invalid_message_template");
                ValidateInteractive(new(Buttons: card.Buttons));
            }
        }
        return new
        {
            conversationId,
            accountId,
            platformConversationId,
            message = string.IsNullOrEmpty(text) ? null : text,
            attachmentUrl,
            attachmentType,
            attachmentName = options?.AttachmentName,
            sharedMediaId = options?.SharedMediaId,
            sticker = options?.HeartSticker == true ? "like_heart" : null,
            quickReplies = interactive?.QuickReplies,
            buttons = interactive?.Buttons?.Select(Button),
            template = cards is null ? null : new
            {
                type = "generic",
                elements = cards.Select(card => new { card.Title, card.Subtitle, card.ImageUrl, buttons = card.Buttons?.Select(Button) })
            },
            messagingType = options?.HumanAgent == true ? "MESSAGE_TAG" : null,
            messageTag = options?.HumanAgent == true ? "HUMAN_AGENT" : null
        };
    }

    private static object PrivateReplyBody(PrivateReply reply)
    {
        ValidateInteractive(reply.Interactive);
        return new { text = reply.Text, quickReplies = reply.Interactive?.QuickReplies, buttons = reply.Interactive?.Buttons?.Select(Button) };
    }

    // Zernio: updateMessagingProfile — PATCH /accounts/{accountId}/messaging-profile. Updates localized Meta menus.
    // Use: preserve native menu surface/empty-button/webview options; extensions require the Meta Page domain allowlist.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updateMessagingProfile
    private static Dictionary<string, object?> MessagingProfileBody(UpdateMessagingProfileSettings settings)
    {
        if (settings.ClearMenu && settings.Menu is not null ||
            settings.ClearIceBreakers && settings.IceBreakers is not null ||
            settings.Menu is { } entries && (entries.Count == 0 ||
                entries.Any(entry => entry is null || string.IsNullOrWhiteSpace(entry.Locale) ||
                    entry.Buttons is not { Count: <= 20 } || entry.Buttons.Any(button => !ValidMenuButton(button)) ||
                    entry.DisabledSurfaces?.Any(string.IsNullOrWhiteSpace) == true) ||
                entries.Select(entry => entry.Locale).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Count) ||
            settings.IceBreakers is { } iceBreakers && (iceBreakers.Count is < 1 or > 4 ||
                iceBreakers.Any(item => item is null || string.IsNullOrWhiteSpace(item.Question) || item.Question.Length > 80 ||
                    string.IsNullOrWhiteSpace(item.Payload) || item.Payload.Length > 1000)))
            throw Refused("instagram_invalid_messaging_profile");

        var patch = new Dictionary<string, object?>();
        if (settings.ClearMenu)
            patch["menu"] = JsonSerializer.SerializeToElement<object?>(null);
        if (settings.ClearIceBreakers)
            patch["iceBreakers"] = JsonSerializer.SerializeToElement<object?>(null);
        if (settings.Menu is { } menu)
            patch["menu"] = menu.Select(item => new
            {
                item.Locale,
                item.ComposerInputDisabled,
                item.DisabledSurfaces,
                buttons = item.Buttons.Select(button => new
                {
                    type = button.Type == InstagramMessageButtonType.Link ? "web_url" : "postback",
                    button.Title,
                    button.Url,
                    button.Payload,
                    webviewHeightRatio = button.WebviewHeight?.ToString().ToLowerInvariant(),
                    button.MessengerExtensions,
                    button.FallbackUrl,
                    webviewShareButton = button.HideWebviewShareButton ? "hide" : null
                })
            });
        if (settings.IceBreakers is { } questions)
            patch["iceBreakers"] = new[] { new { locale = "default", questions } };
        return patch;
    }

    private static bool ValidMenuButton(InstagramMenuButton? button) =>
        button is not null && !string.IsNullOrWhiteSpace(button.Title) && button.Title.Length <= 30 && (button.Type switch
        {
            InstagramMessageButtonType.Link => button.Payload is null &&
                Uri.TryCreate(button.Url, UriKind.Absolute, out var url) && url.Scheme is "https" or "http" && url.UserInfo.Length == 0 &&
                (button.WebviewHeight is null || Enum.IsDefined(button.WebviewHeight.Value)) &&
                (button.FallbackUrl is null || button.MessengerExtensions == true &&
                    Uri.TryCreate(button.FallbackUrl, UriKind.Absolute, out var fallback) && fallback.Scheme is "https" or "http" && fallback.UserInfo.Length == 0),
            InstagramMessageButtonType.Postback => button.Url is null && button.WebviewHeight is null &&
                button.MessengerExtensions is null && button.FallbackUrl is null && !button.HideWebviewShareButton &&
                !string.IsNullOrWhiteSpace(button.Payload) && button.Payload.Length <= 1000,
            _ => false
        });

    private static void ValidateInteractive(InstagramInteractiveMessage? interactive)
    {
        if (interactive is null)
            return;
        var quickReplies = interactive.QuickReplies;
        var buttons = interactive.Buttons;
        if (quickReplies is not null && buttons is not null ||
            quickReplies is { Count: < 1 or > 13 } || buttons is { Count: < 1 or > 3 })
            throw Refused("instagram_invalid_interactive_message");
        if (quickReplies?.Any(reply => reply.Title.Length is < 1 or > 20 || string.IsNullOrWhiteSpace(reply.Payload)) == true ||
            buttons?.Any(button => button.Title.Length is < 1 or > 20 || (button.Type switch
            {
                InstagramMessageButtonType.Link => string.IsNullOrWhiteSpace(button.Url) || button.Payload is not null,
                InstagramMessageButtonType.Postback => string.IsNullOrWhiteSpace(button.Payload) || button.Url is not null,
                _ => true
            })) == true)
            throw Refused("instagram_invalid_interactive_message");
    }

    private static object Button(InstagramMessageButton button) => new
    {
        type = button.Type == InstagramMessageButtonType.Link ? "url" : "postback",
        button.Title,
        button.Url,
        button.Payload
    };
}
