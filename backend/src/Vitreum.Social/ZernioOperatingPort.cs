using System.Text.Json;
namespace Vitreum.Social;
internal sealed partial class ZernioOperatingPort(ZernioV2Client client) : IInstagramProviderOperatingPort
{
    public SocialPage<InstagramResource> ListPosts(string accountId, SocialPageRequest page)
    {
        var result = Read(accountId, string.Empty, new Posts(), page);
        var response = result.RequirePayload<InstagramProviderListPostsResponse>();
        return new(
            response.Data.Select(post => new InstagramResource(post.Id, post.Status, post.Content, null)).ToArray(),
            response.Pagination.NextCursor);
    }
    public InstagramWriteResult Publish(string accountId, string profileId, InstagramPost post, string idempotencyKey) => Execute(accountId,profileId,new CreatePost(post),idempotencyKey);
    private static string? Read(JsonElement value, string key) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;
}
