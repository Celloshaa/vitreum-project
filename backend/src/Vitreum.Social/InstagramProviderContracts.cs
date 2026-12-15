using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitreum.Social;

internal interface IInstagramProviderConnectionPort
{
    InstagramConnectionSession StartInstagramConnection(string profileId, string redirectUrl, string? reconnectAccountId,
        string? expectedPlatformUserId, InstagramConnectionOptions options);
    InstagramConnectionSession ReadInstagramConnection(string profileId, string connectionId);
    InstagramConnectionSession SelectInstagramConnection(string profileId, string connectionId, IReadOnlyList<string> optionIds);
    InstagramConnectionSession SubmitInstagramConnectionCode(string profileId, string connectionId, string code, string state);
    string CreateProfile(string name, string idempotencyKey);
    string GetInstagramAuthorizationUrl(string profileId, string redirectUrl, string? reconnectAccountId, string? expectedPlatformUserId);
    InstagramConnectedAccount? GetInstagramAccount(string profileId, string accountId);
    void DisconnectAccount(string accountId);
}

public sealed record ProviderErrorDetails(
    string Code,
    string? RequestId = null,
    TimeSpan? RetryAfter = null,
    bool RefusedBeforeExecution = false,
    int? HttpStatusCode = null,
    string? ProviderCode = null,
    string? ProviderSubcode = null,
    string? ProviderType = null,
    string? ProviderMessage = null,
    bool Retryable = false,
    string? OperationId = null,
    JsonElement? ProviderError = null);
public sealed class SocialProviderException : Exception
{
    public SocialProviderException(string code, ProviderErrorDetails? details = null) : base(code) { Code = code; Details = details; }
    public string Code { get; }
    public ProviderErrorDetails? Details { get; }
}

public sealed record SocialPageRequest(string? Cursor = null, int Size = 50)
{
    public void Validate()
    {
        if (Size is < 1 or > 100 || Cursor?.Length > 4096) throw new ArgumentOutOfRangeException(nameof(Size));
    }
}
public sealed record SocialPage<T>(IReadOnlyList<T> Items, string? NextCursor);
public enum InstagramPostKind { Feed, Carousel, Story, Reel }
public sealed record InstagramMedia(
    string Url, string ContentType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InstagramMediaDetails? Details = null);
public sealed record InstagramMediaDetails(string? Filename = null, long? Size = null, int? Width = null,
    int? Height = null, string? Title = null, string? AltText = null, decimal? Duration = null, string? Thumbnail = null);
public sealed record InstagramPost(
    string? Text, InstagramPostKind Kind, IReadOnlyList<InstagramMedia> Media, DateTimeOffset? ScheduledFor = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InstagramPublishingOptions? Options = null);

public enum InstagramPublishingVisibility { Public, Private, Unlisted }

public sealed record InstagramPublishingOptions(
    bool? ShareReelToFeed = null,
    IReadOnlyList<string>? Collaborators = null,
    string? FirstComment = null,
    InstagramTrialGraduation? TrialGraduation = null,
    IReadOnlyList<InstagramUserTag>? UserTags = null,
    IReadOnlyList<InstagramProductTag>? ProductTags = null,
    string? AudioName = null,
    InstagramCatalogAudio? CatalogAudio = null,
    bool? MuteAudio = null,
    long? CoverFrameMilliseconds = null,
    string? CoverImageUrl = null,
    bool? IsAiGenerated = null,
    bool? IsPaidPartnership = null,
    IReadOnlyList<string>? BrandedContentSponsors = null,
    bool? CommentsEnabled = null,
    string? LocationId = null,
    string? Title = null,
    bool? IsDraft = null,
    bool? RequiresApproval = null,
    string? TimeZone = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? Hashtags = null,
    IReadOnlyList<string>? Mentions = null,
    bool UsePublishingQueue = false,
    string? PublishingQueueId = null,
    InstagramPostRecycling? Recycling = null,
    InstagramCaptionPoll? Poll = null,
    string? ExternalReference = null,
    InstagramPublishingVisibility? Visibility = null);

public enum InstagramRecyclingInterval { Week, Month }
public sealed record InstagramPostRecycling(bool? Enabled = null, long? Gap = null, InstagramRecyclingInterval? Interval = null,
    DateTimeOffset? StartDate = null, long? MaximumCopies = null, DateTimeOffset? EndDate = null,
    IReadOnlyList<string>? CaptionVariations = null, bool ClearMaximumCopies = false, bool ClearEndDate = false);
public sealed record InstagramQueueSlot(DayOfWeek Day, TimeOnly Time);
public sealed record InstagramQueueSettings(string Name, string TimeZone, IReadOnlyList<InstagramQueueSlot> Slots,
    string? Description = null, bool? Active = null);
public sealed record InstagramQueueChanges(string? Name = null, string? TimeZone = null, IReadOnlyList<InstagramQueueSlot>? Slots = null,
    string? Description = null, bool ClearDescription = false, bool? Active = null, bool MakeDefault = false);

public enum InstagramTrialGraduation { Manual, Performance }
public sealed record InstagramUserTag(string Username, decimal? X = null, decimal? Y = null, int? MediaIndex = null);
public sealed record InstagramProductTag(string ProductId, decimal? X = null, decimal? Y = null, int? MediaIndex = null);
public sealed record InstagramCatalogAudio(string AudioId, int? AudioVolume = null, int? VideoVolume = null);
public sealed record InstagramCaptionPoll(IReadOnlyList<string> Options, bool? ExtendedDuration = null);

public sealed record InstagramQuickReply(string Title, string Payload, string? ImageUrl = null);
public enum InstagramMessageButtonType { Link, Postback }
public sealed record InstagramMessageButton(InstagramMessageButtonType Type, string Title, string? Url = null, string? Payload = null);
public sealed record InstagramMessageCard(string Title, string? Subtitle = null, string? ImageUrl = null,
    IReadOnlyList<InstagramMessageButton>? Buttons = null);
public sealed record InstagramInteractiveMessage(
    IReadOnlyList<InstagramQuickReply>? QuickReplies = null,
    IReadOnlyList<InstagramMessageButton>? Buttons = null);
public sealed record InstagramMessageOptions(
    InstagramInteractiveMessage? Interactive = null,
    IReadOnlyList<InstagramMessageCard>? Cards = null,
    string? AttachmentName = null,
    bool? HumanAgent = null,
    string? SharedMediaId = null,
    bool HeartSticker = false);

public enum InstagramWebviewHeight { Compact, Tall, Full }
public sealed record InstagramMenuButton(InstagramMessageButtonType Type, string Title, string? Url = null,
    string? Payload = null, InstagramWebviewHeight? WebviewHeight = null, bool? MessengerExtensions = null,
    string? FallbackUrl = null, bool HideWebviewShareButton = false);
public sealed record InstagramPersistentMenu(string Locale, IReadOnlyList<InstagramMenuButton> Buttons,
    bool? ComposerInputDisabled = null, IReadOnlyList<string>? DisabledSurfaces = null);
public sealed record InstagramIceBreaker(string Question, string Payload);
public sealed record InstagramResource(string Id, string? Status, string? Text, string? Url);
public sealed record InstagramMediaTransfer(string Url, string? UploadUrl = null, DateTimeOffset? UploadExpiresAt = null, string? Status = null);
public sealed record InstagramInboxCommandReceipt(bool? TypingSent = null, string? ThreadOwner = null, string? ThreadOwnerAppId = null,
    long? DeletedMessages = null);
public sealed record InstagramWriteResult(string? ResourceId, string State,
    [property: JsonIgnore] InstagramProviderResult? Result = null,
    string? RequestId = null, InstagramMediaTransfer? Media = null, InstagramInboxCommandReceipt? Inbox = null);
public interface IInstagramOperatingPlane
{
    Task<InstagramProviderResult> ReadAsync(InstagramRead request, SocialPageRequest? page = null, CancellationToken cancellationToken = default);
    Task<InstagramWriteResult> ExecuteAsync(string commandIdentity, InstagramCommand command, CancellationToken cancellationToken = default);
    Task<InstagramWriteResult> ResolveCommandAsync(string commandIdentity, string resourceId, CancellationToken cancellationToken = default);
    Task<SocialPage<InstagramResource>> ListPostsAsync(Posts request, SocialPageRequest page, CancellationToken cancellationToken = default);
    Task<InstagramWriteResult> PublishAsync(string commandIdentity, InstagramPost post, CancellationToken cancellationToken = default);
}
internal interface IInstagramProviderOperatingPort
{
    InstagramProviderResult Read(string accountId, string profileId, InstagramRead request, SocialPageRequest page);
    InstagramWriteResult Execute(string accountId, string profileId, InstagramCommand command, string idempotencyKey);
    SocialPage<InstagramResource> ListPosts(string accountId, SocialPageRequest page);
    InstagramWriteResult Publish(string accountId, string profileId, InstagramPost post, string idempotencyKey);
}
