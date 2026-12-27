namespace Vitreum.Social;

public sealed record SocialMessageReceivedEto(
    Guid TenantId,
    Guid? AccountBindingId,
    string Provider,
    string ProviderEventId,
    string ConversationId,
    string? ProviderMessageId,
    string SenderId,
    string? Text,
    DateTimeOffset ObservedAt,
    bool Historical,
    bool Actionable,
    string? Transcript = null,
    string? QuotedMessageId = null,
    string? CounterpartyId = null,
    bool Outgoing = false);
