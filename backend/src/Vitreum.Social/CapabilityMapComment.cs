using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Social;

internal sealed class CapabilityMapComment : Entity<Guid>, IMultiTenant
{
    private CapabilityMapComment()
    {
    }

    internal CapabilityMapComment(
        Guid id,
        Guid tenantId,
        string itemType,
        string itemId,
        string body,
        Guid authorUserId,
        string authorLabel,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        TenantId = tenantId;
        ItemType = itemType;
        ItemId = itemId;
        Body = body;
        AuthorUserId = authorUserId;
        AuthorLabel = authorLabel;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid? TenantId { get; private set; }
    public string ItemType { get; private set; } = string.Empty;
    public string ItemId { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public Guid AuthorUserId { get; private set; }
    public string AuthorLabel { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
}
