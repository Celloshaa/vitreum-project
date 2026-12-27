using System.Text.Json;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

internal static class ConversationInteractionTypes
{
    public const string KbChat = "kb_chat";
    public const string Dm = "dm";
    public const string Comment = "comment";

    public static bool IsNative(string value) => value is Dm or Comment;
}

internal static class ConversationAutomationModes
{
    public const string Ai = "ai";
    public const string Human = "human";
    public const string Quarantined = "quarantined";
}

internal static class ConversationHandoffStates
{
    public const string Open = "open";
    public const string Resolved = "resolved";
}

internal static class ConversationActors
{
    public const string Customer = "customer";
    public const string Page = "page";
    public const string Assistant = "assistant";
    public const string Human = "human";
    public const string Tool = "tool";
    public const string Owner = "owner";
}

internal static class ConversationContentStates
{
    public const string Observed = "observed";
    public const string Edited = "edited";
    public const string Deleted = "deleted";
    public const string Unresolvable = "unresolvable";
}

internal static class ConversationVisibilities
{
    public const string Visible = "visible";
    public const string Hidden = "hidden";
    public const string Unknown = "unknown";
}

internal static class ConversationContinuationStatuses
{
    public const string Pending = "pending";
    public const string Claimed = "claimed";
    public const string Completed = "completed";
}

internal sealed class ConversationTransientState
{
    public ConversationClaimState? Claim { get; set; }
    public List<ConversationContinuationState> Continuations { get; set; } = [];
    public ConversationCompactionProgressState? Compaction { get; set; }
}

internal sealed class ConversationClaimState
{
    public Guid ClaimToken { get; set; }
    public Guid SourceTurnId { get; set; }
}

internal sealed class ConversationContinuationState
{
    public Guid SourceTurnId { get; set; }
    public string Status { get; set; } = ConversationContinuationStatuses.Pending;
    public string? Kind { get; set; }
    public string? SourceIdentity { get; set; }
    public List<string>? Capabilities { get; set; }
    public List<string>? MissingFields { get; set; }
    public List<Guid>? RelatedItemIds { get; set; }
}

internal sealed class ConversationCompactionProgressState
{
    public long Boundary { get; set; }
    public string? RunningSummary { get; set; }
    public List<ConversationCompactionCoverageState> Covered { get; set; } = [];
}

internal sealed class ConversationCompactionCoverageState
{
    public string MessageId { get; set; } = string.Empty;
    public string? TextField { get; set; }
    public int? Start { get; set; }
    public int? End { get; set; }
}

internal static class ConversationTransientJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static ConversationTransientState Read(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? new ConversationTransientState()
            : JsonSerializer.Deserialize<ConversationTransientState>(value, Options)
              ?? new ConversationTransientState();

    public static string? Write(ConversationTransientState state)
    {
        state.Continuations = state.Continuations
            .GroupBy(item => item.SourceTurnId)
            .Select(group => group.Last())
            .ToList();
        if (state.Compaction is not null)
        {
            state.Compaction.Covered = (state.Compaction.Covered ?? [])
                .Where(item => !string.IsNullOrWhiteSpace(item.MessageId))
                .GroupBy(item => (item.MessageId, item.TextField, item.Start, item.End))
                .Select(group => group.Last())
                .ToList();
            if (state.Compaction.Covered.Count == 0 ||
                string.IsNullOrWhiteSpace(state.Compaction.RunningSummary))
            {
                state.Compaction = null;
            }
        }

        if (state.Continuations.Count == 0)
        {
            state.Claim = null;
        }

        if (state.Claim is not null &&
            state.Continuations.All(item => item.SourceTurnId != state.Claim.SourceTurnId))
        {
            state.Claim = null;
        }

        if (state.Continuations.Count == 0 && state.Compaction is null)
        {
            return null;
        }

        return JsonSerializer.Serialize(state, Options);
    }
}

internal sealed class Conversation : Entity<Guid>, IMultiTenant
{
    private Conversation()
    {
    }

    internal Conversation(
        Guid id,
        Guid tenantId,
        Guid ownerUserId,
        Guid? bindingId,
        long? bindingGeneration,
        string platform,
        string counterpartyNamespace,
        string counterpartyNativeId,
        string interactionType,
        DateTimeOffset now)
        : base(id)
    {
        TenantId = tenantId;
        OwnerUserId = ownerUserId;
        BindingId = bindingId;
        BindingGeneration = bindingGeneration;
        Platform = platform;
        CounterpartyNamespace = counterpartyNamespace;
        CounterpartyNativeId = counterpartyNativeId;
        InteractionType = interactionType;
        AutomationMode = string.Equals(interactionType, ConversationInteractionTypes.KbChat, StringComparison.Ordinal)
            ? ConversationAutomationModes.Human
            : ConversationAutomationModes.Ai;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid? TenantId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid? BindingId { get; private set; }
    public long? BindingGeneration { get; private set; }
    public string Platform { get; private set; } = string.Empty;
    public string CounterpartyNamespace { get; private set; } = string.Empty;
    public string CounterpartyNativeId { get; private set; } = string.Empty;
    public string InteractionType { get; private set; } = string.Empty;
    public long Revision { get; private set; }
    public string AutomationMode { get; private set; } = ConversationAutomationModes.Ai;
    public string? Transient { get; private set; }
    public string? CompactionSummary { get; private set; }
    public long? CompactedThroughSequence { get; private set; }
    public bool ProviderStandby { get; private set; }
    public DateTimeOffset? ProviderControlChangedAt { get; private set; }
    public DateTimeOffset? AutomationBlockedAt { get; private set; }
    public DateTimeOffset? AutomationControlChangedAt { get; private set; }
    public DateTimeOffset? LastInboundAt { get; private set; }
    public DateTimeOffset? LastOutboundAt { get; private set; }
    public string? HandoffReason { get; private set; }
    public Guid? HandoffSourceMessageId { get; private set; }
    public DateTimeOffset? HandoffAt { get; private set; }
    public string? HandoffState { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal void SetRevision(long revision, DateTimeOffset now)
    {
        if (revision < Revision)
        {
            throw new InvalidOperationException("Conversation revision cannot move backwards.");
        }

        Revision = revision;
        UpdatedAt = now;
    }

    internal void SetCompaction(string summary, long throughSequence, DateTimeOffset now)
    {
        CompactionSummary = summary;
        CompactedThroughSequence = throughSequence;
        UpdatedAt = now;
    }

    internal void RecordInbound(DateTimeOffset occurredAt, DateTimeOffset now)
    {
        if (LastInboundAt is null || occurredAt > LastInboundAt)
        {
            LastInboundAt = occurredAt;
        }

        UpdatedAt = now;
    }

    internal void RecordOutbound(DateTimeOffset occurredAt, DateTimeOffset now)
    {
        if (LastOutboundAt is null || occurredAt > LastOutboundAt)
        {
            LastOutboundAt = occurredAt;
        }

        UpdatedAt = now;
    }

    internal void SetTransient(ConversationTransientState state, DateTimeOffset now)
    {
        Transient = ConversationTransientJson.Write(state);
        UpdatedAt = now;
    }

    internal ConversationTransientState ReadTransient() => ConversationTransientJson.Read(Transient);

    internal void SetAutomationMode(string mode, DateTimeOffset now)
    {
        AutomationMode = mode;
        if (string.Equals(mode, ConversationAutomationModes.Ai, StringComparison.Ordinal) &&
            string.Equals(HandoffState, ConversationHandoffStates.Open, StringComparison.Ordinal))
        {
            HandoffState = ConversationHandoffStates.Resolved;
        }

        UpdatedAt = now;
    }

    internal void RecordHandoff(Guid sourceMessageId, string reason, DateTimeOffset now)
    {
        var normalized = reason.Trim();
        if (sourceMessageId == Guid.Empty || string.IsNullOrWhiteSpace(normalized))
        {
            throw new ArgumentException("A handoff requires a source message and reason.");
        }

        if (HandoffAt is not null &&
            HandoffSourceMessageId == sourceMessageId &&
            string.Equals(HandoffReason, normalized, StringComparison.Ordinal))
        {
            if (string.Equals(HandoffState, ConversationHandoffStates.Open, StringComparison.Ordinal))
            {
                AutomationMode = ConversationAutomationModes.Human;
                UpdatedAt = now;
            }

            return;
        }

        HandoffReason = normalized;
        HandoffSourceMessageId = sourceMessageId;
        HandoffAt = now;
        HandoffState = ConversationHandoffStates.Open;
        AutomationMode = ConversationAutomationModes.Human;
        UpdatedAt = now;
        FenceClaim();
    }

    internal void SetProviderControl(bool standby, DateTimeOffset changedAt)
    {
        if (ProviderControlChangedAt >= changedAt)
        {
            return;
        }

        ProviderControlChangedAt = changedAt;
        ProviderStandby = standby;
        FenceClaim();

        UpdatedAt = DateTimeOffset.UtcNow;
    }

    internal void SetAutomationBlocked(bool blocked, DateTimeOffset changedAt)
    {
        if (AutomationControlChangedAt >= changedAt)
        {
            return;
        }

        AutomationControlChangedAt = changedAt;
        AutomationBlockedAt = blocked ? changedAt : null;
        FenceClaim();

        UpdatedAt = DateTimeOffset.UtcNow;
    }

    internal void FenceClaim()
    {
        var transient = ReadTransient();
        if (transient.Claim is null)
        {
            return;
        }

        transient.Claim = null;
        foreach (var continuation in transient.Continuations.Where(
                     item => item.Status == ConversationContinuationStatuses.Claimed))
        {
            continuation.Status = ConversationContinuationStatuses.Pending;
        }

        Transient = ConversationTransientJson.Write(transient);
    }
}

internal sealed class ConversationMessage : Entity<Guid>, IMultiTenant
{
    private ConversationMessage()
    {
    }

    internal ConversationMessage(
        Guid id,
        Guid tenantId,
        Guid conversationId,
        long sequence,
        string sourceIdentity,
        string actor,
        string? authorIdentityNamespace,
        string? authorNativeId,
        string text,
        string? transcript,
        DateTimeOffset? occurredAt,
        DateTimeOffset recordedAt,
        string? providerThreadId,
        string? providerMessageId,
        string? postId,
        string? parentProviderMessageId,
        Guid? replyToMessageId,
        string contentState,
        string visibility,
        DateTimeOffset? sourceUpdatedAt,
        string? resultReferences)
        : base(id)
    {
        TenantId = tenantId;
        ConversationId = conversationId;
        Sequence = sequence;
        SourceIdentity = sourceIdentity;
        Actor = actor;
        AuthorIdentityNamespace = authorIdentityNamespace;
        AuthorNativeId = authorNativeId;
        Text = text;
        Transcript = transcript;
        OccurredAt = occurredAt;
        RecordedAt = recordedAt;
        ProviderThreadId = providerThreadId;
        ProviderMessageId = providerMessageId;
        PostId = postId;
        ParentProviderMessageId = parentProviderMessageId;
        ReplyToMessageId = replyToMessageId;
        ContentState = contentState;
        Visibility = visibility;
        SourceUpdatedAt = sourceUpdatedAt;
        ResultReferences = resultReferences;
    }

    public Guid? TenantId { get; private set; }
    public Guid ConversationId { get; private set; }
    public long Sequence { get; private set; }
    public string SourceIdentity { get; private set; } = string.Empty;
    public string Actor { get; private set; } = string.Empty;
    public string? AuthorIdentityNamespace { get; private set; }
    public string? AuthorNativeId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public string? Transcript { get; private set; }
    public DateTimeOffset? OccurredAt { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }
    public string? ProviderThreadId { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public string? PostId { get; private set; }
    public string? ParentProviderMessageId { get; private set; }
    public Guid? ReplyToMessageId { get; private set; }
    public string ContentState { get; private set; } = ConversationContentStates.Observed;
    public string Visibility { get; private set; } = ConversationVisibilities.Visible;
    public DateTimeOffset? SourceUpdatedAt { get; private set; }
    public string? ResultReferences { get; private set; }

    internal void CompleteTranscript(string? transcript)
    {
        if (string.IsNullOrWhiteSpace(Transcript) && !string.IsNullOrWhiteSpace(transcript))
        {
            Transcript = transcript.Trim();
        }
    }

    internal void RecordDeliveryPart(
        int partIndex,
        string state,
        string? resourceId,
        string? providerRequestId,
        DateTimeOffset? occurredAt,
        DateTimeOffset now)
    {
        if (!ConversationDeliveryReferences.TrySetPartState(
                ResultReferences,
                partIndex,
                state,
                resourceId,
                providerRequestId,
                now,
                out var updated))
        {
            return;
        }

        ResultReferences = updated;
        if (!ConversationDeliveryStates.IsDelivered(state))
        {
            return;
        }

        if (OccurredAt is null && occurredAt is not null)
        {
            OccurredAt = occurredAt;
        }

        if (partIndex == 0 && ProviderMessageId is null && !string.IsNullOrWhiteSpace(resourceId))
        {
            ProviderMessageId = resourceId;
        }
    }

    internal bool RecordProviderRead(int partIndex, DateTimeOffset at)
    {
        if (Actor is not (ConversationActors.Assistant or ConversationActors.Human or ConversationActors.Page) ||
            OccurredAt is null ||
            at < OccurredAt)
        {
            return false;
        }

        if (!ConversationDeliveryReferences.TryMarkRead(ResultReferences, partIndex, at, out var updated))
        {
            return false;
        }

        ResultReferences = updated;
        return true;
    }
}

internal sealed class ConversationMedia : Entity<Guid>, IMultiTenant
{
    private ConversationMedia()
    {
    }

    internal ConversationMedia(
        Guid id,
        Guid tenantId,
        Guid messageId,
        int ordinal,
        string kind,
        string? contentType,
        byte[]? bytes,
        string? providerAttachmentId,
        string? sourceReference,
        string? unavailableReason)
        : base(id)
    {
        TenantId = tenantId;
        MessageId = messageId;
        Ordinal = ordinal;
        Kind = kind;
        ContentType = contentType;
        Bytes = bytes;
        ProviderAttachmentId = providerAttachmentId;
        SourceReference = sourceReference;
        UnavailableReason = unavailableReason;
    }

    public Guid? TenantId { get; private set; }
    public Guid MessageId { get; private set; }
    public int Ordinal { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public string? ContentType { get; private set; }
    public byte[]? Bytes { get; private set; }
    public string? ProviderAttachmentId { get; private set; }
    public string? SourceReference { get; private set; }
    public string? UnavailableReason { get; private set; }

    internal void SetContent(string? contentType, byte[] bytes)
    {
        ContentType = contentType;
        Bytes = bytes;
        UnavailableReason = null;
    }

    internal void SetUnavailable(string reason)
    {
        UnavailableReason = reason;
    }

    internal void Update(
        string kind,
        string? contentType,
        byte[]? bytes,
        string? providerAttachmentId,
        string? sourceReference,
        string? unavailableReason)
    {
        Kind = kind;
        ContentType = contentType;
        Bytes = bytes;
        ProviderAttachmentId = providerAttachmentId;
        SourceReference = sourceReference;
        UnavailableReason = unavailableReason;
    }
}

internal sealed class ConversationEffectLink
{
    private ConversationEffectLink()
    {
    }

    internal ConversationEffectLink(Guid messageId, int partIndex, Guid operationId)
    {
        MessageId = messageId;
        PartIndex = partIndex;
        OperationId = operationId;
    }

    public Guid MessageId { get; private set; }
    public int PartIndex { get; private set; }
    public Guid OperationId { get; private set; }
}
