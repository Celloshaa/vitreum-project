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

public sealed record AiUsageDimension(
    Guid? TenantId,
    Guid? VitreumUserId,
    AiActorKind ActorKind,
    string Flow,
    string LogicalModel,
    AiModality Modality,
    AiUsageTotals Totals);

public sealed record AiUsageAttentionRow(
    Guid InvocationId,
    Guid? TenantId,
    Guid? VitreumUserId,
    AiActorKind ActorKind,
    string Flow,
    string? ResourceId,
    string LogicalModel,
    string? CorrelationId,
    AiModality Modality,
    AiLedgerStatus Status,
    string? Provider,
    string? ProviderModel,
    string? ProviderRequestId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? FailureCode);

public sealed record PlatformOwnerAiUsageSnapshot(
    DateTimeOffset FromInclusive,
    DateTimeOffset ToExclusive,
    AiUsageTotals Totals,
    IReadOnlyList<AiUsageDimension> Dimensions,
    IReadOnlyList<AiUsageAttentionRow> Attention);

public sealed class AiUsageReadService(IServiceScopeFactory scopeFactory)
{
    public Task<AiUsageTotals> GetOwnerTotalsAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken = default) =>
        SummarizeAsync(null, null, fromInclusive, toExclusive, cancellationToken);

    public Task<AiUsageTotals> GetTenantTotalsAsync(Guid tenantId, DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken = default) =>
        SummarizeAsync(tenantId, null, fromInclusive, toExclusive, cancellationToken);

    public Task<AiUsageTotals> GetUserTotalsAsync(Guid tenantId, Guid userId, DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken = default) =>
        SummarizeAsync(tenantId, userId, fromInclusive, toExclusive, cancellationToken);

    public async Task<PlatformOwnerAiUsageSnapshot> GetOwnerSnapshotAsync(
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (toExclusive <= fromInclusive) throw new ArgumentException("AI usage range must have a positive duration.");
        limit = Math.Clamp(limit, 1, 500);
        var totals = await GetOwnerTotalsAsync(fromInclusive, toExclusive, cancellationToken);
        var dimensions = await GetOwnerDimensionsAsync(fromInclusive, toExclusive, limit, cancellationToken);
        var attention = await GetOwnerAttentionAsync(fromInclusive, toExclusive, limit, cancellationToken);
        return new(fromInclusive, toExclusive, totals, dimensions, attention);
    }

    public async Task<IReadOnlyList<AiUsageDimension>> GetOwnerDimensionsAsync(
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (toExclusive <= fromInclusive) throw new ArgumentException("AI usage range must have a positive duration.");
        limit = Math.Clamp(limit, 1, 500);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        var rows = await db.UsageLedger.AsNoTracking()
            .Where(item => item.StartedAt >= fromInclusive && item.StartedAt < toExclusive)
            .GroupBy(item => new
            {
                item.TenantId,
                item.VitreumUserId,
                item.ActorKind,
                item.Flow,
                item.LogicalModel,
                item.Modality
            })
            .Select(group => new
            {
                group.Key.TenantId,
                group.Key.VitreumUserId,
                group.Key.ActorKind,
                group.Key.Flow,
                group.Key.LogicalModel,
                group.Key.Modality,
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
            .OrderByDescending(row => row.VstTotalUnits)
            .ThenByDescending(row => row.InvocationCount)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(row => new AiUsageDimension(
            row.TenantId,
            row.VitreumUserId,
            row.ActorKind,
            row.Flow,
            row.LogicalModel,
            row.Modality,
            new AiUsageTotals(
                row.InvocationCount,
                row.ProviderInvocationCount,
                row.VitreumCacheInvocationCount,
                row.PendingReconciliationCount,
                row.VstInputUnits,
                row.VstOutputUnits,
                row.VstTotalUnits,
                row.AudioInputMilliseconds,
                row.ProviderInputEvidence > 0 ? row.ProviderInputTokens : null,
                row.ProviderOutputEvidence > 0 ? row.ProviderOutputTokens : null,
                row.ProviderTotalEvidence > 0 ? row.ProviderTotalTokens : null,
                row.ProviderCachedEvidence > 0 ? row.ProviderCachedInputTokens : null,
                row.CacheHitCount,
                row.CacheMissCount,
                row.ProviderCostEvidence > 0 ? row.ProviderCost : null))).ToArray();
    }

    public async Task<IReadOnlyList<AiUsageAttentionRow>> GetOwnerAttentionAsync(
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (toExclusive <= fromInclusive) throw new ArgumentException("AI usage range must have a positive duration.");
        limit = Math.Clamp(limit, 1, 500);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        return await db.UsageLedger.AsNoTracking()
            .Where(item => item.StartedAt >= fromInclusive && item.StartedAt < toExclusive &&
                (item.Status == AiLedgerStatus.PendingReconciliation || item.Status == AiLedgerStatus.Failed))
            .OrderByDescending(item => item.StartedAt)
            .Take(limit)
            .Select(item => new AiUsageAttentionRow(
                item.Id,
                item.TenantId,
                item.VitreumUserId,
                item.ActorKind,
                item.Flow,
                item.ResourceId,
                item.LogicalModel,
                item.CorrelationId,
                item.Modality,
                item.Status,
                item.Provider,
                item.ProviderModel,
                item.ProviderRequestId,
                item.StartedAt,
                item.CompletedAt,
                item.FailureCode))
            .ToListAsync(cancellationToken);
    }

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
