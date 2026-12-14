using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;

namespace Vitreum.Social;

public enum SocialWebhookDisposition
{
    Accepted,
    Duplicate,
    ConflictingDuplicate,
    InvalidSignature,
    InvalidPayload,
    Ignored,
    Quarantined
}

public sealed record SocialInboundEventReceipt(
    Guid IngressId,
    string ProviderEventId,
    Guid? TenantId,
    string EventType,
    string? ProviderAccountId,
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
    private readonly ICorrelationIdProvider _correlation;

    public ZernioWebhookIngress(
        ZernioWebhookContract contract,
        IDbContextProvider<VitreumSocialDbContext> dbContextProvider,
        IDataFilter<IMultiTenant> tenantFilter,
        ICurrentTenant currentTenant,
        IUnitOfWorkManager unitOfWorkManager,
        ICorrelationIdProvider correlation)
    {
        _contract = contract;
        _dbContextProvider = dbContextProvider;
        _tenantFilter = tenantFilter;
        _currentTenant = currentTenant;
        _unitOfWorkManager = unitOfWorkManager;
        _correlation = correlation;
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

        WebhookEnvelope parsed;
        try
        {
            parsed = ReadEnvelope(rawBody);
        }
        catch (JsonException)
        {
            return new SocialWebhookResult(SocialWebhookDisposition.InvalidPayload, null);
        }

        InstagramAccountBinding? binding;
        using (_tenantFilter.Disable())
        using (var lookupUow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    account => account.ProviderAccountId == parsed.AccountId,
                    cancellationToken);
            await lookupUow.CompleteAsync(cancellationToken);
        }

        var tenantId = binding?.TenantId;
        if (tenantId is null && parsed.AccountId is not null)
        {
            return new SocialWebhookResult(SocialWebhookDisposition.Ignored, null);
        }

        var payloadSha256 = Convert.ToHexStringLower(SHA256.HashData(rawBody.Span));
        var payloadBody = rawBody.ToArray();
        var receivedAt = DateTimeOffset.UtcNow;
        var ingressId = Guid.NewGuid();

        using (_currentTenant.Change(tenantId))
        using (var persistUow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();

            var error = parsed.ContractError ?? (tenantId is null ? "account_binding_unresolved" : null);
            var stage = parsed.ContractError is not null ? "provider_contract" : error is not null ? "tenant_binding" : null;
            var state = error is null ? "pending" : "failed";
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($$"""
                INSERT INTO "VitreumSocialInboundEvents"
                    ("Id", "TenantId", "Provider", "ProviderEventId", "EventType",
                     "ProviderAccountId", "ObservedAt", "ReceivedAt", "PayloadSha256", "PayloadBody",
                     "AccountBindingId", "CorrelationId", "ProcessingState", "ProcessingErrorStage", "ProcessingErrorCode")
                VALUES
                    ({{ingressId}}, {{tenantId}}, {{ProviderName}}, {{parsed.EventId}}, {{parsed.EventType}},
                     {{parsed.AccountId}}, {{parsed.ObservedAt}}, {{receivedAt}}, {{payloadSha256}}, {{payloadBody}},
                     {{binding?.Id}}, {{_correlation.Get()}}, {{state}}, {{stage}}, {{error}})
                ON CONFLICT ("Provider", "ProviderEventId") DO NOTHING
                """, cancellationToken);

            if (inserted == 1 && error is null)
            {
                await db.Database.ExecuteSqlRawAsync(SocialInboundWorker.NotifySql, cancellationToken);
            }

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
                return new SocialWebhookResult(error is null
                    ? SocialWebhookDisposition.Accepted
                    : SocialWebhookDisposition.Quarantined, receipt);
            }

            return new SocialWebhookResult(
                string.Equals(persisted.PayloadSha256, payloadSha256, StringComparison.Ordinal)
                    ? persisted.ProcessingState == "failed"
                        ? SocialWebhookDisposition.Quarantined
                        : SocialWebhookDisposition.Duplicate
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

    private static WebhookEnvelope ReadEnvelope(ReadOnlyMemory<byte> rawBody)
    {
        using var document = JsonDocument.Parse(rawBody);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Object required.");

        var providerEventType = ReadRequiredString(root, "event");
        var supported = ZernioWebhookContractRegistry.Events.TryGetValue(providerEventType, out var contract);
        var eventId = ReadRequiredString(root, "id");
        var observedAt = root.TryGetProperty("timestamp", out var timestamp) &&
            timestamp.ValueKind == JsonValueKind.String &&
            timestamp.TryGetDateTimeOffset(out var observed)
                ? observed.ToUniversalTime()
                : DateTimeOffset.UtcNow;
        var eventType = "social." + providerEventType;
        if (!supported)
            return new WebhookEnvelope(eventId, null, observedAt, eventType,
                ZernioWebhookContractRegistry.QuarantineReason(providerEventType, rawBody.Span));

        try
        {
            return new WebhookEnvelope(eventId, ReadAccountId(root, contract!.DeliveryType), observedAt, eventType, null);
        }
        catch (JsonException)
        {
            return new WebhookEnvelope(eventId, null, observedAt, eventType, "provider_schema_drift");
        }
    }

    private static SocialInboundEventReceipt ToReceipt(SocialInboundEvent item)
    {
        return new SocialInboundEventReceipt(
            item.Id,
            item.ProviderEventId,
            item.TenantId,
            item.EventType,
            item.ProviderAccountId,
            item.ObservedAt,
            item.ReceivedAt,
            item.PayloadSha256);
    }

    private static string? ReadAccountId(JsonElement root, Type deliveryType)
    {
        if (deliveryType == typeof(PostDelivery))
        {
            if (!root.TryGetProperty("post", out var post) || post.ValueKind != JsonValueKind.Object ||
                !post.TryGetProperty("platforms", out var targets) || targets.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException();
            }

            var instagramTargets = targets.EnumerateArray()
                .Where(target => target.ValueKind == JsonValueKind.Object && ReadString(target, "platform") == "instagram")
                .Select(target => ReadString(target, "accountId"))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            return instagramTargets.Length == 1 ? instagramTargets[0] : null;
        }

        var routingField = deliveryType == typeof(PostTrackingCompletedDelivery) ||
            deliveryType == typeof(PostAuthenticityChangedDelivery) ? "post" : "account";
        if (!root.TryGetProperty(routingField, out var account) || account.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException();
        }
        if (ReadString(account, "platform") != "instagram") return null;

        var providerId = ReadString(account, "accountId");
        var alias = routingField == "account" ? ReadString(account, "id") : null;
        if (providerId is not null && alias is not null && !string.Equals(providerId, alias, StringComparison.Ordinal))
        {
            throw new JsonException();
        }
        return providerId ?? alias ?? throw new JsonException();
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

    private sealed record WebhookEnvelope(
        string EventId,
        string? AccountId,
        DateTimeOffset ObservedAt,
        string EventType,
        string? ContractError);
}
