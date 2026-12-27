namespace Vitreum.Knowledge;

internal sealed class BusinessMemoryState
{
    private BusinessMemoryState()
    {
    }

    internal BusinessMemoryState(Guid tenantId)
    {
        TenantId = tenantId;
    }

    public Guid TenantId { get; private set; }
}

internal sealed class BusinessMemoryItem
{
    private BusinessMemoryItem()
    {
    }

    internal BusinessMemoryItem(
        Guid tenantId,
        Guid itemId,
        string statement,
        DateTimeOffset updatedAt,
        Guid? originOwnerId = null,
        Guid? originClientMessageId = null,
        string? legacyKind = null,
        string? legacyKey = null,
        DateTimeOffset? legacyEffectiveFrom = null,
        DateTimeOffset? legacyEffectiveUntil = null,
        string? legacyStatus = null,
        string? legacySourceName = null,
        string? legacySourceUri = null)
    {
        TenantId = tenantId;
        ItemId = itemId;
        Statement = statement;
        UpdatedAt = updatedAt;
        OriginOwnerId = originOwnerId;
        OriginClientMessageId = originClientMessageId;
        LegacyKind = legacyKind;
        LegacyKey = legacyKey;
        LegacyEffectiveFrom = legacyEffectiveFrom;
        LegacyEffectiveUntil = legacyEffectiveUntil;
        LegacyStatus = legacyStatus;
        LegacySourceName = legacySourceName;
        LegacySourceUri = legacySourceUri;
    }

    public Guid TenantId { get; private set; }
    public Guid ItemId { get; private set; }
    public string Statement { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? OriginOwnerId { get; private set; }
    public Guid? OriginClientMessageId { get; private set; }
    public string? LegacyKind { get; private set; }
    public string? LegacyKey { get; private set; }
    public DateTimeOffset? LegacyEffectiveFrom { get; private set; }
    public DateTimeOffset? LegacyEffectiveUntil { get; private set; }
    public string? LegacyStatus { get; private set; }
    public string? LegacySourceName { get; private set; }
    public string? LegacySourceUri { get; private set; }

    internal void ReplaceCurrent(
        string statement,
        DateTimeOffset updatedAt,
        Guid originOwnerId,
        Guid originClientMessageId)
    {
        Statement = statement;
        UpdatedAt = updatedAt;
        OriginOwnerId = originOwnerId;
        OriginClientMessageId = originClientMessageId;
    }
}

internal sealed class BusinessMemoryItemMedia
{
    private BusinessMemoryItemMedia()
    {
    }

    internal BusinessMemoryItemMedia(
        Guid tenantId,
        Guid itemId,
        Guid mediaId)
    {
        TenantId = tenantId;
        ItemId = itemId;
        MediaId = mediaId;
    }

    public Guid TenantId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid MediaId { get; private set; }
}
