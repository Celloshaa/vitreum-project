namespace Vitreum.Social;

public sealed record InstagramLiveMention(string Id, string? Text, string? Username, string? Timestamp, string? MediaId,
    string? MediaType, string? MediaUrl, long? LikeCount, long? CommentsCount) : IInstagramProviderPayload;
