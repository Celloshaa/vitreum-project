using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Social;

internal sealed class SocialInboundEvent : Entity<Guid>, IMultiTenant
{
    private SocialInboundEvent()
    {
    }

    internal SocialInboundEvent(
        Guid id,
        Guid tenantId,
        string provider,
        string providerEventId,
        string eventType,
        string providerAccountId,
        string? conversationId,
        string? providerMessageId,
        string? senderId,
        string? text,
        DateTimeOffset observedAt,
        DateTimeOffset receivedAt,
        string payloadSha256,
        string payloadJson)
        : base(id)
    {
        TenantId = tenantId;
        Provider = provider;
        ProviderEventId = providerEventId;
        EventType = eventType;
        ProviderAccountId = providerAccountId;
        ConversationId = conversationId;
        ProviderMessageId = providerMessageId;
        SenderId = senderId;
        Text = text;
        ObservedAt = observedAt;
        ReceivedAt = receivedAt;
        PayloadSha256 = payloadSha256;
        PayloadJson = payloadJson;
    }

    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public string ProcessingState { get; set; } = "pending";
    public int ProcessingAttempts { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? ProcessingErrorCode { get; set; }
    public bool Historical { get; set; }
    public bool Actionable { get; set; }
    internal void Normalize(string? conversation, string? message, string? sender, string? text, bool historical, bool actionable)
    {
        ConversationId = conversation; ProviderMessageId = message; SenderId = sender; Text = text;
        Historical = historical; Actionable = actionable && !historical;
        ProcessingState = "processed"; ProcessedAt = DateTimeOffset.UtcNow;
        ProcessingErrorCode = null; NextAttemptAt = null;
    }
    public Guid? TenantId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ProviderEventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string ProviderAccountId { get; private set; } = string.Empty;
    public string? ConversationId { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public string? SenderId { get; private set; }
    public string? Text { get; private set; }
    public DateTimeOffset ObservedAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public string PayloadSha256 { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
}
