using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

internal sealed class AdminCustomer : Entity<Guid>, IMultiTenant
{
    private AdminCustomer() { }

    internal AdminCustomer(Guid id, Guid tenantId, string provider, string providerCustomerId, DateTimeOffset observedAt)
        : base(id)
    {
        TenantId = tenantId;
        Provider = provider;
        ProviderCustomerId = providerCustomerId;
        LifecycleState = "active";
        FirstSeenAt = observedAt;
        LastInteractionAt = observedAt;
        UpdatedAt = observedAt;
    }

    public Guid? TenantId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ProviderCustomerId { get; private set; } = string.Empty;
    public string? Username { get; private set; }
    public string? DisplayName { get; private set; }
    public string LifecycleState { get; private set; } = "active";
    public DateTimeOffset FirstSeenAt { get; private set; }
    public DateTimeOffset LastInteractionAt { get; private set; }
    public DateTimeOffset? NextFollowUpAt { get; set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal void Touch(DateTimeOffset observedAt)
    {
        if (observedAt > LastInteractionAt) LastInteractionAt = observedAt;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    internal void UpdateIdentity(string? username, string? displayName)
    {
        if (!string.IsNullOrWhiteSpace(username)) Username = username.Trim();
        if (!string.IsNullOrWhiteSpace(displayName)) DisplayName = displayName.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

internal sealed class AdminConversation : Entity<Guid>, IMultiTenant
{
    private AdminConversation() { }

    internal AdminConversation(Guid id, Guid tenantId, Guid customerId, string providerConversationId, DateTimeOffset observedAt)
        : base(id)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        ProviderConversationId = providerConversationId;
        Ownership = "ai";
        CreatedAt = observedAt;
        UpdatedAt = observedAt;
    }

    public Guid? TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string ProviderConversationId { get; private set; } = string.Empty;
    public long Revision { get; private set; }
    public string Ownership { get; private set; } = "ai";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastInboundAt { get; private set; }
    public DateTimeOffset? LastOutboundAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal long RecordInbound(DateTimeOffset observedAt)
    {
        Revision++;
        LastInboundAt = observedAt;
        UpdatedAt = DateTimeOffset.UtcNow;
        return Revision;
    }

    internal void RecordOutbound(DateTimeOffset observedAt)
    {
        LastOutboundAt = observedAt;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    internal void SetOwnership(string ownership)
    {
        Ownership = ownership;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

internal sealed class AdminMessage : Entity<Guid>, IMultiTenant
{
    private AdminMessage() { }

    internal AdminMessage(
        Guid id,
        Guid tenantId,
        Guid conversationId,
        Guid customerId,
        string? providerMessageId,
        string? providerEventId,
        string? commandIdentity,
        long conversationRevision,
        string direction,
        string actor,
        string text,
        DateTimeOffset occurredAt,
        string source)
        : base(id)
    {
        TenantId = tenantId;
        ConversationId = conversationId;
        CustomerId = customerId;
        ProviderMessageId = providerMessageId;
        ProviderEventId = providerEventId;
        CommandIdentity = commandIdentity;
        ConversationRevision = conversationRevision;
        Direction = direction;
        Actor = actor;
        Text = text;
        OccurredAt = occurredAt;
        Source = source;
    }

    public Guid? TenantId { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public string? ProviderEventId { get; private set; }
    public string? CommandIdentity { get; private set; }
    public long ConversationRevision { get; private set; }
    public string Direction { get; private set; } = string.Empty;
    public string Actor { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public string Source { get; private set; } = string.Empty;
}

internal sealed class RelationshipFact : Entity<Guid>, IMultiTenant
{
    private RelationshipFact() { }

    internal RelationshipFact(
        Guid id,
        Guid tenantId,
        Guid customerId,
        string factKey,
        string factValue,
        string source,
        double confidence,
        DateTimeOffset effectiveAt,
        int version)
        : base(id)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        FactKey = factKey;
        FactValue = factValue;
        Source = source;
        Confidence = confidence;
        EffectiveAt = effectiveAt;
        Version = version;
        Status = "active";
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid? TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string FactKey { get; private set; } = string.Empty;
    public string FactValue { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public double Confidence { get; private set; }
    public int Version { get; private set; }
    public string Status { get; private set; } = "active";
    public DateTimeOffset EffectiveAt { get; private set; }
    public DateTimeOffset? SupersededAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    internal void Supersede(DateTimeOffset at)
    {
        Status = "superseded";
        SupersededAt = at;
    }
}

internal sealed class AdminFollowUp : Entity<Guid>, IMultiTenant
{
    private AdminFollowUp() { }

    internal AdminFollowUp(
        Guid id,
        Guid tenantId,
        Guid customerId,
        Guid? conversationId,
        string idempotencyKey,
        DateTimeOffset dueAt,
        string reason)
        : base(id)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        ConversationId = conversationId;
        IdempotencyKey = idempotencyKey;
        DueAt = dueAt;
        Reason = reason;
        Status = "pending";
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid? TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? ConversationId { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTimeOffset DueAt { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string Status { get; private set; } = "pending";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    internal void Complete(DateTimeOffset completedAt)
    {
        Status = "completed";
        CompletedAt = completedAt;
    }
}
