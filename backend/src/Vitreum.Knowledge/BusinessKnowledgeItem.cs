using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Knowledge;

internal sealed class BusinessKnowledgeItem : Entity<Guid>, IMultiTenant
{
    private BusinessKnowledgeItem() { }

    internal BusinessKnowledgeItem(
        Guid id,
        Guid tenantId,
        string knowledgeKey,
        string kind,
        string content,
        string sourceName,
        string? sourceUri,
        int version,
        DateTimeOffset effectiveFrom)
        : base(id)
    {
        TenantId = tenantId;
        KnowledgeKey = knowledgeKey;
        Kind = kind;
        Content = content;
        SourceName = sourceName;
        SourceUri = sourceUri;
        Version = version;
        Status = "approved";
        EffectiveFrom = effectiveFrom;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public Guid? TenantId { get; private set; }
    public string KnowledgeKey { get; private set; } = string.Empty;
    public string Kind { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public string SourceName { get; private set; } = string.Empty;
    public string? SourceUri { get; private set; }
    public int Version { get; private set; }
    public string Status { get; private set; } = "approved";
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal bool IsEffectiveAt(DateTimeOffset at) =>
        Status == "approved" &&
        EffectiveFrom <= at &&
        (EffectiveUntil is null || EffectiveUntil > at);

    internal void Supersede(DateTimeOffset at)
    {
        Status = "superseded";
        EffectiveUntil = at;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
