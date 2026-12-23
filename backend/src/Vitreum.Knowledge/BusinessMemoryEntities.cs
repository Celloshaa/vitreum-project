namespace Vitreum.Knowledge;

public static class BusinessMemoryStyles
{
    public const string Match = "match";
    public const string Formal = "formal";
    public const string Casual = "casual";
    public const string Concise = "concise";

    public static bool IsValid(string? value) =>
        value is Match or Formal or Casual or Concise;
}

internal sealed class BusinessMemoryState
{
    private BusinessMemoryState()
    {
    }

    internal BusinessMemoryState(Guid tenantId)
    {
        TenantId = tenantId;
        Revision = 0;
        Style = BusinessMemoryStyles.Match;
    }

    public Guid TenantId { get; private set; }
    public long Revision { get; private set; }
    public string Style { get; private set; } = BusinessMemoryStyles.Match;

    internal void AdvanceRevision() => Revision++;
}

internal sealed class BusinessMemoryTurn
{
    private BusinessMemoryTurn()
    {
    }

    internal BusinessMemoryTurn(
        Guid tenantId,
        Guid ownerId,
        Guid clientMessageId,
        long sequence,
        DateTimeOffset createdAt,
        string? text,
        string? reply,
        string? errorCode,
        bool memoryChanged)
    {
        TenantId = tenantId;
        OwnerId = ownerId;
        ClientMessageId = clientMessageId;
        Sequence = sequence;
        CreatedAt = createdAt;
        Text = text;
        Reply = reply;
        ErrorCode = errorCode;
        MemoryChanged = memoryChanged;
    }

    public Guid TenantId { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid ClientMessageId { get; private set; }
    public long Sequence { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string? Text { get; private set; }
    public string? Reply { get; private set; }
    public string? ErrorCode { get; private set; }
    public bool MemoryChanged { get; private set; }
}

internal sealed class BusinessMemoryMedia
{
    private BusinessMemoryMedia()
    {
    }

    internal BusinessMemoryMedia(
        Guid tenantId,
        Guid mediaId,
        Guid ownerId,
        Guid clientMessageId,
        int ordinal,
        string contentType,
        byte[] bytes)
    {
        TenantId = tenantId;
        MediaId = mediaId;
        OwnerId = ownerId;
        ClientMessageId = clientMessageId;
        Ordinal = ordinal;
        ContentType = contentType;
        Bytes = bytes;
    }

    public Guid TenantId { get; private set; }
    public Guid MediaId { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid ClientMessageId { get; private set; }
    public int Ordinal { get; private set; }
    public string ContentType { get; private set; } = string.Empty;
    public byte[] Bytes { get; private set; } = [];
}

internal sealed class BusinessMemoryItem
{
    private BusinessMemoryItem()
    {
    }

    internal BusinessMemoryItem(Guid tenantId, Guid itemId, DateTimeOffset updatedAt)
    {
        TenantId = tenantId;
        ItemId = itemId;
        UpdatedAt = updatedAt;
    }

    public Guid TenantId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid? CurrentVersionId { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal void SetCurrentVersion(Guid? versionId, DateTimeOffset updatedAt)
    {
        CurrentVersionId = versionId;
        UpdatedAt = updatedAt;
    }
}

internal sealed class BusinessMemoryVersion
{
    private BusinessMemoryVersion()
    {
    }

    internal BusinessMemoryVersion(
        Guid tenantId,
        Guid itemId,
        Guid versionId,
        int versionNo,
        string statement,
        DateTimeOffset createdAt,
        Guid? originOwnerId,
        Guid? originClientMessageId,
        string? legacyKind = null,
        string? legacyKey = null,
        DateTimeOffset? legacyEffectiveFrom = null,
        DateTimeOffset? legacyEffectiveUntil = null,
        string? legacyStatus = null,
        string? legacySourceName = null,
        string? legacySourceUri = null,
        DateTimeOffset? updatedAt = null)
    {
        TenantId = tenantId;
        ItemId = itemId;
        VersionId = versionId;
        VersionNo = versionNo;
        Statement = statement;
        CreatedAt = createdAt;
        OriginOwnerId = originOwnerId;
        OriginClientMessageId = originClientMessageId;
        LegacyKind = legacyKind;
        LegacyKey = legacyKey;
        LegacyEffectiveFrom = legacyEffectiveFrom;
        LegacyEffectiveUntil = legacyEffectiveUntil;
        LegacyStatus = legacyStatus;
        LegacySourceName = legacySourceName;
        LegacySourceUri = legacySourceUri;
        UpdatedAt = updatedAt ?? createdAt;
    }

    public Guid TenantId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid VersionId { get; private set; }
    public int VersionNo { get; private set; }
    public string Statement { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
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
}

internal sealed class BusinessMemoryVersionImage
{
    private BusinessMemoryVersionImage()
    {
    }

    internal BusinessMemoryVersionImage(
        Guid tenantId,
        Guid itemId,
        Guid versionId,
        Guid mediaId)
    {
        TenantId = tenantId;
        ItemId = itemId;
        VersionId = versionId;
        MediaId = mediaId;
    }

    public Guid TenantId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid VersionId { get; private set; }
    public Guid MediaId { get; private set; }
}
