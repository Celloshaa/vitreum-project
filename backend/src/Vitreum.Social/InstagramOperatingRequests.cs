using System.Text.Json.Serialization;

namespace Vitreum.Social;
public abstract record InstagramRead;
public abstract record InstagramCommand;
public sealed record AccountConnection() : InstagramRead;
public sealed record AccountConnections(string? Status = null, string? Search = null,
    bool ExcludeHidden = false, bool IncludeOverLimit = false) : InstagramRead;
public sealed record AccountCapabilities() : InstagramRead;
public sealed record AccountHealth(string? Status = null, bool IncludeSummary = false) : InstagramRead;
public sealed record BoundAccountHealth() : InstagramRead;
public sealed record CheckAccountHealth() : InstagramRead;
public sealed record BusinessPartners() : InstagramRead;
public sealed record Businesses() : InstagramRead;
public sealed record PageUsers(string PageId, string BusinessId) : InstagramRead;
public sealed record ConnectionAdAccounts(bool? SelectedOnly = null, string? AdAccountId = null, int? Limit = null) : InstagramRead;
public sealed record ShareBusinessPartner(string BusinessId, IReadOnlyList<string>? Tasks = null) : InstagramCommand;
public sealed record AccountPosts() : InstagramRead;
public enum InstagramStoryFeed { Story, Live }
public sealed record AccountStories(InstagramStoryFeed Feed = InstagramStoryFeed.Story, bool IncludeExpired = false,
    int? RetainedLimit = null) : InstagramRead;
public sealed record AccountRelationship(string? UserId = null, bool Refresh = false, string? ConversationId = null) : InstagramRead;
public enum InstagramMentionKind { Media, Comment }
public sealed record AccountMention(string MentionId, InstagramMentionKind Kind) : InstagramRead;
public sealed record AccountMentions() : InstagramRead;
public sealed record AccountProfileLookup(string Username) : InstagramRead;
public sealed record MessagingProfile() : InstagramRead;
public sealed record WebhookSubscription(string? ExpectedPlatformUserId = null) : InstagramRead;
public sealed record MediaUploadLink(string UploadLinkId) : InstagramRead;
public sealed record MediaPreparationStatus(string JobId) : InstagramRead;
public sealed record ValidateMedia(string Url) : InstagramRead;
public sealed record ValidatePost(InstagramPost Post) : InstagramRead;
public sealed record PublishingLimits() : InstagramRead;
public sealed record DailyUsage(DateOnly? Date = null) : InstagramRead;
public enum InstagramSoundKind { Music, OriginalSound }
public sealed record AccountSounds(InstagramSoundKind Kind = InstagramSoundKind.Music, string? Search = null) : InstagramRead;
public sealed record AccountSound(string SoundId) : InstagramRead;
public sealed record CollaborationInvites() : InstagramRead;
public sealed record PostCollaborators(string PlatformPostId) : InstagramRead;
public sealed record HashtagPosts(string Hashtag) : InstagramRead;
public sealed record Post(string PostId, bool IncludeMetadata = false, bool IncludePlatformOptions = false) : InstagramRead;
public sealed record PostPoll(string PostId) : InstagramRead;
public enum InstagramPostStatus { Draft, PendingApproval, Scheduled, Publishing, Published, Partial, Failed, Cancelled }
public sealed record Posts(InstagramPostStatus? Status = null, DateTimeOffset? From = null, DateTimeOffset? To = null,
    bool OldestFirst = false, bool IncludeMetadata = false, bool IncludePlatformOptions = false, bool IncludeTotal = false,
    string? CreatedBy = null, bool IncludeHidden = false, IReadOnlyList<string>? Fields = null,
    string? Search = null, IReadOnlyList<string>? Tags = null, DateTimeOffset? UpdatedSince = null) : InstagramRead
{
    private static readonly HashSet<string> AvailableFields = new(StringComparer.Ordinal)
    {
        "id", "status", "title", "content", "contentNotRetained", "profileId", "createdBy", "queueId", "fromQueue",
        "queuedFromProfile", "externalId", "scheduledFor", "timezone", "visibility", "tags", "hashtags", "mentions",
        "mediaItems", "platforms", "recycling", "recycledFromPostId", "createdAt", "updatedAt", "metadata"
    };
    public bool Valid()
    {
        var datesValid = !(From is { } from && To is { } to && from > to);
        var bounded = From is { } start && To is { } end && end - start <= TimeSpan.FromDays(31);
        return (Status is null || Enum.IsDefined(Status.Value)) && datesValid && (Status is null || bounded) &&
            (CreatedBy is null || (!string.IsNullOrWhiteSpace(CreatedBy) && CreatedBy.Length <= 200 &&
                From is not null && To is not null && bounded)) &&
            (Fields is null || (Fields.Count <= AvailableFields.Count && Fields.All(AvailableFields.Contains))) &&
            (Search is null || (!string.IsNullOrWhiteSpace(Search) && Search.Length <= 200)) &&
            (Tags is null || Tags.All(tag => !string.IsNullOrWhiteSpace(tag) && !tag.Contains(',')));
    }
}
public sealed record ExternalPosts(bool IncludeTotal = false) : InstagramRead;
public sealed record ExternalPostsSyncStatus(string JobId) : InstagramRead;
public sealed record PublishingQueues() : InstagramRead;
public sealed record PublishingQueueDetails(string QueueId) : InstagramRead;
public sealed record PublishingQueueSlots(string QueueId, int? Count = null) : InstagramRead;
public sealed record NextPublishingQueueSlot(string QueueId) : InstagramRead;
public sealed record PublishingQueueJob(string JobId) : InstagramRead;
public enum InstagramInboxStatus { Active, Archived }
public enum InstagramInboxDirection { Incoming, Outgoing }
public enum InstagramCommentedPostSort { Newest, Oldest, MostComments, FewestComments }
public sealed record Conversations(InstagramInboxStatus? Status = null, bool OnlyUnread = false,
    IReadOnlyList<string>? Tags = null, DateTimeOffset? UpdatedSince = null,
    bool OldestFirst = false, bool IncludeTotal = false, bool IncludeUnreadCount = false,
    bool IncludeReferral = false, bool IncludeAdAttribution = false) : InstagramRead;
public sealed record FindConversations(string Search) : InstagramRead;
public sealed record Conversation(string ConversationId) : InstagramRead;
public sealed record Messages(string ConversationId, bool NewestFirst = false, bool IncludeMetadata = false,
    bool IncludeEditHistory = false, bool IncludeTotal = false) : InstagramRead;
public sealed record FindMessages(string Search, DateTimeOffset From, DateTimeOffset? To = null,
    InstagramInboxDirection? Direction = null) : InstagramRead;
public sealed record Attachment(string ConversationId, string MessageId, int Index) : InstagramRead;
public sealed record CommentedPosts(long? MinimumComments = null, DateTimeOffset? Since = null,
    InstagramCommentedPostSort? Sort = null) : InstagramRead;
public sealed record Comments(string PostId, string? ParentCommentId = null) : InstagramRead;
public sealed record Mentions(bool OldestFirst = false) : InstagramRead;
public sealed record MentionsSyncStatus(string JobId) : InstagramRead;
public enum InstagramAutomationKind { Comment, Event, Scheduled, Sequence, Workflow }
public enum InstagramAutomationStatus { Draft, Active, Paused }
public sealed record CommentAutomations(string? Search = null, InstagramAutomationKind Kind = InstagramAutomationKind.Comment,
    InstagramAutomationStatus? Status = null) : InstagramRead;
public sealed record CommentAutomation(string AutomationId, bool IncludeKeywordMisses = false) : InstagramRead;
public enum InstagramAutomationRunStatus { Live, Paused, Completed, Exited, Failed }
public sealed record CommentAutomationRuns(string AutomationId, InstagramAutomationRunStatus? Status = null,
    DateTimeOffset? Since = null, bool IncludeChecks = false) : InstagramRead;
public sealed record AutomationRun(string AutomationId, string RunId) : InstagramRead;
public sealed record AutomationJob(string JobId) : InstagramRead;
public sealed record AutomationRunEvents(string AutomationId, string RunId, int Limit = 500) : InstagramRead;
public enum InstagramMetricArea { Accounts, Posts, Insights, Inbox, Tracking }
public enum InstagramMetricPeriod { Total, Day, Week, Month }
public enum InstagramAccountMetricGroup { Account, Platform, None }
public enum InstagramMetricAttribution { Publish, Received }
public enum InstagramInsightPeriod { Total, Day }
public enum InstagramInsightGroup { Demographic, Hour, MediaProductType, FollowType, ContactButtonType }
public enum InstagramInsightTimeframe { ThisWeek, ThisMonth }
public sealed record MetricCatalog(InstagramMetricArea? Area = null) : InstagramRead;
public sealed record AccountMetrics(DateOnly? From = null, DateOnly? To = null, IReadOnlyList<string>? Metrics = null,
    InstagramMetricPeriod? Period = null, InstagramAccountMetricGroup? Group = null, InstagramMetricAttribution? Attribution = null, InstagramPostMetricOrigin? Origin = null) : InstagramRead;
public enum InstagramPostMetricOrigin { All, Zernio, External }
public enum InstagramPostMetricGroup { Post, PublishingHour, PostAge, Format }
public sealed record PostMetrics(string? PostId = null, DateOnly? From = null, DateOnly? To = null, string? PlatformPostId = null,
    IReadOnlyList<string>? Metrics = null, InstagramPostMetricGroup? Group = null, InstagramInsightPeriod? Period = null,
    InstagramPostMetricOrigin? Origin = null, IReadOnlyList<string>? Tags = null, string? Sort = null,
    IReadOnlyList<string>? Includes = null, bool SyncedOnly = false, string? ChangedSince = null, int? SamplesLimit = null,
    int? MinimumAuthenticityScore = null, int? MaximumAuthenticityScore = null,
    DateTimeOffset? ScoredFrom = null, DateTimeOffset? ScoredTo = null) : InstagramRead;
public sealed record Insights(DateOnly? From = null, DateOnly? To = null, string? PlatformPostId = null,
    IReadOnlyList<string>? Metrics = null, InstagramInsightPeriod? Period = null, InstagramInsightGroup? Group = null,
    IReadOnlyList<string>? Breakdown = null, InstagramInsightTimeframe? Timeframe = null) : InstagramRead;
public sealed record InboxMetrics(DateOnly? From = null, DateOnly? To = null, IReadOnlyList<string>? Metrics = null,
    IReadOnlyList<string>? ConversationIds = null, IReadOnlyList<string>? Groups = null, string? Source = null,
    InstagramMetricPeriod? Period = null, string? Sort = null, IReadOnlyList<string>? Includes = null,
    int? Limit = null) : InstagramRead;
public sealed record PostWindow(string WindowId) : InstagramRead;
public enum InstagramPostWindowStatus { Open, Completing, Completed, Cancelled }
public sealed record PostWindows(InstagramPostWindowStatus? Status = null) : InstagramRead;
public sealed record Job(string JobId) : InstagramRead;
public sealed record RepairWebhookSubscription(string? ExpectedPlatformUserId = null) : InstagramCommand;
public sealed record UpdateAccountSettings(string? DisplayName = null, string? Username = null) : InstagramCommand;
public sealed record UpdateMessagingProfileSettings(
    IReadOnlyList<InstagramPersistentMenu>? Menu = null,
    IReadOnlyList<InstagramIceBreaker>? IceBreakers = null,
    bool ClearMenu = false,
    bool ClearIceBreakers = false) : InstagramCommand;
public sealed record CreateMediaUploadLink() : InstagramCommand;
public sealed record SetPostCommentSettings(string PostId, bool Enabled) : InstagramCommand;
public sealed record BeginUpload(string Filename, string ContentType, long? Size = null) : InstagramCommand;
public sealed record CompleteUpload(string UploadId) : InstagramCommand;
public sealed record PrepareMedia(string Url, InstagramPostKind Kind = InstagramPostKind.Feed) : InstagramCommand;
public sealed record CreatePost(InstagramPost Post) : InstagramCommand;
public sealed record UpdatePost(string PostId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InstagramPost? Post = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InstagramPostChanges? Changes = null) : InstagramCommand;
public sealed record InstagramPostChanges(string? Text = null, string? Title = null, DateTimeOffset? ScheduledFor = null,
    bool? IsDraft = null, bool? PublishNow = null, string? TimeZone = null, IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? Hashtags = null, IReadOnlyList<string>? Mentions = null,
    bool ClearSchedule = false, string? ExternalReference = null, bool ClearExternalReference = false,
    InstagramPublishingVisibility? Visibility = null);
public sealed record ReviewPost(string PostId, bool Approve, string? Comment = null) : InstagramCommand;
public sealed record HidePostFromPublishingHistory(string PostId) : InstagramCommand;
public sealed record SetPostRecycling(string PostId, InstagramPostRecycling Settings) : InstagramCommand;
public sealed record StopPostRecycling(string PostId) : InstagramCommand;
public sealed record CreatePublishingQueueCommand(InstagramQueueSettings Settings) : InstagramCommand;
public sealed record UpdatePublishingQueueCommand(string QueueId, InstagramQueueChanges Changes) : InstagramCommand;
public sealed record DeletePublishingQueueCommand(string QueueId) : InstagramCommand;
public sealed record DeleteAllPublishingQueues() : InstagramCommand;
public sealed record RescheduleQueuedPosts(string QueueId) : InstagramCommand;
public sealed record RespondToCollaborationInvite(string MediaId, bool Accept) : InstagramCommand;
public sealed record DeletePost(string PostId) : InstagramCommand;
public sealed record RetryPost(string PostId) : InstagramCommand;
public sealed record DeletePlatformPost(string PostId) : InstagramCommand;
public sealed record SyncExternalPosts(string? PostId = null, string? Url = null) : InstagramCommand;
public sealed record SetConversationStatus(string ConversationId, string Status) : InstagramCommand;
public sealed record DeleteInboxCopy(string ConversationId) : InstagramCommand;
public sealed record MarkRead(string ConversationId) : InstagramCommand;
public sealed record Typing(string ConversationId) : InstagramCommand;
public enum InstagramThreadControlAction { Release, Take, Pass, Request }
public sealed record ThreadControl(string ConversationId, InstagramThreadControlAction Action, string? TargetAppId = null,
    string? Metadata = null) : InstagramCommand;
public sealed record SendMessage(string ConversationId, string Text, string? AttachmentUrl = null, string? AttachmentType = null, string? ReplyTo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InstagramMessageOptions? Options = null) : InstagramCommand;
public sealed record ReplyToMessageRequest(string PlatformConversationId, string Text, string? AttachmentUrl = null,
    string? AttachmentType = null, InstagramMessageOptions? Options = null) : InstagramCommand;
public sealed record EditMessage(string ConversationId, string MessageId, string Text) : InstagramCommand;
public sealed record DeleteMessage(string ConversationId, string MessageId) : InstagramCommand;
public sealed record React(string ConversationId, string MessageId, string Emoji) : InstagramCommand;
public sealed record RemoveReaction(string ConversationId, string MessageId) : InstagramCommand;
public sealed record Comment(string PostId, string Text) : InstagramCommand;
public sealed record ReplyComment(string CommentId, string Text) : InstagramCommand;
public sealed record PrivateReply(string CommentId, string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InstagramInteractiveMessage? Interactive = null) : InstagramCommand;
public sealed record ModerateComment(string CommentId, bool? Hidden = null, bool? Liked = null, bool? Pinned = null, bool? BanAuthor = null) : InstagramCommand;
public sealed record DeleteComment(string CommentId) : InstagramCommand;
public sealed record LikePost(string PostId) : InstagramCommand;
public sealed record UnlikePost(string PostId) : InstagramCommand;
public sealed record SyncMentions() : InstagramCommand;
public sealed record ReplyMediaMention(string MediaId, string Text, string? CommentId = null) : InstagramCommand;
public sealed record ReplyMention(string MentionId, string Text, string? Cursor = null, bool OldestFirst = false, int Limit = 50) : InstagramCommand;
public sealed record CreatePostWindow(string? PostId = null, string? Url = null, int? TrackingDays = null,
    string RequestedBy = "api", bool NativeId = false) : InstagramCommand;
public sealed record DeletePostWindow(string WindowId) : InstagramCommand;
public sealed record InstagramAutomationRewind(bool Enabled, int? WindowHours = null);
public sealed record ActivateCommentAutomation(string AutomationId, InstagramAutomationRewind? Rewind = null) : InstagramCommand;
public sealed record StartAutomationManualRun(string AutomationId, string? ConversationId = null, string? ContactId = null, string? Text = null) : InstagramCommand;
public sealed record EnrollAutomationContacts(string AutomationId, IReadOnlyList<string> ContactIds, IReadOnlyList<string>? ChannelIds = null) : InstagramCommand;
public sealed record RemoveAutomationEnrollment(string AutomationId, string ContactId) : InstagramCommand;
public sealed record TakeOverAutomation(string AutomationId) : InstagramCommand;
public sealed record PauseCommentAutomation(string AutomationId) : InstagramCommand;
public sealed record DeleteCommentAutomation(string AutomationId) : InstagramCommand;
public sealed record DuplicateCommentAutomation(string AutomationId, string? Name = null) : InstagramCommand;
public sealed record CreateKeywordCommentAutomation(string PostId, string Name, IReadOnlyList<string> Keywords, string DirectMessage) : InstagramCommand;
public sealed record MetricReport(string AdAccountId, DateOnly From, DateOnly To, string Source) : InstagramCommand;

public enum InstagramConnectionLogin { Instagram, Facebook }
public sealed record ConnectionInvitations() : InstagramRead;
public sealed record ConnectionInvitation(string InvitationId) : InstagramRead;
public sealed record CreateConnectionInvitation(InstagramConnectionLogin Login = InstagramConnectionLogin.Instagram,
    int ExpiresInDays = 7, bool Reconnect = false) : InstagramCommand;
public sealed record RevokeConnectionInvitation(string InvitationId) : InstagramCommand;
