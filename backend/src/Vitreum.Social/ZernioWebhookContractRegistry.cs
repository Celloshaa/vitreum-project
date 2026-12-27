using System.Text.Json;
using System.Text.Json.Serialization;
using Volo.Abp.EventBus.Distributed;

namespace Vitreum.Social;

internal enum WebhookFieldPurpose { Canonical, TransportOnly, Drop }

[AttributeUsage(AttributeTargets.Property)]
internal sealed class WebhookFieldAttribute(WebhookFieldPurpose purpose, string? reason = null) : Attribute
{
    public WebhookFieldPurpose Purpose { get; } = purpose;
    public string? Reason { get; } = reason;
}

internal sealed record ZernioWebhookContractEntry(
    Type DeliveryType, Type EventType,
    Func<IDistributedEventBus, SocialInboundEvent, SocialEventContext, Task> Dispatch);

internal static class ZernioWebhookContractRegistry
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false
    };

    internal static IReadOnlyDictionary<string, ZernioWebhookContractEntry> Events { get; } =
        new Dictionary<string, ZernioWebhookContractEntry>(StringComparer.Ordinal)
        {
            ["message.received"] = Map<MessageDelivery, SocialMessageReceivedEto>((d, c, r) =>
                new(c.TenantId, c.AccountBindingId, r.Provider, c.DeliveryId,
                    Required(d.Message.ConversationId), Required(d.Message.PlatformMessageId),
                    Required(d.Message.Sender.Id), d.Message.Text, d.Message.SentAt.ToUniversalTime(),
                    r.Historical, !r.Historical && d.Message.Direction == "incoming" && d.Metadata?.Standby != true,
                    Transcript: d.Metadata?.Transcript,
                    QuotedMessageId: d.Metadata?.QuotedMessage?.PlatformMessageId ?? d.Metadata?.QuotedMessageId,
                    CounterpartyId: d.Conversation.ParticipantId,
                    Outgoing: !string.Equals(d.Message.Direction, "incoming", StringComparison.OrdinalIgnoreCase))),
            ["message.sent"] = Map<MessageSentDelivery, SocialMessageLifecycleEto>((d, c, _) =>
                Message(c, d.Message.ConversationId, d.Message.PlatformMessageId, SocialMessageChange.Sent, d.Message.SentAt)),
            ["message.edited"] = Map<MessageEditedDelivery, SocialMessageLifecycleEto>((d, c, _) =>
                Message(c, d.Message.ConversationId, d.Message.PlatformMessageId, SocialMessageChange.Edited, d.EditedAt, d.Message.Text)),
            ["message.deleted"] = Map<MessageDeletedDelivery, SocialMessageLifecycleEto>((d, c, _) =>
                Message(c, d.Message.ConversationId, d.Message.PlatformMessageId, SocialMessageChange.Deleted, d.DeletedAt)),
            ["message.read"] = Map<MessageDeliveryStatusDelivery, SocialMessageLifecycleEto>((d, c, _) =>
                Message(c, d.Message.ConversationId, d.Message.PlatformMessageId, SocialMessageChange.Read, d.StatusAt)),
            ["comment.received"] = Map<CommentDelivery, SocialCommentReceivedEto>((d, c, r) =>
                new(c, Required(d.Comment.Id), Required(d.Comment.PlatformPostId), Required(d.Comment.Author.Id),
                    d.Comment.Text, d.Comment.CreatedAt.ToUniversalTime(), d.Comment.Author.IsOwnAccount == true,
                    r.Historical, !r.Historical && d.Comment.Author.IsOwnAccount != true, d.Comment.ParentCommentId)),
            ["mention.received"] = Map<MentionDelivery, SocialMentionReceivedEto>((d, c, _) =>
                new(c, Required(d.Mention.Id), d.Mention.MediaId, d.Mention.CommentId, d.Mention.AuthorUrn,
                    d.Mention.Content, d.Mention.PublishedAt.ToUniversalTime())),
            ["reaction.received"] = Map<ReactionDelivery, SocialReactionReceivedEto>((d, c, _) =>
                new(c, Required(d.Reaction.PlatformMessageId), Required(d.Conversation.Id),
                    Required(d.Reaction.Sender.Id), d.Reaction.Emoji,
                    d.Reaction.Action switch
                    {
                        "removed" => true,
                        "added" => false,
                        _ => throw new JsonException()
                    }, d.Reaction.ReactedAt.ToUniversalTime())),
            ["referral.received"] = Map<ReferralDelivery, SocialReferralReceivedEto>((d, c, _) =>
                new(c, Required(d.Conversation.Id), Required(d.Sender.Id), d.Referral.Ref, d.Referral.Source, c.GeneratedAt)),
            ["conversation.started"] = Map<ConversationStartedDelivery, SocialConversationEventEto>((d, c, _) =>
                new(c, Required(d.Conversation.PlatformConversationId), d.Conversation.ParticipantId,
                    SocialConversationChange.Started, null, d.StartedAt.ToUniversalTime())),
            ["conversation.control_changed"] = Map<ConversationControlChangedDelivery, SocialConversationEventEto>((d, c, _) =>
                new(c, Required(d.Conversation.PlatformConversationId), d.Conversation.ParticipantId,
                    SocialConversationChange.ControlChanged, Required(d.Control.Owner), d.ChangedAt.ToUniversalTime())),
            ["account.connected"] = Map<AccountConnectedDelivery, SocialAccountEventEto>((d, c, _) =>
                new(c, d.Account.Reconnected == true ? SocialAccountChange.Reconnected : SocialAccountChange.Connected, d.Account.Username)),
            ["account.disconnected"] = Map<AccountDisconnectedDelivery, SocialAccountEventEto>((d, c, _) => new(c, SocialAccountChange.Disconnected, d.Account.Username)),
            ["account.restricted"] = Map<AccountRestrictedDelivery, SocialAccountEventEto>((d, c, _) => new(c, SocialAccountChange.Restricted, d.Account.Username)),
            ["account.recovered"] = Map<AccountRecoveredDelivery, SocialAccountEventEto>((d, c, _) => new(c, SocialAccountChange.Recovered, d.Account.Username)),
            ["account.permissions_changed"] = Map<AccountPermissionsChangedDelivery, SocialAccountEventEto>((d, c, _) => new(c, SocialAccountChange.PermissionsChanged, d.Account.Username)),
            ["account.ads.initial_sync_completed"] = Map<AccountAdsInitialSyncCompletedDelivery, SocialAccountEventEto>((_, c, _) => new(c, SocialAccountChange.AdsInitialSyncCompleted)),
            ["account.ads.sync_failed"] = Map<AccountAdsSyncFailedDelivery, SocialAccountEventEto>((_, c, _) => new(c, SocialAccountChange.AdsSyncFailed)),
            ["account.ads.sync_recovered"] = Map<AccountAdsSyncRecoveredDelivery, SocialAccountEventEto>((_, c, _) => new(c, SocialAccountChange.AdsSyncRecovered)),
            ["post.scheduled"] = Post(SocialPublishingChange.Scheduled),
            ["post.pending_approval"] = Post(SocialPublishingChange.PendingApproval),
            ["post.published"] = Post(SocialPublishingChange.Published),
            ["post.partial"] = Post(SocialPublishingChange.Partial),
            ["post.failed"] = Post(SocialPublishingChange.Failed),
            ["post.cancelled"] = Post(SocialPublishingChange.Cancelled),
            ["post.recycled"] = Post(SocialPublishingChange.Recycled),
            ["post.authenticity_changed"] = Map<PostAuthenticityChangedDelivery, SocialPublishingEventEto>((d, c, _) =>
                new(c, Required(d.Post.Id), Required(d.Post.PlatformPostId), SocialPublishingChange.AuthenticityChanged)),
            ["post.platform.published"] = PostPlatform(SocialPublishingChange.PlatformPublished),
            ["post.platform.failed"] = PostPlatform(SocialPublishingChange.PlatformFailed),
            ["post.platform.deleted"] = PostPlatform(SocialPublishingChange.PlatformDeleted),
            ["post.external.created"] = ExternalPost(SocialPublishingChange.ExternalCreated),
            ["post.external.updated"] = ExternalPost(SocialPublishingChange.ExternalUpdated),
            ["post.external.deleted"] = ExternalPost(SocialPublishingChange.ExternalDeleted),
            ["post.tracking_completed"] = Map<PostTrackingCompletedDelivery, SocialPublishingEventEto>((d, c, _) =>
                new(c, Required(d.Post.Id), Required(d.Post.PlatformPostId), SocialPublishingChange.TrackingCompleted)),
            ["analytics.synced"] = Map<AnalyticsSyncedDelivery, SocialAnalyticsEventEto>((d, c, _) =>
                new(c, d.Sync.SyncedAt.ToUniversalTime(), d.Sync.PostsUpdated))
        };

    internal static IReadOnlyDictionary<string, (Type Delivery, string Reason)> QuarantineContracts { get; } =
        new Dictionary<string, (Type, string)>(StringComparer.Ordinal)
        {
            ["sequence.enrolled"] = (typeof(SequenceEnrollmentDelivery), "provider_account_binding_unproven"),
            ["sequence.exited"] = (typeof(SequenceEnrollmentDelivery), "provider_account_binding_unproven"),
            ["workflow.run.started"] = (typeof(WorkflowRunDelivery), "provider_account_binding_unproven"),
            ["workflow.run.completed"] = (typeof(WorkflowRunDelivery), "provider_account_binding_unproven"),
            ["workflow.run.failed"] = (typeof(WorkflowRunDelivery), "provider_account_binding_unproven"),
            ["webhook.test"] = (typeof(WebhookProbeDelivery), "provider_transport_probe")
        };

    internal static string QuarantineReason(string name, ReadOnlySpan<byte> delivery)
    {
        if (!QuarantineContracts.TryGetValue(name, out var contract))
            return "unsupported_provider_event";
        try
        {
            return JsonSerializer.Deserialize(delivery, contract.Delivery, WireOptions) is not null
                ? contract.Reason : "provider_schema_drift";
        }
        catch (JsonException)
        {
            return "provider_schema_drift";
        }
    }

    internal static MessageDeliveryStatusDelivery ReadMessageStatus(SocialInboundEvent receipt)
    {
        var delivery = JsonSerializer.Deserialize<MessageDeliveryStatusDelivery>(
            receipt.PayloadBody ?? throw new JsonException(),
            WireOptions) ?? throw new JsonException();
        if (delivery.Event != receipt.EventType["social.".Length..] || delivery.Id != receipt.ProviderEventId)
        {
            throw new JsonException();
        }

        return delivery;
    }

    private static ZernioWebhookContractEntry Map<TDelivery, TEvent>(
        Func<TDelivery, SocialEventContext, SocialInboundEvent, TEvent> map)
        where TDelivery : ZernioWebhookDelivery
        where TEvent : class =>
        new(typeof(TDelivery), typeof(TEvent), (bus, receipt, context) =>
        {
            var delivery = JsonSerializer.Deserialize<TDelivery>(receipt.PayloadBody ?? throw new JsonException(), WireOptions)
                ?? throw new JsonException();
            var providerName = receipt.EventType["social.".Length..];
            if (delivery.Event != providerName || delivery.Id != receipt.ProviderEventId)
            {
                throw new JsonException();
            }

            if (delivery.Test == true)
            {
                return Task.CompletedTask;
            }

            var canonical = map(delivery, context with { GeneratedAt = delivery.Timestamp.ToUniversalTime() }, receipt);
            return bus.PublishAsync(canonical);
        });

    private static ZernioWebhookContractEntry Post(SocialPublishingChange change) =>
        Map<PostDelivery, SocialPublishingEventEto>((d, c, _) => new(c, Required(d.Post.Id), null, change));

    private static ZernioWebhookContractEntry PostPlatform(SocialPublishingChange change) =>
        Map<PostPlatformDelivery, SocialPublishingEventEto>((d, c, _) =>
            new(c, Required(d.Post.Id), d.Platform.PlatformPostId, change));

    private static ZernioWebhookContractEntry ExternalPost(SocialPublishingChange change) =>
        Map<ExternalPostDelivery, SocialPublishingEventEto>((d, c, _) => new(c, Required(d.Post.Id), null, change));

    private static SocialMessageLifecycleEto Message(
        SocialEventContext context, string conversationId, string messageId, SocialMessageChange change, DateTimeOffset occurredAt, string? editedText = null) =>
        new(context, Required(conversationId), Required(messageId), change, occurredAt.ToUniversalTime(), editedText);

    private static string Required(string value) =>
        string.IsNullOrWhiteSpace(value) ? throw new JsonException() : value;
}
