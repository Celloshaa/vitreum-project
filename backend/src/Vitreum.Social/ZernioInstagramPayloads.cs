using System.Text.Json;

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

    private static SocialProviderException Refused(string code) =>
        new(code, new(code, RefusedBeforeExecution: true));

    private static object PostBody(string accountId, string profileId, InstagramPost post)
    {
        var options = post.Options;
        if (options?.RequiresApproval == true && (post.ScheduledFor is null || options.IsDraft == true))
            throw Refused("instagram_post_review_requires_schedule");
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
            thumbOffset = options?.CoverFrameMilliseconds,
            thumbnailUrl = options?.CoverImageUrl,
            isAiGenerated = options?.IsAiGenerated,
            isPaidPartnership = options?.IsPaidPartnership,
            brandedContentSponsors = options?.BrandedContentSponsors,
            commentsEnabled = options?.CommentsEnabled,
            locationId = options?.LocationId
        };
        return new
        {
            profileId,
            content = post.Text,
            publishNow = post.ScheduledFor is null && options?.IsDraft != true && options?.RequiresApproval != true,
            scheduledFor = post.ScheduledFor,
            platforms = new[] { new { platform = "instagram", accountId, platformOptions } },
            title = options?.Title,
            isDraft = options?.IsDraft,
            requiresApproval = options?.RequiresApproval,
            timezone = options?.TimeZone,
            tags = options?.Tags,
            hashtags = options?.Hashtags,
            mentions = options?.Mentions,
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

    private static object MessageBody(string? conversationId, string? accountId, string? platformConversationId,
        string text, string? attachmentUrl, string? attachmentType, InstagramMessageOptions? options)
    {
        var interactive = options?.Interactive;
        var cards = options?.Cards;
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

    private static Dictionary<string, object?> MessagingProfileBody(UpdateMessagingProfileSettings settings)
    {
        if (settings.ClearMenu && settings.Menu is not null ||
            settings.ClearIceBreakers && settings.IceBreakers is not null ||
            settings.Menu is { Count: 0 } ||
            settings.IceBreakers is { Count: < 1 or > 4 })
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
                buttons = item.Buttons.Select(button => new
                {
                    type = button.Type == InstagramMessageButtonType.Link ? "web_url" : "postback",
                    button.Title,
                    button.Url,
                    button.Payload,
                    webviewHeightRatio = button.WebviewHeight?.ToString().ToLowerInvariant()
                })
            });
        if (settings.IceBreakers is { } questions)
            patch["iceBreakers"] = new[] { new { locale = "default", questions } };
        return patch;
    }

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
