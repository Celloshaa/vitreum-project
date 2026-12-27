using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Social;

internal sealed class SocialInboundEvent : Entity<Guid>, IMultiTenant
{
    private SocialInboundEvent()
    {
    }

    public Guid? AccountBindingId { get; private set; }
    public Guid? ApiKeyId { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public string ProcessingState { get; set; } = "pending";
    public int ProcessingAttempts { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? ProcessingErrorCode { get; set; }
    public bool Historical { get; set; }
    public string? ProcessingErrorStage { get; set; }

    internal void MarkProcessed()
    {
        ProcessingState = "processed";
        ProcessedAt = DateTimeOffset.UtcNow;
        ProcessingErrorCode = null;
        ProcessingErrorStage = null;
        NextAttemptAt = null;
        PayloadBody = null;
    }

    internal void AwaitMatch()
    {
        ProcessingState = "awaiting_match";
        ProcessingErrorCode = null;
        ProcessingErrorStage = null;
        NextAttemptAt = null;
    }

    internal void Fail(string stage, string code)
    {
        ProcessingState = "failed";
        ProcessingErrorStage = stage;
        ProcessingErrorCode = code;
        NextAttemptAt = null;
    }

    public Guid? TenantId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ProviderEventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string? ProviderAccountId { get; private set; }
    public DateTimeOffset ObservedAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public string PayloadSha256 { get; private set; } = string.Empty;
    internal byte[]? PayloadBody { get; private set; }
}
