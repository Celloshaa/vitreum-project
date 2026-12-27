namespace Vitreum.Social;

public sealed record SocialEventContext(
    Guid TenantId, Guid AccountBindingId, string DeliveryId, DateTimeOffset GeneratedAt);

public sealed record SocialCommentReceivedEto(
    SocialEventContext Context, string CommentId, string PlatformPostId, string ActorId,
    string Text, DateTimeOffset CreatedAt, bool IsOwnAccount,
    bool Historical = false, bool Actionable = true, string? ParentCommentId = null);

public sealed record SocialMentionReceivedEto(
    SocialEventContext Context, string MentionId, string? MediaId, string? CommentId,
    string? ActorId, string? Text, DateTimeOffset PublishedAt);

public sealed record SocialReactionReceivedEto(
    SocialEventContext Context, string PlatformMessageId, string ConversationId,
    string ActorId, string Emoji, bool Removed, DateTimeOffset ReactedAt);

public sealed record SocialReferralReceivedEto(
    SocialEventContext Context, string ConversationId, string ActorId,
    string? Reference, string? Source, DateTimeOffset ReceivedAt);

public sealed record SocialConversationEventEto(
    SocialEventContext Context, string PlatformConversationId, string? ActorId,
    SocialConversationChange Change, string? ControlOwner, DateTimeOffset ChangedAt);

public sealed record SocialMessageLifecycleEto(
    SocialEventContext Context, string ConversationId, string PlatformMessageId,
    SocialMessageChange Change, DateTimeOffset ChangedAt, string? EditedText = null);

public sealed record SocialAccountEventEto(
    SocialEventContext Context,
    SocialAccountChange Change,
    string? Username = null);

public sealed record SocialPublishingEventEto(
    SocialEventContext Context, string PostId, string? PlatformPostId, SocialPublishingChange Change);

public sealed record SocialAnalyticsEventEto(
    SocialEventContext Context, DateTimeOffset SyncedAt, long PostsUpdated);

public enum SocialMessageChange { Sent, Edited, Deleted, Read }
public enum SocialConversationChange { Started, ControlChanged }
public enum SocialAccountChange { Connected, Reconnected, Disconnected, Restricted, Recovered, PermissionsChanged, AdsInitialSyncCompleted, AdsSyncFailed, AdsSyncRecovered }
public enum SocialPublishingChange
{
    Scheduled, PendingApproval, Published, Partial, Failed, Cancelled, PlatformPublished,
    PlatformFailed, PlatformDeleted, ExternalCreated, ExternalUpdated, ExternalDeleted,
    TrackingCompleted, Recycled, AuthenticityChanged
}
