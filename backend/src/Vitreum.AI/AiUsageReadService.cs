using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Vitreum.AI;

public sealed record AiUsageTotals(
    long InvocationCount,
    long ProviderInvocationCount,
    long VitreumCacheInvocationCount,
    long PendingReconciliationCount,
    long VstInputUnits,
    long VstOutputUnits,
    long VstTotalUnits,
    long AudioInputMilliseconds,
    long? ProviderInputTokens,
    long? ProviderOutputTokens,
    long? ProviderTotalTokens,
    long? ProviderCachedInputTokens,
    long CacheHitCount,
    long CacheMissCount,
    decimal? ProviderCost)
{
    public static readonly AiUsageTotals Empty = new(0, 0, 0, 0, 0, 0, 0, 0, null, null, null, null, 0, 0, null);
}

public sealed class AiUsageReadService(IServiceScopeFactory scopeFactory)
{
    public Task<AiUsageTotals> GetOwnerTotalsAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken = default) =>
        SummarizeAsync(null, null, fromInclusive, toExclusive, cancellationToken);

    public Task<AiUsageTotals> GetTenantTotalsAsync(Guid tenantId, DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken = default) =>
        SummarizeAsync(tenantId, null, fromInclusive, toExclusive, cancellationToken);

    public Task<AiUsageTotals> GetUserTotalsAsync(Guid tenantId, Guid userId, DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken = default) =>
        SummarizeAsync(tenantId, userId, fromInclusive, toExclusive, cancellationToken);

    private async Task<AiUsageTotals> SummarizeAsync(Guid? tenantId, Guid? userId, DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        if (toExclusive <= fromInclusive) throw new ArgumentException("AI usage range must have a positive duration.");

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        var query = db.UsageLedger.AsNoTracking()
            .Where(item => item.StartedAt >= fromInclusive && item.StartedAt < toExclusive);

        if (tenantId is not null) query = query.Where(item => item.TenantId == tenantId);
        if (userId is not null) query = query.Where(item => item.VitreumUserId == userId);

        var aggregate = await query
            .GroupBy(_ => 1)
            .Select(group => new
            {
                InvocationCount = group.LongCount(),
                ProviderInvocationCount = group.LongCount(item => item.ProviderInvoked == true),
                VitreumCacheInvocationCount = group.LongCount(item => item.ExecutionSource == AiExecutionSource.VitreumCache),
                PendingReconciliationCount = group.LongCount(item => item.Status == AiLedgerStatus.PendingReconciliation),
                VstInputUnits = group.Sum(item => item.VstInputUnits ?? 0L),
                VstOutputUnits = group.Sum(item => item.VstOutputUnits ?? 0L),
                VstTotalUnits = group.Sum(item => item.VstTotalUnits ?? 0L),
                AudioInputMilliseconds = group.Sum(item => item.AudioInputMilliseconds ?? 0L),
                ProviderInputEvidence = group.LongCount(item => item.ProviderInputTokens != null),
                ProviderInputTokens = group.Sum(item => item.ProviderInputTokens ?? 0L),
                ProviderOutputEvidence = group.LongCount(item => item.ProviderOutputTokens != null),
                ProviderOutputTokens = group.Sum(item => item.ProviderOutputTokens ?? 0L),
                ProviderTotalEvidence = group.LongCount(item => item.ProviderTotalTokens != null),
                ProviderTotalTokens = group.Sum(item => item.ProviderTotalTokens ?? 0L),
                ProviderCachedEvidence = group.LongCount(item => item.ProviderCachedInputTokens != null),
                ProviderCachedInputTokens = group.Sum(item => item.ProviderCachedInputTokens ?? 0L),
                CacheHitCount = group.Sum(item => (long)item.CacheHitCount),
                CacheMissCount = group.Sum(item => (long)item.CacheMissCount),
                ProviderCostEvidence = group.LongCount(item => item.ProviderCost != null),
                ProviderCost = group.Sum(item => item.ProviderCost ?? 0m)
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (aggregate is null) return AiUsageTotals.Empty;

        return new AiUsageTotals(
            aggregate.InvocationCount,
            aggregate.ProviderInvocationCount,
            aggregate.VitreumCacheInvocationCount,
            aggregate.PendingReconciliationCount,
            aggregate.VstInputUnits,
            aggregate.VstOutputUnits,
            aggregate.VstTotalUnits,
            aggregate.AudioInputMilliseconds,
            aggregate.ProviderInputEvidence > 0 ? aggregate.ProviderInputTokens : null,
            aggregate.ProviderOutputEvidence > 0 ? aggregate.ProviderOutputTokens : null,
            aggregate.ProviderTotalEvidence > 0 ? aggregate.ProviderTotalTokens : null,
            aggregate.ProviderCachedEvidence > 0 ? aggregate.ProviderCachedInputTokens : null,
            aggregate.CacheHitCount,
            aggregate.CacheMissCount,
            aggregate.ProviderCostEvidence > 0 ? aggregate.ProviderCost : null);
    }
}
