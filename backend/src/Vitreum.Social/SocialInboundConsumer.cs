namespace Vitreum.Social;

public sealed record SocialInboundEnvelope(
    Guid TenantId,
    string Provider,
    string ProviderEventId,
    string EventType,
    string ProviderAccountId,
    string? ConversationId,
    string? ProviderMessageId,
    string? SenderId,
    string? Text,
    DateTimeOffset ObservedAt,
    bool Historical,
    bool Actionable,
    string PayloadSha256,
    string ProviderPayloadJson);

public interface ISocialInboundConsumer
{
    Task ConsumeAsync(
        SocialInboundEnvelope item,
        CancellationToken cancellationToken = default);
}
