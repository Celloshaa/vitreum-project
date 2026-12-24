using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitreum.Social;

// Wire contracts for the Zernio v1 webhook surface.
internal abstract record ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required string Event { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required DateTimeOffset Timestamp { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public WebhookProfile[]? Profiles { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public bool? Test { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The delivery flag does not change domain identity.")] public bool? Truncated { get; init; }
}

// Workflow and sequence deliveries carry profile, run and contact references but no platform account identity.
internal sealed record WorkflowRunDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookNamedReference Workflow { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookWorkflowExecution Execution { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookObjectReference? Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookObjectReference? Contact { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookWorkflowTrigger Trigger { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public string? Error { get; init; }
}

internal sealed record SequenceEnrollmentDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookNamedReference Sequence { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookObjectReference Contact { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required WebhookObjectReference Enrollment { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public string? ExitReason { get; init; }
}

internal sealed record WebhookNamedReference(
    [property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Id,
    [property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Name);
internal sealed record WebhookObjectReference([property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Id);
internal sealed record WebhookWorkflowExecution(
    [property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Id,
    [property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Status);
internal sealed record WebhookWorkflowTrigger(
    [property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Type,
    [property: WebhookField(WebhookFieldPurpose.TransportOnly)] string? Text);

internal sealed record WebhookProbeDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required string Event { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required string Message { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)] public required DateTimeOffset Timestamp { get; init; }
}

internal sealed record AccountConnectedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required AccountConnectedDeliveryAccount Account { get; init; }
}

internal sealed record AccountConnectedDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public bool? Reconnected { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ReplacedAccountId { get; init; }
}

internal sealed record AccountDisconnectedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required AccountDisconnectedDeliveryAccount Account { get; init; }
}

internal sealed record AccountDisconnectedDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string DisconnectionType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Reason { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ReasonCode { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ReconnectUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public AuthProviderError? ProviderError { get; init; }
}

internal sealed record AuthProviderError
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Error { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long[]? ErrorCodes { get; init; }
}

internal sealed record AccountRestrictedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required AccountRestrictedDeliveryAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountRestrictedDeliveryRestriction Restriction { get; init; }
}

internal sealed record AccountRestrictedDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
}

internal sealed record AccountRestrictedDeliveryRestriction
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Reason { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountRestrictedDeliveryRestrictionPlatformError? PlatformError { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long ConsecutiveFailures { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset Since { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string PostId { get; init; }
}

internal sealed record AccountRestrictedDeliveryRestrictionPlatformError
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Subcode { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Message { get; init; }
}

internal sealed record AccountRecoveredDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required AccountRecoveredDeliveryAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountRecoveredDeliveryRecovery Recovery { get; init; }
}

internal sealed record AccountRecoveredDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
}

internal sealed record AccountRecoveredDeliveryRecovery
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Reason { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset RestrictedSince { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset RecoveredAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string PostId { get; init; }
}

internal sealed record MessageDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required MessageDeliveryMessage Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical, "Standby controls action eligibility.")]
    public MessageDeliveryMetadata? Metadata { get; init; }
}

internal sealed record MessageDeliveryMessage
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string ConversationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformMessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Direction { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string? Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required MessageDeliveryMessageAttachmentsItem[] Attachments { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required MessageDeliveryMessageSender Sender { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset SentAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool IsRead { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SentVia { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AutomationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? WorkflowId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ExecutionId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? BroadcastId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SequenceId { get; init; }
}

internal sealed record MessageDeliveryMessageAttachmentsItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? OriginalType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MimeType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? UnavailableReason { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMessageAttachmentsItemPayload? Payload { get; init; }
}

internal sealed record MessageDeliveryMessageAttachmentsItemPayload
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? Voice { get; init; }

    [WebhookField(WebhookFieldPurpose.Drop, "Media is fetched through the provider attachment endpoint.")]
    public string? Url { get; init; }
}

internal sealed record MessageDeliveryMessageSender
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Picture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PhoneNumber { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? BusinessScopedUserId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParentBusinessScopedUserId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? WhatsappUsername { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMessageSenderInstagramProfile? InstagramProfile { get; init; }
}

internal sealed record MessageDeliveryMessageSenderInstagramProfile
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsFollower { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsFollowing { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? FollowerCount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsVerified { get; init; }
}

internal sealed record InboxWebhookConversation
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string PlatformConversationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public string? ParticipantId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantUsername { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantPicture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
}

internal sealed record InboxWebhookAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public string? AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public string? ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PageId { get; init; }
}

internal sealed record MessageDeliveryMetadata
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public bool? Standby { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical, "Quoted message identity is preserved for grounded replies.")]
    public string? QuotedMessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical, "Quoted message identity is preserved for grounded replies.")]
    public MessageDeliveryMetadataQuotedMessage? QuotedMessage { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? QuickReplyPayload { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PostbackPayload { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PostbackTitle { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CallbackData { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? InteractiveType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? InteractiveId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ButtonPayload { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? FlowResponseJson { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement? FlowResponseData { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? NfmReplyName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataOrder? Order { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataReferredProduct? ReferredProduct { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? Forwarded { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? FrequentlyForwarded { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataLocation? Location { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement[]? Contacts { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactsOrigin { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataStoryReply? StoryReply { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsStoryMention { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataReferral? Referral { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataAd? Ad { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataUnsupported? Unsupported { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? NoRenderableContent { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? TiktokMessageType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Channel { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MessageType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ThreadId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? LanguageCode { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical, "Voice transcripts ground the automated reply.")]
    public string? Transcript { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MarkdownText { get; init; }
}

internal sealed record MessageDeliveryMetadataQuotedMessage
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical, "Quoted platform message identity is preserved for grounded replies.")]
    public string? PlatformMessageId { get; init; }
}

internal sealed record MessageDeliveryMetadataOrder
{
    [JsonPropertyName("catalog_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CatalogId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Text { get; init; }
    [JsonPropertyName("product_items")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataOrderProductItemsItem[]? ProductItems { get; init; }
}

internal sealed record MessageDeliveryMetadataOrderProductItemsItem
{
    [JsonPropertyName("product_retailer_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ProductRetailerId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Quantity { get; init; }
    [JsonPropertyName("item_price")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public double? ItemPrice { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Currency { get; init; }
}

internal sealed record MessageDeliveryMetadataReferredProduct
{
    [JsonPropertyName("catalog_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CatalogId { get; init; }
    [JsonPropertyName("product_retailer_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ProductRetailerId { get; init; }
}

internal sealed record MessageDeliveryMetadataLocation
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public double? Latitude { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public double? Longitude { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Address { get; init; }
}

internal sealed record MessageDeliveryMetadataStoryReply
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string StoryId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? StoryUrl { get; init; }
}

internal sealed record MessageDeliveryMetadataReferral
{
    [JsonPropertyName("ctwa_clid")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaClid { get; init; }
    [JsonPropertyName("source_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SourceId { get; init; }
    [JsonPropertyName("source_type")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SourceType { get; init; }
    [JsonPropertyName("source_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SourceUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Headline { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Body { get; init; }
    [JsonPropertyName("media_type")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MediaType { get; init; }
    [JsonPropertyName("image_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ImageUrl { get; init; }
    [JsonPropertyName("video_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? VideoUrl { get; init; }
    [JsonPropertyName("thumbnail_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ThumbnailUrl { get; init; }
    [JsonPropertyName("welcome_message")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataReferralWelcomeMessage? WelcomeMessage { get; init; }
    [JsonPropertyName("ad_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AdId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Ref { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Source { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Type { get; init; }
    [JsonPropertyName("referer_uri")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? RefererUri { get; init; }
    [JsonPropertyName("ads_context_data")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryMetadataReferralAdsContextData? AdsContextData { get; init; }
}

internal sealed record MessageDeliveryMetadataReferralWelcomeMessage
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Text { get; init; }
}

internal sealed record MessageDeliveryMetadataReferralAdsContextData
{
    [JsonPropertyName("ad_title")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AdTitle { get; init; }
    [JsonPropertyName("photo_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PhotoUrl { get; init; }
    [JsonPropertyName("video_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? VideoUrl { get; init; }
    [JsonPropertyName("post_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PostId { get; init; }
    [JsonPropertyName("product_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ProductId { get; init; }
    [JsonPropertyName("flow_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? FlowId { get; init; }
}

internal sealed record MessageDeliveryMetadataAd
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool Synced { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? CampaignId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? CampaignName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdSetId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdSetName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdAccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdAccountName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool? IsExternal { get; init; }
}

internal sealed record MessageDeliveryMetadataUnsupported
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Title { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Details { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Type { get; init; }
}

internal sealed record MessageSentDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required MessageSentDeliveryMessage Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public WhatsAppMessagePricing? Pricing { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public WhatsAppBillingConversation? BillingConversation { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageSentDeliveryMetadata? Metadata { get; init; }
}

internal sealed record MessageSentDeliveryMessage
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string ConversationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformMessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Direction { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required MessageSentDeliveryMessageAttachmentsItem[] Attachments { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required MessageSentDeliveryMessageSender Sender { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset SentAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool IsRead { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Source { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SentVia { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AutomationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? WorkflowId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ExecutionId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? BroadcastId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? SequenceId { get; init; }
}

internal sealed record MessageSentDeliveryMessageAttachmentsItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? OriginalType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement? Payload { get; init; }
}

internal sealed record MessageSentDeliveryMessageSender
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Picture { get; init; }
}

internal sealed record WhatsAppMessagePricing
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool? Billable { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? PricingModel { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Category { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Type { get; init; }
}

internal sealed record WhatsAppBillingConversation
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset? ExpiresAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? OriginType { get; init; }
}

internal sealed record MessageSentDeliveryMetadata
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? TemplateName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? TemplateLanguage { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageSentDeliveryMetadataTemplateHeader? TemplateHeader { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? TemplateFooter { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageSentDeliveryMetadataTemplateButtonsItem[]? TemplateButtons { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageSentDeliveryMetadataUnsupported? Unsupported { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? NoRenderableContent { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageSentDeliveryMetadataStoryReply? StoryReply { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement? MetaInteractive { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageSentDeliveryMetadataLocation? Location { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement[]? Contacts { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? QuotedMessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ThreadTs { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? TiktokMessageType { get; init; }
}

internal sealed record MessageSentDeliveryMetadataTemplateHeader
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Format { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MediaUrl { get; init; }
}

internal sealed record MessageSentDeliveryMetadataTemplateButtonsItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PhoneNumber { get; init; }
}

internal sealed record MessageSentDeliveryMetadataUnsupported
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Title { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Details { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Type { get; init; }
}

internal sealed record MessageSentDeliveryMetadataStoryReply
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string StoryId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? StoryUrl { get; init; }
}

internal sealed record MessageSentDeliveryMetadataLocation
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public double? Latitude { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public double? Longitude { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Address { get; init; }
}

internal sealed record MessageEditedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookMessage Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required InboxMessageEditHistoryEntry[] EditHistory { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long EditCount { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset EditedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
}

internal sealed record InboxWebhookMessage
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string ConversationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformMessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Direction { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string? Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required InboxWebhookMessageAttachmentsItem[] Attachments { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required InboxWebhookMessageSender Sender { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset SentAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool IsRead { get; init; }
}

internal sealed record InboxWebhookMessageAttachmentsItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public InboxWebhookMessageAttachmentsItemPayload? Payload { get; init; }
}

internal sealed record InboxWebhookMessageAttachmentsItemPayload
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? Voice { get; init; }
}

internal sealed record InboxWebhookMessageSender
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Picture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PhoneNumber { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? BusinessScopedUserId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParentBusinessScopedUserId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? WhatsappUsername { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public InboxWebhookMessageSenderInstagramProfile? InstagramProfile { get; init; }
}

internal sealed record InboxWebhookMessageSenderInstagramProfile
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsFollower { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsFollowing { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? FollowerCount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsVerified { get; init; }
}

internal sealed record InboxMessageEditHistoryEntry
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required InboxMessageEditAttachment[] Attachments { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset EditedAt { get; init; }
}

internal sealed record InboxMessageEditAttachment
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement? Payload { get; init; }
}

internal sealed record MessageDeletedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookMessage Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset DeletedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
}

internal sealed record MessageDeliveryStatusDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookMessage Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset StatusAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public MessageDeliveryStatusDeliveryError? Error { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public WhatsAppMessagePricing? Pricing { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public WhatsAppBillingConversation? BillingConversation { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
}

internal sealed record MessageDeliveryStatusDeliveryError
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Title { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Message { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Details { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Href { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Explanation { get; init; }
}

internal sealed record ReactionDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ReactionDeliveryReaction Reaction { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
}

internal sealed record ReactionDeliveryReaction
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Emoji { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Action { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformMessageId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ReactionDeliveryReactionSender Sender { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset ReactedAt { get; init; }
}

internal sealed record ReactionDeliveryReactionSender
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Picture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PhoneNumber { get; init; }
}

internal sealed record ReferralDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ReferralDeliveryReferral Referral { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ReferralDeliverySender Sender { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
}

internal sealed record ReferralDeliveryReferral
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public string? Ref { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public string? Source { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Type { get; init; }
    [JsonPropertyName("referer_uri")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? RefererUri { get; init; }
    [JsonPropertyName("ad_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AdId { get; init; }
    [JsonPropertyName("ads_context_data")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public ReferralDeliveryReferralAdsContextData? AdsContextData { get; init; }
}

internal sealed record ReferralDeliveryReferralAdsContextData
{
    [JsonPropertyName("ad_title")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AdTitle { get; init; }
    [JsonPropertyName("photo_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PhotoUrl { get; init; }
    [JsonPropertyName("video_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? VideoUrl { get; init; }
    [JsonPropertyName("post_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PostId { get; init; }
    [JsonPropertyName("product_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ProductId { get; init; }
    [JsonPropertyName("flow_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? FlowId { get; init; }
}

internal sealed record ReferralDeliverySender
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
}

internal sealed record CommentDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required CommentDeliveryComment Comment { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required CommentDeliveryPost Post { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required CommentDeliveryAccount Account { get; init; }
}

internal sealed record CommentDeliveryComment
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? PostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Text { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required CommentDeliveryCommentAuthor Author { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset CreatedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool IsReply { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? ParentCommentId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsLive { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public CommentDeliveryCommentAd? Ad { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public CommentDeliveryCommentAttachment? Attachment { get; init; }
}

internal sealed record CommentDeliveryCommentAuthor
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Picture { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public bool? IsOwnAccount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public CommentDeliveryCommentAuthorInstagramProfile? InstagramProfile { get; init; }
}

internal sealed record CommentDeliveryCommentAuthorInstagramProfile
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsFollower { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsFollowing { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? FollowerCount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsVerified { get; init; }
}

internal sealed record CommentDeliveryCommentAd
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Title { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? OriginalMediaId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PromotionStatus { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsDarkPost { get; init; }
}

internal sealed record CommentDeliveryCommentAttachment
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ImageUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Url { get; init; }
}

internal sealed record CommentDeliveryPost
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Content { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? ImageUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Permalink { get; init; }
}

internal sealed record CommentDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public string? AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
}

internal sealed record MentionDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required MentionDeliveryMention Mention { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required MentionDeliveryAccount Account { get; init; }
}

internal sealed record MentionDeliveryMention
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string? MediaId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? PostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string? CommentId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string? Content { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Permalink { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string? AuthorUrn { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AuthorName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AuthorUsername { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AuthorPicture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string OrganizationalEntity { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset PublishedAt { get; init; }
}

internal sealed record MentionDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public string? AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
}

internal sealed record ConversationStartedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ConversationStartedDeliveryConversation Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset StartedAt { get; init; }
}

internal sealed record ConversationStartedDeliveryConversation
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformConversationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public string? ParticipantId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ParticipantName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantUsername { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantPicture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public InboxConversationAdMetadata? Metadata { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required ConversationAdAttribution? AdAttribution { get; init; }
}

internal sealed record InboxConversationAdMetadata
{
    [JsonPropertyName("ctwa_clid")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaClid { get; init; }
    [JsonPropertyName("ctwa_source_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaSourceId { get; init; }
    [JsonPropertyName("ctwa_source_type")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaSourceType { get; init; }
    [JsonPropertyName("ctwa_source_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaSourceUrl { get; init; }
    [JsonPropertyName("ctwa_headline")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaHeadline { get; init; }
    [JsonPropertyName("ctwa_body")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaBody { get; init; }
    [JsonPropertyName("ctwa_media_type")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaMediaType { get; init; }
    [JsonPropertyName("ctwa_image_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaImageUrl { get; init; }
    [JsonPropertyName("ctwa_video_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaVideoUrl { get; init; }
    [JsonPropertyName("ctwa_thumbnail_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaThumbnailUrl { get; init; }
    [JsonPropertyName("ctwa_captured_at")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? CtwaCapturedAt { get; init; }
    [JsonPropertyName("ctwa_message_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? CtwaMessageId { get; init; }
    [JsonPropertyName("meta_ad_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdId { get; init; }
    [JsonPropertyName("meta_ad_source")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdSource { get; init; }
    [JsonPropertyName("meta_ad_type")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdType { get; init; }
    [JsonPropertyName("meta_ad_ref")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdRef { get; init; }
    [JsonPropertyName("meta_ad_title")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdTitle { get; init; }
    [JsonPropertyName("meta_ad_photo_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdPhotoUrl { get; init; }
    [JsonPropertyName("meta_ad_video_url")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdVideoUrl { get; init; }
    [JsonPropertyName("meta_ad_post_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdPostId { get; init; }
    [JsonPropertyName("meta_ad_product_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdProductId { get; init; }
    [JsonPropertyName("meta_ad_flow_id")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MetaAdFlowId { get; init; }
    [JsonPropertyName("meta_ad_captured_at")]
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? MetaAdCapturedAt { get; init; }
}

internal sealed record ConversationAdAttribution
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool Synced { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? CampaignId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? CampaignName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdSetId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdSetName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdAccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? AdAccountName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required bool? IsExternal { get; init; }
}

internal sealed record ConversationControlChangedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required InboxWebhookConversationDetail Conversation { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required InboxWebhookAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ConversationControlChangedDeliveryControl Control { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset ChangedAt { get; init; }
}

internal sealed record InboxWebhookConversationDetail
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformConversationId { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public string? ParticipantId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ParticipantName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantUsername { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ParticipantPicture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ContactId { get; init; }
}

internal sealed record ConversationControlChangedDeliveryControl
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Owner { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? PreviousOwner { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? OwnerAppId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Metadata { get; init; }
}

internal sealed record PostDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required PostDeliveryPost Post { get; init; }
}

internal sealed record PostDeliveryPost
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Content { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? ContentNotRetained { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset ScheduledFor { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? PublishedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required PostDeliveryPostPlatformsItem[] Platforms { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement? Metadata { get; init; }
}

internal sealed record PostDeliveryPostPlatformsItem
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public string? AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PublishedUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Error { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorCategory { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorSource { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public PostPlatformError? PlatformError { get; init; }
}

internal sealed record PostPlatformError
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public long? Subcode { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Message { get; init; }
}

internal sealed record PostPlatformDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required PostPlatformDeliveryPost Post { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostPlatformDeliveryPlatform Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required PostPlatformDeliveryAccount Account { get; init; }
}

internal sealed record PostPlatformDeliveryPost
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Content { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset ScheduledFor { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? PublishedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostPlatformDeliveryPostPlatformsItem[] Platforms { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "Provider-defined open object has no domain consumer.")]
    public JsonElement? Metadata { get; init; }
}

internal sealed record PostPlatformDeliveryPostPlatformsItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PublishedUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Error { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorCategory { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorSource { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public PostPlatformError? PlatformError { get; init; }
}

internal sealed record PostPlatformDeliveryPlatform
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Name { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public string? PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PublishedUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Error { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorCategory { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorSource { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? DeletedAt { get; init; }
}

internal sealed record PostPlatformDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
}

internal sealed record ExternalPostDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required ExternalPostWebhookPost Post { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required ExternalPostDeliveryAccount Account { get; init; }
}

internal sealed record ExternalPostWebhookPost
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Content { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string MediaType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required ExternalPostMediaItem[] MediaItems { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? ThumbnailUrl { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset PublishedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MediaProductType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsAiGenerated { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public bool? IsSharedToFeed { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MediaAudioType { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? UpcomingStartAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Source { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public DateTimeOffset? DeletedAt { get; init; }
}

internal sealed record ExternalPostMediaItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Type { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Url { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Thumbnail { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? MediaStatus { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? UnavailableReason { get; init; }
}

internal sealed record ExternalPostDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public string? AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
}

internal sealed record PostTrackingCompletedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required PostTrackingCompletedDeliveryPost Post { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostTrackingCompletedDeliveryWindow Window { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostTrackingCompletedDeliveryFinal? Final { get; init; }
}

internal sealed record PostTrackingCompletedDeliveryPost
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required string PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ProfileId { get; init; }
}

internal sealed record PostTrackingCompletedDeliveryWindow
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset StartsAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset EndsAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset FinalReadAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string CompletionReason { get; init; }
}

internal sealed record PostTrackingCompletedDeliveryFinal
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Views { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Likes { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Comments { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Shares { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Saves { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset SyncedAt { get; init; }
}

internal sealed record AnalyticsSyncedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required AnalyticsSyncedDeliveryAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required AnalyticsSyncedDeliverySync Sync { get; init; }
}

internal sealed record AnalyticsSyncedDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
}

internal sealed record AnalyticsSyncedDeliverySync
{
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required DateTimeOffset SyncedAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Canonical)]
    public required long PostsUpdated { get; init; }
}

internal sealed record WebhookProfile
{
    [WebhookField(WebhookFieldPurpose.TransportOnly)]
    public required string Id { get; init; }

    [WebhookField(WebhookFieldPurpose.Drop, "The local account binding owns tenant identity.")]
    public required string? ExternalId { get; init; }
}

internal sealed record AccountPermissionsChangedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountPermissionsChangedDeliveryAccount Account { get; init; }
}

internal sealed record AccountPermissionsChangedDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? OauthAppId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string[] MissingScopeAreas { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Reason { get; init; }
}

internal sealed record PostAuthenticityChangedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostAuthenticityChangedDeliveryPost Post { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostAuthenticityChangedDeliveryAuthenticity Authenticity { get; init; }
}

internal sealed record PostAuthenticityChangedDeliveryPost
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Id { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string PlatformPostId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ProfileId { get; init; }
}

internal sealed record PostAuthenticityChangedDeliveryAuthenticity
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Score { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long PreviousScore { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required double Confidence { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required PostAuthenticityChangedDeliveryAuthenticityReasonsItem[] Reasons { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Version { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset ComputedAt { get; init; }
}

internal sealed record PostAuthenticityChangedDeliveryAuthenticityReasonsItem
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Code { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required double Weight { get; init; }
}

internal sealed record AccountAdsInitialSyncCompletedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountAdsInitialSyncCompletedDeliveryAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountAdsInitialSyncCompletedDeliverySync Sync { get; init; }
}

internal sealed record AccountAdsInitialSyncCompletedDeliveryAccount
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PlatformUserId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ProfilePicture { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? PlatformAdAccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string[]? PlatformAdAccountIds { get; init; }
}

internal sealed record AccountAdsInitialSyncCompletedDeliverySync
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Status { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long TotalAds { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Synced { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long Failed { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? Error { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorCode { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorSubcode { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? ErrorCategory { get; init; }
}

internal sealed record AccountAdsSyncFailedDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required WebhookAdsSyncAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required WebhookAdsSyncAdAccount AdAccount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountAdsSyncFailedDeliverySync Sync { get; init; }
}

internal sealed record WebhookAdsSyncAccount
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string AccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ProfileId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Platform { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Username { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public string? DisplayName { get; init; }
}

internal sealed record WebhookAdsSyncAdAccount
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string PlatformAdAccountId { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string? Name { get; init; }
}

internal sealed record AccountAdsSyncFailedDeliverySync
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset LastSuccessfulSyncAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required long FailureCount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string ErrorCategory { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required string Error { get; init; }
}

internal sealed record AccountAdsSyncRecoveredDelivery : ZernioWebhookDelivery
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required WebhookAdsSyncAccount Account { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required WebhookAdsSyncAdAccount AdAccount { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required AccountAdsSyncRecoveredDeliverySync Sync { get; init; }
}

internal sealed record AccountAdsSyncRecoveredDeliverySync
{
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset LastSuccessfulSyncAt { get; init; }
    [WebhookField(WebhookFieldPurpose.Drop, "The domain has no consumer for this snapshot field.")]
    public required DateTimeOffset FailingSince { get; init; }
}
