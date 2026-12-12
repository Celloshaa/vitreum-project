using System.Text.Json;

namespace Vitreum.Social;

internal interface IInstagramProviderConnectionPort
{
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
public sealed record InstagramMedia(string Url, string ContentType);
public sealed record InstagramPost(string? Text, InstagramPostKind Kind, IReadOnlyList<InstagramMedia> Media, DateTimeOffset? ScheduledFor = null);
public sealed record InstagramResource(string Id, string? Status, string? Text, string? Url);
public sealed record InstagramWriteResult(string? ResourceId, string State, InstagramProviderResult? Result = null, string? RequestId = null);
public interface IInstagramOperatingPlane
{
    Task<InstagramProviderResult> ReadAsync(InstagramRead request, SocialPageRequest? page = null, CancellationToken cancellationToken = default);
    Task<InstagramWriteResult> ExecuteAsync(string commandIdentity, InstagramCommand command, CancellationToken cancellationToken = default);
    Task<InstagramWriteResult> ResolveCommandAsync(string commandIdentity, string resourceId, CancellationToken cancellationToken = default);
    Task<SocialPage<InstagramResource>> ListPostsAsync(SocialPageRequest page, CancellationToken cancellationToken = default);
    Task<InstagramWriteResult> PublishAsync(string commandIdentity, InstagramPost post, CancellationToken cancellationToken = default);
}
internal interface IInstagramProviderOperatingPort
{
    InstagramProviderResult Read(string accountId, string profileId, InstagramRead request, SocialPageRequest page);
    InstagramWriteResult Execute(string accountId, string profileId, InstagramCommand command, string idempotencyKey);
    SocialPage<InstagramResource> ListPosts(string accountId, SocialPageRequest page);
    InstagramWriteResult Publish(string accountId, string profileId, InstagramPost post, string idempotencyKey);
}
