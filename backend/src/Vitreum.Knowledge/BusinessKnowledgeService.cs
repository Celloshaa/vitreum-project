using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Vitreum.AI;

namespace Vitreum.Knowledge;

public sealed record KnowledgeEvidence(
    Guid ItemId,
    string KnowledgeKey,
    string Kind,
    string Content,
    string SourceName,
    string? SourceUri,
    int Version,
    double Score);

public sealed class BusinessKnowledgeService(
    BusinessMemoryStore store,
    [FromKeyedServices(AiEmbeddingServices.TransientQuery)]
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    AiRuntimeOptions options)
{
    public async Task<IReadOnlyList<KnowledgeEvidence>> SearchAsync(
        Guid tenantId,
        string query,
        int? maxResults = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("Value is required.", nameof(query));
        }

        if (maxResults is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxResults), "Max results must be positive when supplied.");
        }

        var queryVector = await embeddings.GenerateVectorAsync(
            query.Trim(),
            cancellationToken: cancellationToken);
        var items = await store.SearchActiveItemsAsync(
            tenantId,
            queryVector.ToArray(),
            BusinessMemoryStore.EmbeddingProfile(options),
            cancellationToken);
        IEnumerable<BusinessMemoryActiveItem> selected = items;
        if (maxResults is int limit)
        {
            selected = selected.Take(limit);
        }

        return selected.Select(item => new KnowledgeEvidence(
                item.ItemId,
                item.LegacyKey ?? item.ItemId.ToString("N"),
                item.LegacyKind ?? "business_memory",
                item.Statement,
                item.LegacySourceName ?? "Business Memory",
                item.LegacySourceUri,
                item.VersionNo,
                item.Score))
            .ToArray();
    }
}
