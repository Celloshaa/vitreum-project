using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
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

internal sealed class KnowledgeVectorRecord
{
    [VectorStoreKey]
    public Guid Id { get; init; }

    [VectorStoreData(IsIndexed = true)]
    public string TenantId { get; init; } = string.Empty;

    [VectorStoreData]
    public string Content { get; init; } = string.Empty;

    [VectorStoreVector(1024)]
    public ReadOnlyMemory<float> Embedding { get; init; }
}

public sealed class BusinessKnowledgeService(
    IDbContextProvider<VitreumKnowledgeDbContext> contexts,
    IDataFilter<IMultiTenant> filter,
    VectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    VitreumAiExecutionContextAccessor aiExecutionContext)
{
    private const string CollectionName = "vitreum_business_knowledge";

    public async Task<Guid> UpsertApprovedAsync(
        Guid tenantId,
        string knowledgeKey,
        string kind,
        string content,
        string sourceName,
        string? sourceUri = null,
        CancellationToken cancellationToken = default)
    {
        knowledgeKey = Required(knowledgeKey, nameof(knowledgeKey), 256);
        kind = Required(kind, nameof(kind), 32);
        content = Required(content, nameof(content), 100_000);
        sourceName = Required(sourceName, nameof(sourceName), 512);

        using var disabled = filter.Disable();
        var db = await contexts.GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;

        var active = await db.Items
            .Where(x => x.TenantId == tenantId &&
                        x.KnowledgeKey == knowledgeKey &&
                        x.Status == "approved" &&
                        x.EffectiveUntil == null)
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken);

        var version = (active?.Version ?? 0) + 1;
        if (active is not null)
        {
            active.Supersede(now);
        }

        var item = new BusinessKnowledgeItem(
            Guid.NewGuid(),
            tenantId,
            knowledgeKey,
            kind,
            content,
            sourceName,
            sourceUri,
            version,
            now);

        db.Items.Add(item);
        await db.SaveChangesAsync(cancellationToken);

        var collection = vectorStore.GetCollection<Guid, KnowledgeVectorRecord>(CollectionName);
        await collection.EnsureCollectionExistsAsync(cancellationToken);

        if (active is not null)
        {
            await collection.DeleteAsync(active.Id, cancellationToken);
        }

        using var aiScope = aiExecutionContext.Begin(
            VitreumAiExecutionContext.System(
                tenantId,
                "knowledge.embedding.upsert",
                AiLogicalModels.EmbeddingPrimary,
                item.Id.ToString("D"),
                cachePolicy: AiCachePolicy.Exact));
        var embedding = await embeddings.GenerateVectorAsync(content, cancellationToken: cancellationToken);
        await collection.UpsertAsync(
            new KnowledgeVectorRecord
            {
                Id = item.Id,
                TenantId = tenantId.ToString("N"),
                Content = content,
                Embedding = embedding
            },
            cancellationToken);

        return item.Id;
    }

    public async Task<IReadOnlyList<KnowledgeEvidence>> SearchAsync(
        Guid tenantId,
        string query,
        int maxResults = 6,
        CancellationToken cancellationToken = default)
    {
        query = Required(query, nameof(query), 8_000);
        maxResults = Math.Clamp(maxResults, 1, 12);

        var collection = vectorStore.GetCollection<Guid, KnowledgeVectorRecord>(CollectionName);
        await collection.EnsureCollectionExistsAsync(cancellationToken);

        using var aiScope = aiExecutionContext.Begin(
            VitreumAiExecutionContext.System(
                tenantId,
                "knowledge.embedding.search",
                AiLogicalModels.EmbeddingPrimary,
                cachePolicy: AiCachePolicy.Exact));
        var queryVector = await embeddings.GenerateVectorAsync(query, cancellationToken: cancellationToken);
        var candidates = new List<(Guid Id, double Score)>();

        await foreach (var result in collection.SearchAsync(
            queryVector,
            maxResults * 2,
            new VectorSearchOptions<KnowledgeVectorRecord>
            {
                Filter = record => record.TenantId == tenantId.ToString("N")
            },
            cancellationToken))
        {
            candidates.Add((result.Record.Id, result.Score ?? 0));
        }

        if (candidates.Count == 0)
        {
            return [];
        }

        var ids = candidates.Select(x => x.Id).ToArray();
        var now = DateTimeOffset.UtcNow;

        using var disabled = filter.Disable();
        var db = await contexts.GetDbContextAsync();
        var authoritative = await db.Items
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId &&
                        ids.Contains(x.Id) &&
                        x.Status == "approved" &&
                        x.EffectiveFrom <= now &&
                        (x.EffectiveUntil == null || x.EffectiveUntil > now))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        return candidates
            .Where(x => authoritative.ContainsKey(x.Id))
            .Take(maxResults)
            .Select(x =>
            {
                var item = authoritative[x.Id];
                return new KnowledgeEvidence(
                    item.Id,
                    item.KnowledgeKey,
                    item.Kind,
                    item.Content,
                    item.SourceName,
                    item.SourceUri,
                    item.Version,
                    x.Score);
            })
            .ToArray();
    }

    private static string Required(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", parameterName);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"Maximum length is {maxLength}.");
        }

        return trimmed;
    }
}
