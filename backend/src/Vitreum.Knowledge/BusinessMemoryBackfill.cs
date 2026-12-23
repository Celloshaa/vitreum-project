using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Vitreum.AI;

namespace Vitreum.Knowledge;

public static partial class BusinessMemoryBackfill
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Business Memory backfill found no legacy rows.")]
    private static partial void LogNoLegacyRows(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Business Memory backfill found legacy rows without a tenant. No rows were converted.")]
    private static partial void LogMissingTenant(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Business Memory backfill stopped for tenant {TenantId} knowledge group {Group}: {Reason}")]
    private static partial void LogAmbiguousGroup(ILogger logger, Guid tenantId, string group, string? reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Business Memory backfill found {Count} legacy groups whose effective behavior cannot be represented without changing it. No rows were converted; resolve those groups and rerun.")]
    private static partial void LogAmbiguousSummary(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Business Memory backfill converted {Groups} legacy groups across {Rows} rows.")]
    private static partial void LogConverted(ILogger logger, int groups, int rows);

    public static async Task<int> RunAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        using var tenantFilter = scope.ServiceProvider
            .GetRequiredService<IDataFilter<IMultiTenant>>()
            .Disable();
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(BusinessMemoryBackfill));
        var contexts = scope.ServiceProvider
            .GetRequiredService<IDbContextProvider<VitreumKnowledgeDbContext>>();
        var units = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var options = scope.ServiceProvider.GetRequiredService<AiRuntimeOptions>();
        var embeddings = scope.ServiceProvider.GetRequiredKeyedService<
            IEmbeddingGenerator<string, Embedding<float>>>(AiEmbeddingServices.ApprovedFacts);
        var aiContext = scope.ServiceProvider
            .GetRequiredService<VitreumAiExecutionContextAccessor>();

        List<BusinessKnowledgeItem> sourceRows;
        using (var uow = units.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await contexts.GetDbContextAsync();
            sourceRows = await db.Set<BusinessKnowledgeItem>()
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        if (sourceRows.Count == 0)
        {
            LogNoLegacyRows(logger);
            return 0;
        }

        var now = DateTimeOffset.UtcNow;
        if (sourceRows.Any(row => row.TenantId is null || row.TenantId == Guid.Empty))
        {
            LogMissingTenant(logger);
            return 2;
        }

        var plans = BuildPlans(sourceRows, now);
        var ambiguous = plans.Where(plan => plan.Conflict is not null).ToArray();
        if (ambiguous.Length > 0)
        {
            foreach (var plan in ambiguous)
            {
                LogAmbiguousGroup(logger, plan.TenantId, plan.GroupCount, plan.Conflict);
            }

            LogAmbiguousSummary(logger, ambiguous.Length);
            return 2;
        }

        var profile = BusinessMemoryStore.EmbeddingProfile(options);
        IReadOnlyList<BackfillVector> vectors;
        using (var uow = units.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await contexts.GetDbContextAsync();
            vectors = await GenerateMissingVectorsAsync(
                db,
                plans,
                profile,
                options.EmbeddingDimensions,
                embeddings,
                aiContext,
                cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        foreach (var tenantPlans in plans.GroupBy(plan => plan.TenantId))
        {
            using var uow = units.Begin(
                new AbpUnitOfWorkOptions { IsTransactional = true },
                requiresNew: true);
            var context = await contexts.GetDbContextAsync();
            var currentSource = await context.Set<BusinessKnowledgeItem>()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantPlans.Key)
                .ToListAsync(cancellationToken);
            var expectedSource = sourceRows
                .Where(row => row.TenantId == tenantPlans.Key)
                .OrderBy(row => row.Id)
                .ToArray();
            if (!SameSourceRows(expectedSource, currentSource))
            {
                throw new InvalidOperationException(
                    "Legacy Business Knowledge changed during backfill. Run the backfill again in maintenance mode.");
            }

            var itemIds = tenantPlans.Select(plan => plan.ItemId).ToArray();
            var versionIds = tenantPlans.SelectMany(plan => plan.Versions.Select(row => row.Id)).ToArray();
            var existingItems = await context.MemoryItems
                .Where(item => item.TenantId == tenantPlans.Key && itemIds.Contains(item.ItemId))
                .ToDictionaryAsync(item => item.ItemId, cancellationToken);
            var existingVersions = await context.MemoryVersions
                .Where(version => version.TenantId == tenantPlans.Key &&
                                  versionIds.Contains(version.VersionId))
                .Select(version => version.VersionId)
                .ToHashSetAsync(cancellationToken);

            var planItems = new Dictionary<Guid, BusinessMemoryItem>();
            foreach (var plan in tenantPlans)
            {
                if (!existingItems.TryGetValue(plan.ItemId, out var item))
                {
                    item = new BusinessMemoryItem(
                        plan.TenantId,
                        plan.ItemId,
                        plan.Versions.Max(version => version.UpdatedAt));
                    context.MemoryItems.Add(item);
                }

                planItems[plan.ItemId] = item;
            }
            await context.SaveChangesAsync(cancellationToken);

            foreach (var plan in tenantPlans)
            {
                var item = planItems[plan.ItemId];
                foreach (var source in plan.Versions)
                {
                    if (existingVersions.Contains(source.Id))
                    {
                        continue;
                    }

                    context.MemoryVersions.Add(new BusinessMemoryVersion(
                        plan.TenantId,
                        plan.ItemId,
                        source.Id,
                        source.Version,
                        source.Content,
                        source.CreatedAt,
                        originOwnerId: null,
                        originClientMessageId: null,
                        legacyKind: source.Kind,
                        legacyKey: source.KnowledgeKey,
                        legacyEffectiveFrom: source.EffectiveFrom,
                        legacyEffectiveUntil: source.EffectiveUntil,
                        legacyStatus: source.Status,
                        legacySourceName: source.SourceName,
                        legacySourceUri: source.SourceUri,
                        updatedAt: source.UpdatedAt));
                }

                item.SetCurrentVersion(
                    plan.CurrentVersionId,
                    plan.Versions.Max(version => version.UpdatedAt));
            }

            await context.SaveChangesAsync(cancellationToken);
            foreach (var vector in vectors.Where(item => item.TenantId == tenantPlans.Key))
            {
                var literal = string.Join(
                    ",",
                    vector.Embedding.Select(value => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
                await context.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "MemoryTextVector" ("TenantId", "VersionId", "Profile", "Embedding")
                    VALUES ({vector.TenantId}, {vector.VersionId}, {profile}, CAST({"[" + literal + "]"} AS vector))
                    ON CONFLICT ("TenantId", "VersionId") DO NOTHING
                    """, cancellationToken);
            }

            await uow.CompleteAsync(cancellationToken);
        }

        LogConverted(logger, plans.Length, sourceRows.Count);
        return 0;
    }

    private static BackfillPlan[] BuildPlans(
        IReadOnlyList<BusinessKnowledgeItem> rows,
        DateTimeOffset now) =>
        rows.GroupBy(row => (row.TenantId!.Value, row.KnowledgeKey))
            .Select(group =>
            {
                var versions = group.OrderBy(row => row.Version).ThenBy(row => row.Id).ToArray();
                var active = versions
                    .Where(row => row.Status == "approved" &&
                                  row.EffectiveFrom <= now &&
                                  (row.EffectiveUntil is null || row.EffectiveUntil > now))
                    .ToArray();
                var hasScheduled = versions.Any(row =>
                    row.Status == "approved" && row.EffectiveFrom > now);
                var hasScheduledExpiry = active.Any(row => row.EffectiveUntil is not null);
                string? conflict = null;
                if (versions.Any(row => row.Version <= 0))
                {
                    conflict = "version numbers must be positive";
                }
                else if (versions.Select(row => row.Version).Distinct().Count() != versions.Length)
                {
                    conflict = "version numbers are not unique within the group";
                }
                else if (active.Length > 1)
                {
                    conflict = "multiple approved rows are simultaneously effective";
                }
                else if (hasScheduled)
                {
                    conflict = "a future approved transition is scheduled";
                }
                else if (hasScheduledExpiry)
                {
                    conflict = "the current approved row has a future expiry";
                }

                return new BackfillPlan(
                    group.Key.Value,
                    group.Key.KnowledgeKey,
                    versions[0].Id,
                    versions,
                    active.Length == 1 ? active[0].Id : null,
                    conflict);
            })
            .ToArray();

    private static async Task<IReadOnlyList<BackfillVector>> GenerateMissingVectorsAsync(
        VitreumKnowledgeDbContext db,
        IReadOnlyList<BackfillPlan> plans,
        string profile,
        int embeddingDimensions,
        IEmbeddingGenerator<string, Embedding<float>> embeddings,
        VitreumAiExecutionContextAccessor aiContext,
        CancellationToken cancellationToken)
    {
        var active = plans
            .Where(plan => plan.CurrentVersionId is not null)
            .SelectMany(plan => plan.Versions
                .Where(version => version.Id == plan.CurrentVersionId)
                .Select(version => new ActiveBackfillVersion(plan.TenantId, version)))
            .ToArray();
        if (active.Length == 0)
        {
            return [];
        }

        var versionIds = active.Select(item => item.Version.Id).ToArray();
        var existing = await db.Database.SqlQuery<VersionIdRow>($"""
            SELECT "TenantId" AS "TenantId", "VersionId" AS "VersionId"
            FROM "MemoryTextVector"
            WHERE "TenantId" = ANY({active.Select(item => item.TenantId).Distinct().ToArray()})
              AND "VersionId" = ANY({versionIds})
              AND "Profile" = {profile}
              AND vector_dims("Embedding") = {embeddingDimensions}
            """).AsNoTracking().ToListAsync(cancellationToken);
        var existingIds = existing
            .Select(row => (row.TenantId, row.VersionId))
            .ToHashSet();
        var missing = active
            .Where(item => !existingIds.Contains((item.TenantId, item.Version.Id)))
            .ToArray();
        if (missing.Length == 0)
        {
            return [];
        }

        var result = new List<BackfillVector>();
        foreach (var tenantGroup in missing.GroupBy(item => item.TenantId))
        {
            using var execution = aiContext.Begin(VitreumAiExecutionContext.System(
                tenantGroup.Key,
                "business-memory.backfill",
                AiLogicalModels.EmbeddingPrimary,
                resourceId: "legacy-business-knowledge",
                cachePolicy: AiCachePolicy.Exact));
            var generated = await embeddings.GenerateAsync(
                tenantGroup.Select(item => item.Version.Content),
                cancellationToken: cancellationToken);
            var vectors = generated.ToArray();
            var items = tenantGroup.ToArray();
            if (vectors.Length != items.Length)
            {
                throw new InvalidOperationException(
                    "The embedding provider returned an incomplete backfill batch.");
            }

            for (var index = 0; index < items.Length; index++)
            {
                if (vectors[index].Vector.Length != embeddingDimensions)
                {
                    throw new InvalidOperationException(
                        "The embedding provider returned an incompatible backfill vector dimension.");
                }

                result.Add(new BackfillVector(
                    items[index].TenantId,
                    items[index].Version.Id,
                    vectors[index].Vector.ToArray()));
            }
        }

        return result;
    }

    private static bool SameSourceRows(
        BusinessKnowledgeItem[] expected,
        List<BusinessKnowledgeItem> actual)
    {
        if (expected.Length != actual.Count)
        {
            return false;
        }

        var actualById = actual.ToDictionary(row => row.Id);
        return expected.All(left =>
            actualById.TryGetValue(left.Id, out var right) &&
            left.TenantId == right.TenantId &&
            left.KnowledgeKey == right.KnowledgeKey &&
            left.Kind == right.Kind &&
            left.Content == right.Content &&
            left.SourceName == right.SourceName &&
            left.SourceUri == right.SourceUri &&
            left.Version == right.Version &&
            left.Status == right.Status &&
            left.EffectiveFrom == right.EffectiveFrom &&
            left.EffectiveUntil == right.EffectiveUntil &&
            left.UpdatedAt == right.UpdatedAt);
    }

    private sealed record BackfillPlan(
        Guid TenantId,
        string KnowledgeKey,
        Guid ItemId,
        BusinessKnowledgeItem[] Versions,
        Guid? CurrentVersionId,
        string? Conflict)
    {
        internal string GroupCount => $"{KnowledgeKey} ({Versions.Length} rows)";
    }

    private sealed record ActiveBackfillVersion(
        Guid TenantId,
        BusinessKnowledgeItem Version);

    private sealed record BackfillVector(
        Guid TenantId,
        Guid VersionId,
        float[] Embedding);

    public sealed class VersionIdRow
    {
        public Guid TenantId { get; set; }
        public Guid VersionId { get; set; }
    }
}
