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

    internal AdminConversation(
        Guid id,
        Guid tenantId,
        Guid customerId,
        string providerConversationId,
        DateTimeOffset observedAt,
        Guid? accountBindingId = null,
        string channel = "dm",
        string? platformPostId = null,
        string? platformCommentId = null)
        : base(id)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        ProviderConversationId = providerConversationId;
        AccountBindingId = accountBindingId;
        Channel = channel;
        PlatformPostId = platformPostId;
        PlatformCommentId = platformCommentId;
        Ownership = "ai";
        CreatedAt = observedAt;
        UpdatedAt = observedAt;
    }

    public Guid? TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? AccountBindingId { get; private set; }
    public string Channel { get; private set; } = "dm";
    public string ProviderConversationId { get; private set; } = string.Empty;
    public string? PlatformPostId { get; private set; }
    public string? PlatformCommentId { get; private set; }
    public long Revision { get; private set; }
    public string Ownership { get; private set; } = "ai";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastInboundAt { get; private set; }
    public DateTimeOffset? LastOutboundAt { get; private set; }
    public long? PendingAiRevision { get; private set; }
    public long? ProcessingAiRevision { get; private set; }
    public DateTimeOffset? AiLeaseUntil { get; private set; }
    public DateTimeOffset? NextAiAttemptAt { get; private set; }
    public int AiAttemptCount { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal long RecordInbound(DateTimeOffset observedAt)
    {
        Revision++;
        if (LastInboundAt is null || observedAt > LastInboundAt)
        {
            LastInboundAt = observedAt;
        }
        UpdatedAt = DateTimeOffset.UtcNow;
        return Revision;
    }

    internal void ScheduleAi(long revision, DateTimeOffset now)
    {
        PendingAiRevision = revision;
        NextAiAttemptAt = now;
        UpdatedAt = now;
    }

    internal long ClaimPendingAi(DateTimeOffset now, TimeSpan leaseDuration)
    {
        var revision = PendingAiRevision
            ?? throw new InvalidOperationException("No AI revision is pending.");

        ProcessingAiRevision = revision;
        AiLeaseUntil = now.Add(leaseDuration);
        AiAttemptCount++;
        UpdatedAt = now;
        return revision;
    }

    internal void CompleteAi(long revision, DateTimeOffset now)
    {
        if (ProcessingAiRevision != revision)
        {
            return;
        }

        ProcessingAiRevision = null;
        AiLeaseUntil = null;
        AiAttemptCount = 0;

        if (PendingAiRevision == revision)
        {
            PendingAiRevision = null;
            NextAiAttemptAt = null;
        }

        UpdatedAt = now;
    }

    internal void RetryAi(long revision, DateTimeOffset now, TimeSpan retryDelay)
    {
        if (ProcessingAiRevision != revision)
        {
            return;
        }

        ProcessingAiRevision = null;
        AiLeaseUntil = null;

        if (PendingAiRevision == revision &&
            Revision == revision &&
            string.Equals(Ownership, "ai", StringComparison.Ordinal))
        {
            NextAiAttemptAt = now.Add(retryDelay);
        }

        UpdatedAt = now;
    }

    internal void RecordOutbound(DateTimeOffset observedAt)
    {
        LastOutboundAt = observedAt;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    internal void InvalidatePendingAiForContentChange()
    {
        Revision++;
        PendingAiRevision = null;
        NextAiAttemptAt = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public DateTimeOffset? ProviderControlChangedAt { get; private set; }
    public bool ProviderStandby { get; private set; }
    public DateTimeOffset? AutomationBlockedAt { get; private set; }
    public DateTimeOffset? AutomationControlChangedAt { get; private set; }

    internal void SetProviderControl(bool standby, DateTimeOffset changedAt)
    {
        if (ProviderControlChangedAt >= changedAt) return;

        ProviderControlChangedAt = changedAt;
        ProviderStandby = standby;
        if (standby)
        {
            PendingAiRevision = null;
            NextAiAttemptAt = null;
        }
    }

    internal bool TryBindIdentity(Guid accountBindingId)
    {
        if (accountBindingId == Guid.Empty)
        {
            return false;
        }

        if (AccountBindingId is null)
        {
            AccountBindingId = accountBindingId;
            UpdatedAt = DateTimeOffset.UtcNow;
            return true;
        }

        return AccountBindingId == accountBindingId;
    }

    internal void SetAutomationBlocked(bool blocked, DateTimeOffset changedAt)
    {
        if (AutomationControlChangedAt >= changedAt)
        {
            return;
        }

        AutomationControlChangedAt = changedAt;
        AutomationBlockedAt = blocked ? changedAt : null;
        if (blocked)
        {
            PendingAiRevision = null;
            NextAiAttemptAt = null;
        }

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
        string source,
        string? transcript = null,
        string? replyToProviderMessageId = null)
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
        Transcript = transcript;
        ReplyToProviderMessageId = replyToProviderMessageId;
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
    public string? Transcript { get; private set; }
    public string? ReplyToProviderMessageId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public DateTimeOffset? ProviderContentChangedAt { get; private set; }
    public DateTimeOffset? ProviderDeletedAt { get; private set; }
    public DateTimeOffset? ProviderReadAt { get; private set; }

    internal bool ApplyProviderContentChange(string? text, DateTimeOffset at, bool deleted)
    {
        if (at < OccurredAt || ProviderDeletedAt is not null || !deleted && ProviderContentChangedAt >= at)
            return false;
        ProviderContentChangedAt = at;
        ProviderDeletedAt = deleted ? at : null;
        Text = deleted ? string.Empty : text ?? string.Empty;
        return true;
    }

    internal void RecordProviderRead(DateTimeOffset at)
    {
        if (Direction == "outbound" && at >= OccurredAt && (ProviderReadAt is null || ProviderReadAt < at))
            ProviderReadAt = at;
    }
}

internal sealed class AdminMessageMedia : Entity<Guid>, IMultiTenant
{
    private AdminMessageMedia() { }

    internal AdminMessageMedia(
        Guid id,
        Guid tenantId,
        Guid conversationId,
        string providerMessageId,
        int ordinal,
        string? providerAttachmentId,
        string kind,
        string? contentType,
        byte[]? bytes,
        string? transcription,
        string? unavailableReason)
        : base(id)
    {
        TenantId = tenantId;
        ConversationId = conversationId;
        ProviderMessageId = providerMessageId;
        Ordinal = ordinal;
        ProviderAttachmentId = providerAttachmentId;
        Kind = kind;
        ContentType = contentType;
        Bytes = bytes;
        Transcription = transcription;
        UnavailableReason = unavailableReason;
    }

    public Guid? TenantId { get; private set; }
    public Guid ConversationId { get; private set; }
    public string ProviderMessageId { get; private set; } = string.Empty;
    public int Ordinal { get; private set; }
    public string? ProviderAttachmentId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public string? ContentType { get; private set; }
    public byte[]? Bytes { get; private set; }
    public string? Transcription { get; private set; }
    public string? UnavailableReason { get; private set; }

    internal void SetContent(string? contentType, byte[] bytes)
    {
        ContentType = contentType;
        Bytes = bytes;
        UnavailableReason = null;
    }

    internal void SetTranscription(string transcription)
    {
        Transcription = transcription;
        UnavailableReason = null;
    }

    internal void SetUnavailable(string reason)
    {
        UnavailableReason = reason;
    }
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
