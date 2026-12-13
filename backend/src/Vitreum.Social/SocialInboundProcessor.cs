using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using System.Text.Json;
namespace Vitreum.Social;

internal interface ISocialEventNormalizer
{
    void Normalize(SocialInboundEvent item);
}

internal sealed class SocialInboundProcessor(IDbContextProvider<VitreumSocialDbContext> contexts, IDataFilter<IMultiTenant> filter, IUnitOfWorkManager units, ISocialEventNormalizer normalizer, IEnumerable<ISocialInboundConsumer> consumers)
{
    internal async Task<bool> ProcessOneAsync(CancellationToken ct)
    {
        using var disabled = filter.Disable();
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        // Transaction lock is released on process death; uncommitted processing is retried.
        var rows = await db.InboundEvents.FromSqlRaw("""
            SELECT * FROM "VitreumSocialInboundEvents" WHERE "ProcessingState" = 'pending' AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= now())
            ORDER BY "ReceivedAt" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (rows.Count == 0) { await uow.CompleteAsync(ct); return false; }
        var item = rows[0];
        item.ProcessingAttempts++;
        item.LastAttemptAt = DateTimeOffset.UtcNow;
        try
        {
            normalizer.Normalize(item);

            if (item.TenantId is { } tenantId)
            {
                var envelope = new SocialInboundEnvelope(
                    tenantId,
                    item.Provider,
                    item.ProviderEventId,
                    item.EventType,
                    item.ProviderAccountId,
                    item.ConversationId,
                    item.ProviderMessageId,
                    item.SenderId,
                    item.Text,
                    item.ObservedAt,
                    item.Historical,
                    item.Actionable,
                    item.PayloadSha256,
                    item.PayloadJson);

                foreach (var consumer in consumers)
                {
                    await consumer.ConsumeAsync(envelope, ct);
                }
            }
        }
        catch (JsonException)
        {
            item.ProcessingState = "failed"; item.ProcessingErrorCode = "invalid_event_shape";
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            item.ProcessingState = item.ProcessingAttempts >= 5 ? "failed" : "pending";
            item.ProcessingErrorCode = "processing_failed";
            item.NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(Math.Pow(2, item.ProcessingAttempts) * 5);
        }
        await db.SaveChangesAsync(ct);
        await uow.CompleteAsync(ct);
        return true;
    }
}
internal sealed class SocialInboundWorker(IServiceScopeFactory scopes, ILogger<SocialInboundWorker> logger) : BackgroundService
{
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
                using var scope = scopes.CreateScope();
                if (await scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>().ProcessOneAsync(stoppingToken)) continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { LogProcessingFailed(logger, exception); }
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }
}
