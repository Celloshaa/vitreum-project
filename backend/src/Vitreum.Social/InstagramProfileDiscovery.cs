namespace Vitreum.Social;

public sealed record InstagramDiscoveredProfile(string Id, string Username, string? Name, string? Biography, string? Website,
    string? ProfilePictureUrl, long? FollowersCount, long? FollowsCount, long? MediaCount);

public sealed record InstagramDiscoveredSlide(string Id, string? MediaType, string? MediaUrl, string? ThumbnailUrl);

public sealed record InstagramDiscoveredMedia(string Id, string? Caption, string? MediaType, string? MediaProductType, string? Timestamp,
    string? Permalink, long? LikeCount, long? CommentsCount, string? MediaUrl, string? ThumbnailUrl, long? ViewCount,
    IReadOnlyList<InstagramDiscoveredSlide>? Children);

// v2 links to the typed v1 Business Discovery contract for these optional Meta fields.
// This result projects those fields without carrying the provider's open response objects into Admin.
public sealed record InstagramProfileDiscovery(InstagramDiscoveredProfile Profile, IReadOnlyList<InstagramDiscoveredMedia> Media,
    string? NextCursor) : IInstagramProviderPayload;
