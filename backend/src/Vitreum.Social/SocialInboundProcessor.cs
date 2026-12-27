using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;

namespace Vitreum.Social;

internal sealed class SocialInboundProcessor(
    IDbContextProvider<VitreumSocialDbContext> contexts,
    IDataFilter<IMultiTenant> filter,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager units,
    ICorrelationIdProvider correlation,
    ICancellationTokenProvider cancellationTokens,
    IDistributedEventBus events,
    IEnumerable<ISocialReadReceiptApplier> readReceiptAppliers) : ISocialReadReceiptReconciler
{
    private readonly ISocialReadReceiptApplier[] receiptAppliers = readReceiptAppliers.ToArray();

    internal async Task<bool> ProcessOneAsync(CancellationToken ct)
    {
        Guid? receiptId = null;
        var attempt = 0;
        SocialReadReceiptMatch? deferredReceipt = null;
        try
        {
            using (var uow = units.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await contexts.GetDbContextAsync();
                List<SocialInboundEvent> claimed;
                using (filter.Disable())
                {
                    claimed = await db.InboundEvents.FromSqlRaw("""
                        SELECT * FROM "VitreumSocialInboundEvents"
                        WHERE "ProcessingState" = 'pending' AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= now())
                        ORDER BY "ProcessingAttempts", "ReceivedAt" LIMIT 1 FOR UPDATE SKIP LOCKED
                        """).ToListAsync(ct);
                }
                if (claimed.Count == 0)
                {
                    await uow.CompleteAsync(ct);
                    return false;
                }

                var item = claimed[0];
                receiptId = item.Id;
                attempt = ++item.ProcessingAttempts;
                item.LastAttemptAt = DateTimeOffset.UtcNow;
                using var correlationScope = correlation.Change(item.CorrelationId);
                using var tenantScope = currentTenant.Change(item.TenantId);
                using var cancellationScope = cancellationTokens.Use(ct);

                var eventName = item.EventType.StartsWith("social.", StringComparison.Ordinal)
                    ? item.EventType["social.".Length..]
                    : item.EventType;
                if (!ZernioWebhookContractRegistry.Events.TryGetValue(eventName, out var contract))
                {
                    item.Fail("provider_contract", "unsupported_provider_event");
                }
                else if (item.TenantId is not Guid tenantId || item.AccountBindingId is not Guid accountBindingId)
                {
                    item.Fail("tenant_binding", "account_binding_unresolved");
                }
                else
                {
                    try
                    {
                        if (eventName == "message.read" && receiptAppliers.Length > 0)
                        {
                            var delivery = ZernioWebhookContractRegistry.ReadMessageStatus(item);
                            if (delivery.Test == true)
                            {
                                item.MarkProcessed();
                            }
                            else
                            {
                                deferredReceipt = BuildReadReceipt(item, tenantId, accountBindingId, delivery);
                                item.AwaitMatch();
                            }
                        }
                        else
                        {
                            await contract.Dispatch(events, item, new SocialEventContext(
                                tenantId, accountBindingId, item.ProviderEventId, item.ObservedAt));
                            item.MarkProcessed();
                        }
                    }
                    catch (JsonException)
                    {
                        item.Fail("provider_contract", "provider_schema_drift");
                    }
                }

                await uow.CompleteAsync(ct);
            }

            if (deferredReceipt is not null && await ApplyReadReceiptAsync(deferredReceipt, ct))
            {
                await UpdateReceiptStateAsync(deferredReceipt.ReceiptId, "processed", ct);
            }

            return true;
        }
        catch (Exception) when (receiptId.HasValue && !ct.IsCancellationRequested)
        {
            // The failed dispatch has left the transaction. Keep the durable pending
            // event and preserve its payload for the next native notification/restart.
            await RecordRetryAsync(receiptId.Value, attempt, ct);
            return false;
        }
    }

    public async Task<int> ReconcileAwaitingAsync(
        Guid tenantId,
        Guid accountBindingId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || accountBindingId == Guid.Empty || receiptAppliers.Length == 0)
        {
            return 0;
        }

        Guid[] pending;
        using (filter.Disable())
        using (var uow = units.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await contexts.GetDbContextAsync();
            pending = await db.InboundEvents.AsNoTracking()
                .Where(item => item.TenantId == tenantId &&
                               item.AccountBindingId == accountBindingId &&
                               item.ProcessingState == "awaiting_match" &&
                               item.EventType == "social.message.read")
                .OrderBy(item => item.ReceivedAt)
                .Select(item => item.Id)
                .ToArrayAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        var matched = 0;
        foreach (var receiptId in pending)
        {
            SocialInboundEvent? item;
            using (filter.Disable())
            using (var uow = units.Begin(requiresNew: true, isTransactional: false))
            {
                var db = await contexts.GetDbContextAsync();
                item = await db.InboundEvents.AsNoTracking().SingleOrDefaultAsync(
                    row => row.Id == receiptId && row.ProcessingState == "awaiting_match",
                    cancellationToken);
                await uow.CompleteAsync(cancellationToken);
            }

            if (item is null || item.TenantId != tenantId || item.AccountBindingId != accountBindingId)
            {
                continue;
            }

            MessageDeliveryStatusDelivery? delivery = null;
            try
            {
                delivery = ZernioWebhookContractRegistry.ReadMessageStatus(item);
            }
            catch (JsonException)
            {
                await UpdateReceiptStateAsync(receiptId, "failed", cancellationToken);
                continue;
            }

            if (delivery.Test == true)
            {
                if (await UpdateReceiptStateAsync(receiptId, "processed", cancellationToken))
                {
                    matched++;
                }
                continue;
            }

            SocialReadReceiptMatch receipt;
            try
            {
                receipt = BuildReadReceipt(item, tenantId, accountBindingId, delivery);
            }
            catch (JsonException)
            {
                await UpdateReceiptStateAsync(receiptId, "failed", cancellationToken);
                continue;
            }

            if (await ApplyReadReceiptAsync(receipt, cancellationToken) &&
                await UpdateReceiptStateAsync(receiptId, "processed", cancellationToken))
            {
                matched++;
            }
        }

        return matched;
    }

    private static SocialReadReceiptMatch BuildReadReceipt(
        SocialInboundEvent item,
        Guid tenantId,
        Guid accountBindingId,
        MessageDeliveryStatusDelivery delivery)
    {
        if (item.ApiKeyId is not Guid apiKeyId || apiKeyId == Guid.Empty ||
            string.IsNullOrWhiteSpace(delivery.Conversation.Id) ||
            string.IsNullOrWhiteSpace(delivery.Message.PlatformMessageId))
        {
            throw new JsonException();
        }

        return new SocialReadReceiptMatch(
            item.Id,
            tenantId,
            accountBindingId,
            apiKeyId,
            item.ProviderEventId,
            delivery.Conversation.Id,
            delivery.Message.PlatformMessageId,
            delivery.StatusAt.ToUniversalTime(),
            item.ReceivedAt);
    }

    private async Task<bool> ApplyReadReceiptAsync(
        SocialReadReceiptMatch receipt,
        CancellationToken cancellationToken)
    {
        foreach (var applier in receiptAppliers)
        {
            if (await applier.TryApplyAsync(receipt, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<bool> UpdateReceiptStateAsync(Guid receiptId, string state, CancellationToken cancellationToken)
    {
        using var disabled = filter.Disable();
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        var item = await db.InboundEvents.SingleOrDefaultAsync(
            row => row.Id == receiptId && row.ProcessingState == "awaiting_match",
            cancellationToken);
        if (item is null)
        {
            await uow.CompleteAsync(cancellationToken);
            return false;
        }

        if (state == "processed")
        {
            item.MarkProcessed();
        }
        else
        {
            item.Fail("provider_contract", "provider_schema_drift");
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return true;
    }

    private async Task RecordRetryAsync(Guid receiptId, int attempt, CancellationToken ct)
    {
        using var disabled = filter.Disable();
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;
        var previousAttempt = attempt - 1;
        await db.InboundEvents
            .Where(item => item.Id == receiptId &&
                item.ProcessingState == "pending" && item.ProcessingAttempts == previousAttempt)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.ProcessingAttempts, attempt)
                .SetProperty(item => item.LastAttemptAt, (DateTimeOffset?)now)
                .SetProperty(item => item.ProcessingErrorCode, "processing_failed")
                .SetProperty(item => item.ProcessingErrorStage, "dispatch")
                .SetProperty(item => item.NextAttemptAt, (DateTimeOffset?)null), ct);
        await uow.CompleteAsync(ct);
    }

    internal async Task<DateTimeOffset?> GetNextRetryAsync(CancellationToken ct)
    {
        using var disabled = filter.Disable();
        using var uow = units.Begin(requiresNew: true, isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;
        var deadline = await db.InboundEvents
            .Where(item => item.ProcessingState == "pending" && item.NextAttemptAt > now)
            .MinAsync(item => item.NextAttemptAt, ct);
        await uow.CompleteAsync(ct);
        return deadline;
    }
}
internal sealed class SocialInboundWorker(IServiceScopeFactory scopes, ILogger<SocialInboundWorker> logger) : BackgroundService
{
    private const string Channel = "vitreum_social_receipts";
    internal const string NotifySql = "NOTIFY " + Channel;

    private static readonly Action<ILogger, Exception?> LogProcessingFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, nameof(LogProcessingFailed)),
            "Social inbound processing failed; pending work remains durable.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ListenAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                LogProcessingFailed(logger, exception);
            }
        }
    }

    private async Task ListenAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IConnectionStringResolver>();
        await using var listener = new NpgsqlConnection(await resolver.ResolveAsync());
        await listener.OpenAsync(ct);
        await using (var subscribe = new NpgsqlCommand("LISTEN " + Channel, listener))
        {
            await subscribe.ExecuteNonQueryAsync(ct);
        }

        var processor = scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
        while (!ct.IsCancellationRequested)
        {
            // Read the next deadline before claiming work so it cannot pass unnoticed
            // between an empty claim and the deadline query.
            var deadline = await processor.GetNextRetryAsync(ct);
            if (await processor.ProcessOneAsync(ct))
            {
                while (await processor.ProcessOneAsync(ct)) { }
                continue;
            }

            if (deadline is null)
            {
                await listener.WaitAsync(ct);
                continue;
            }

            var remaining = deadline.Value - DateTimeOffset.UtcNow;
            if (remaining.TotalMilliseconds >= 1)
            {
                await listener.WaitAsync(remaining, ct);
            }
        }
    }
}
