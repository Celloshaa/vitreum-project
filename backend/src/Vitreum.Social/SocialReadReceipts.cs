namespace Vitreum.Social;

public sealed record SocialReadReceiptMatch(
    Guid ReceiptId,
    Guid TenantId,
    Guid AccountBindingId,
    Guid ApiKeyId,
    string ProviderEventId,
    string ConversationId,
    string PlatformMessageId,
    DateTimeOffset StatusAt,
    DateTimeOffset ReceivedAt);

public interface ISocialReadReceiptApplier
{
    Task<bool> TryApplyAsync(SocialReadReceiptMatch receipt, CancellationToken cancellationToken = default);
}

public interface ISocialReadReceiptReconciler
{
    Task<int> ReconcileAwaitingAsync(Guid tenantId, Guid accountBindingId, CancellationToken cancellationToken = default);
}
