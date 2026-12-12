using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Social;

public enum SocialWebhookDisposition
{
    Accepted,
    Duplicate,
    ConflictingDuplicate,
    InvalidSignature,
    InvalidPayload,
    Ignored
}

public sealed record SocialInboundEventReceipt(
    Guid IngressId,
    string ProviderEventId,
    Guid TenantId,
    string EventType,
    string ProviderAccountId,
    string? ConversationId,
    string? ProviderMessageId,
    string? SenderId,
    string? Text,
    DateTimeOffset ObservedAt,
    DateTimeOffset ReceivedAt,
    string PayloadSha256);

public sealed record SocialWebhookResult(
    SocialWebhookDisposition Disposition,
    SocialInboundEventReceipt? Event);

internal sealed record ZernioWebhookContract(string Secret)
{
    internal static ZernioWebhookContract FromConfiguration(IConfiguration configuration)
    {
        var secret = configuration["ZERNIO_WEBHOOK_SECRET"];
        return new ZernioWebhookContract(secret?.Trim() ?? string.Empty);
    }
}

public interface IZernioWebhookIngress
{
    Task<SocialWebhookResult> AcceptAsync(
        ReadOnlyMemory<byte> rawBody,
        string? signature,
        CancellationToken cancellationToken = default);
}

internal sealed class ZernioWebhookIngress : IZernioWebhookIngress
{
    private const string ProviderName = "zernio";

    private readonly ZernioWebhookContract _contract;
    private readonly IDbContextProvider<VitreumSocialDbContext> _dbContextProvider;
    private readonly IDataFilter<IMultiTenant> _tenantFilter;
    private readonly ICurrentTenant _currentTenant;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public ZernioWebhookIngress(
        ZernioWebhookContract contract,
        IDbContextProvider<VitreumSocialDbContext> dbContextProvider,
        IDataFilter<IMultiTenant> tenantFilter,
        ICurrentTenant currentTenant,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _contract = contract;
        _dbContextProvider = dbContextProvider;
        _tenantFilter = tenantFilter;
        _currentTenant = currentTenant;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task<SocialWebhookResult> AcceptAsync(
        ReadOnlyMemory<byte> rawBody,
        string? signature,
        CancellationToken cancellationToken = default)
    {
        if (!HasValidSignature(rawBody.Span, signature))
        {
            return new SocialWebhookResult(SocialWebhookDisposition.InvalidSignature, null);
        }

        ParsedIncomingMessage? parsed;
        try
        {
            parsed = ParseIncomingMessage(rawBody);
        }
        catch (JsonException)
        {
            return new SocialWebhookResult(SocialWebhookDisposition.InvalidPayload, null);
        }

        if (parsed is null)
        {
            return new SocialWebhookResult(SocialWebhookDisposition.Ignored, null);
        }

        InstagramAccountBinding? binding;
        using (_tenantFilter.Disable())
        using (var lookupUow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    account => account.ProviderAccountId == parsed.AccountId && account.Connected,
                    cancellationToken);
            await lookupUow.CompleteAsync(cancellationToken);
        }

        if (binding?.TenantId is not Guid tenantId)
        {
            return new SocialWebhookResult(SocialWebhookDisposition.Ignored, null);
        }

        var payloadSha256 = Convert.ToHexStringLower(SHA256.HashData(rawBody.Span));
        var payloadJson = Encoding.UTF8.GetString(rawBody.Span);
        var receivedAt = DateTimeOffset.UtcNow;
        var ingressId = Guid.NewGuid();

        using (_currentTenant.Change(tenantId))
        using (var persistUow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();

            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($$"""
                INSERT INTO "VitreumSocialInboundEvents"
                    ("Id", "TenantId", "Provider", "ProviderEventId", "EventType",
                     "ProviderAccountId", "ConversationId", "ProviderMessageId", "SenderId",
                     "Text", "ObservedAt", "ReceivedAt", "PayloadSha256", "PayloadJson")
                VALUES
                    ({{ingressId}}, {{tenantId}}, {{ProviderName}}, {{parsed.EventId}}, {{parsed.EventType}},
                     {{parsed.AccountId}}, {{parsed.ConversationId}}, {{parsed.ProviderMessageId}}, {{parsed.SenderId}},
                     {{parsed.Text}}, {{parsed.ObservedAt}}, {{receivedAt}}, {{payloadSha256}}, CAST({{payloadJson}} AS jsonb))
                ON CONFLICT ("Provider", "ProviderEventId") DO NOTHING
                """, cancellationToken);

            SocialInboundEvent persisted;
            using (_tenantFilter.Disable())
            {
                persisted = await db.InboundEvents
                    .AsNoTracking()
                    .SingleAsync(
                        item => item.Provider == ProviderName && item.ProviderEventId == parsed.EventId,
                        cancellationToken);
            }

            await persistUow.CompleteAsync(cancellationToken);

            if (persisted.TenantId != tenantId ||
                !string.Equals(persisted.ProviderAccountId, parsed.AccountId, StringComparison.Ordinal))
            {
                return new SocialWebhookResult(SocialWebhookDisposition.ConflictingDuplicate, null);
            }

            var receipt = ToReceipt(persisted);
            if (inserted == 1)
            {
                return new SocialWebhookResult(SocialWebhookDisposition.Accepted, receipt);
            }

            return new SocialWebhookResult(
                string.Equals(persisted.PayloadSha256, payloadSha256, StringComparison.Ordinal)
                    ? SocialWebhookDisposition.Duplicate
                    : SocialWebhookDisposition.ConflictingDuplicate,
                receipt);
        }
    }

    private bool HasValidSignature(ReadOnlySpan<byte> rawBody, string? signature)
    {
        if (string.IsNullOrWhiteSpace(_contract.Secret) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        byte[] actual;
        try
        {
            actual = Convert.FromHexString(signature.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(_contract.Secret), rawBody);
        return actual.Length == expected.Length &&
            CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static ParsedIncomingMessage? ParseIncomingMessage(ReadOnlyMemory<byte> rawBody)
    {
        using var document = JsonDocument.Parse(rawBody);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Object required.");

        var providerEventType = ReadRequiredString(root, "event");
        if (!SupportedEvents.Contains(providerEventType)) return null;
        var eventId = ReadRequiredString(root, "id");
        var accountId = ReadAccountId(root);
        return new ParsedIncomingMessage(eventId, accountId, null, null, null, null, DateTimeOffset.UtcNow, "social." + providerEventType);
    }

    internal static readonly HashSet<string> SupportedEvents = new(StringComparer.Ordinal)
    {
        "account.connected",
        "account.disconnected",
        "account.reconnected",
        "account.restricted",
        "account.recovered",
        "message.received",
        "message.sent",
        "message.edited",
        "message.deleted",
        "message.read",
        "reaction.received",
        "referral.received",
        "comment.received",
        "mention.received",
        "conversation.started",
        "conversation.control_changed",
        "post.scheduled",
        "post.pending_approval",
        "post.published",
        "post.partial",
        "post.failed",
        "post.cancelled",
        "post.platform.published",
        "post.platform.failed",
        "post.platform.deleted",
        "post.external.created",
        "post.external.updated",
        "post.external.deleted",
        "post.tracking_completed",
        "analytics.synced"
    };

    private static SocialInboundEventReceipt ToReceipt(SocialInboundEvent item)
    {
        return new SocialInboundEventReceipt(
            item.Id,
            item.ProviderEventId,
            item.TenantId!.Value,
            item.EventType,
            item.ProviderAccountId,
            item.ConversationId,
            item.ProviderMessageId,
            item.SenderId,
            item.Text,
            item.ObservedAt,
            item.ReceivedAt,
            item.PayloadSha256);
    }

    private static string ReadAccountId(JsonElement root)
    {
        if (root.TryGetProperty("account", out var account) && account.ValueKind == JsonValueKind.Object)
        {
            var nested = ReadString(account, "accountId") ?? ReadString(account, "id");
            if (!string.IsNullOrWhiteSpace(nested))
            {
                return nested;
            }
        }

        return ReadRequiredString(root, "accountId");
    }

    private static string? ReadNestedString(JsonElement element, string objectName, string propertyName)
    {
        return element.TryGetProperty(objectName, out var nested) && nested.ValueKind == JsonValueKind.Object
            ? ReadString(nested, propertyName)
            : null;
    }

    private static string? ReadOptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"{name} is invalid");
        }

        return value.GetString();
    }

    private static string ReadRequiredString(JsonElement element, string name)
    {
        return ReadString(element, name) ?? throw new JsonException($"{name} is required");
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private sealed record ParsedIncomingMessage(
        string EventId,
        string AccountId,
        string? ConversationId,
        string? ProviderMessageId,
        string? SenderId,
        string? Text,
        DateTimeOffset ObservedAt,
        string EventType);
}
