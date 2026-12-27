using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;
using Vitreum.AI;

namespace Vitreum.Knowledge;

public sealed record BusinessMemoryMediaInput(
    Guid MediaId,
    string ContentType,
    byte[] Bytes);

public interface IBusinessMemoryChange;

public sealed record BusinessMemoryCreate(
    string Statement,
    float[] Embedding,
    string EmbeddingProfile,
    IReadOnlyList<Guid> MediaIds) : IBusinessMemoryChange;

public sealed record BusinessMemoryUpdate(
    Guid ItemId,
    string Statement,
    float[]? Embedding,
    string EmbeddingProfile,
    IReadOnlyList<Guid> MediaIds) : IBusinessMemoryChange;

public sealed record BusinessMemoryRemove(Guid ItemId) : IBusinessMemoryChange;

public sealed record BusinessMemoryChangeResult(
    IReadOnlyList<Guid> CreatedItemIds,
    IReadOnlyList<Guid> UpdatedItemIds,
    IReadOnlyList<Guid> RemovedItemIds);

public sealed record BusinessMemoryCommitRequest(
    Guid TenantId,
    Guid OwnerId,
    Guid ClientMessageId,
    long ObservedHead,
    string? ObservedReadStamp,
    string? Text,
    IReadOnlyList<BusinessMemoryMediaInput> Images,
    string? Reply,
    string? ErrorCode,
    IReadOnlyList<IBusinessMemoryChange>? Changes,
    BusinessMemoryCompactionUpdate? Compaction = null,
    BusinessMemoryTurnResult? Result = null);

public sealed record BusinessMemoryCompactionUpdate(
    string Summary,
    long ThroughSequence);

public sealed record BusinessMemoryTurnResult(
    string Outcome,
    IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<string> ResultReferences);

public sealed record BusinessMemoryMediaReference(Guid MediaId, string ContentType);

public sealed record BusinessMemoryTurnRecord(
    Guid ClientMessageId,
    long Sequence,
    DateTimeOffset CreatedAt,
    string? Text,
    IReadOnlyList<BusinessMemoryMediaReference> Images,
    string? Reply,
    string? ErrorCode,
    bool MemoryChanged,
    Guid? ConversationMessageId = null,
    Guid? ReplyMessageId = null,
    string? Transcript = null);

public sealed record BusinessMemoryMediaContent(byte[] Bytes, string ContentType);

public sealed record BusinessMemoryActiveItem(
    Guid ItemId,
    string Statement,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<BusinessMemoryMediaReference> Images,
    Guid? OriginOwnerId,
    Guid? OriginClientMessageId,
    string? LegacyKind,
    string? LegacyKey,
    DateTimeOffset? LegacyEffectiveFrom,
    DateTimeOffset? LegacyEffectiveUntil,
    string? LegacyStatus,
    string? LegacySourceName,
    string? LegacySourceUri,
    double Score = 0,
    double? Distance = null);

public sealed record BusinessMemoryConversationSnapshot(
    long Head,
    string? ReadStamp,
    IReadOnlyList<BusinessMemoryTurnRecord> Turns,
    string? CompactionSummary = null,
    long? CompactedThroughSequence = null,
    string? PendingState = null,
    string? CompactionProgressState = null);

public sealed record BusinessMemoryStateSnapshot(string? ReadStamp);

public sealed record BusinessMemoryCandidateCursor(double Distance, Guid ItemId);

public sealed record BusinessMemoryCandidatePage(
    string? ReadStamp,
    IReadOnlyList<BusinessMemoryActiveItem> Items,
    bool HasMore,
    BusinessMemoryCandidateCursor? LastCursor);

public sealed record BusinessMemoryCommitResult(
    long Head,
    BusinessMemoryTurnRecord Turn,
    bool Replayed);

public sealed class BusinessMemoryConflictException(string message) : Exception(message);

public sealed class BusinessMemoryValidationException(string message) : Exception(message);

public sealed class BusinessMemoryStore(
    IDbContextProvider<VitreumKnowledgeDbContext> contexts,
    IBusinessMemoryMediaStore mediaStore,
    IUnitOfWorkManager units,
    AiRuntimeOptions options)
{
    public static string EmbeddingProfile(AiRuntimeOptions options) =>
        $"{options.EmbeddingModel}:{options.EmbeddingDimensions}";

    private async Task<T> ReadAsync<T>(
        Func<VitreumKnowledgeDbContext, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var result = await read(db, cancellationToken);
        if (uow is not null)
        {
            await uow.CompleteAsync(cancellationToken);
        }

        return result;
    }

    private async Task<T> ReadSnapshotAsync<T>(
        Func<VitreumKnowledgeDbContext, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit
            ? units.Begin(
                new AbpUnitOfWorkOptions
                {
                    IsTransactional = true,
                    IsolationLevel = IsolationLevel.RepeatableRead
                },
                requiresNew: true)
            : null;
        var db = await contexts.GetDbContextAsync();
        var result = await read(db, cancellationToken);
        if (uow is not null)
        {
            await uow.CompleteAsync(cancellationToken);
        }

        return result;
    }

    public async Task<IReadOnlyList<BusinessMemoryActiveItem>> ReadActiveItemsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(
            (db, ct) => ReadActiveItemsAsync(db, tenantId, ct),
            cancellationToken);

    public async Task<BusinessMemoryStateSnapshot> ReadStateAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(async (db, ct) =>
        {
            var state = await ReadStateRowAsync(db, tenantId, ct);
            return new BusinessMemoryStateSnapshot(state?.ReadStamp);
        }, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadActiveReferenceMediaBatchAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default)
    {
        if (mediaIds.Count == 0)
        {
            return new Dictionary<Guid, BusinessMemoryMediaContent>();
        }

        return await ReadAsync<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>>(async (db, ct) =>
        {
            var linkedMediaIds = await db.MemoryItemMedia.AsNoTracking()
                .Where(link => link.TenantId == tenantId && mediaIds.Contains(link.MediaId))
                .Select(link => link.MediaId)
                .Distinct()
                .ToListAsync(ct);
            return await mediaStore.ReadBatchByTenantAsync(tenantId, linkedMediaIds, ct);
        }, cancellationToken);
    }

    public async Task<BusinessMemoryCandidatePage> ReadCandidatePageAsync(
        Guid tenantId,
        float[] embedding,
        string embeddingProfile,
        IReadOnlyCollection<Guid> forcedItemIds,
        BusinessMemoryCandidateCursor? cursor,
        int requestedCount,
        CancellationToken cancellationToken = default)
    {
        ValidateVector(embedding);
        if (string.IsNullOrWhiteSpace(embeddingProfile))
        {
            throw new BusinessMemoryValidationException("An embedding profile is required.");
        }

        if (requestedCount <= 0)
        {
            throw new BusinessMemoryValidationException("A candidate page must request at least one item.");
        }

        var forcedIds = forcedItemIds
            .Where(itemId => itemId != Guid.Empty)
            .Distinct()
            .ToArray();
        var vectorLiteral = VectorLiteral(embedding);
        return await ReadSnapshotAsync(async (db, ct) =>
        {
            var state = await ReadStateRowAsync(db, tenantId, ct);
            var invalidVectors = await db.Database.SqlQuery<CountRow>($"""
                SELECT COUNT(*)::integer AS "Count"
                FROM "MemoryItem" i
                LEFT JOIN "MemoryTextVector" tv
                  ON tv."TenantId" = i."TenantId"
                 AND tv."ItemId" = i."ItemId"
                WHERE i."TenantId" = {tenantId}
                  AND (
                    tv."ItemId" IS NULL OR
                    tv."Profile" <> {embeddingProfile} OR
                    vector_dims(tv."Embedding") <> {embedding.Length}
                  )
                """).AsNoTracking().SingleAsync(ct);
            if (invalidVectors.Count > 0)
            {
                throw new BusinessMemoryValidationException(
                    "Business Memory vectors do not match the configured current profile.");
            }

            var forcedItems = cursor is null && forcedIds.Length > 0
                ? await ReadItemsByIdsAsync(db, tenantId, forcedIds, ct)
                : [];
            var cursorDistance = cursor?.Distance ?? -1d;
            var cursorItemId = cursor?.ItemId ?? Guid.Empty;
            var rows = await db.Database.SqlQuery<SearchRow>($"""
                SELECT
                    i."ItemId" AS "ItemId",
                    i."Statement" AS "Statement",
                    i."UpdatedAt" AS "UpdatedAt",
                    i."OriginOwnerId" AS "OriginOwnerId",
                    i."OriginClientMessageId" AS "OriginClientMessageId",
                    i."LegacyKind" AS "LegacyKind",
                    i."LegacyKey" AS "LegacyKey",
                    i."LegacyEffectiveFrom" AS "LegacyEffectiveFrom",
                    i."LegacyEffectiveUntil" AS "LegacyEffectiveUntil",
                    i."LegacyStatus" AS "LegacyStatus",
                    i."LegacySourceName" AS "LegacySourceName",
                    i."LegacySourceUri" AS "LegacySourceUri",
                    (1 - (tv."Embedding" <=> CAST({vectorLiteral} AS vector)))::double precision AS "Score",
                    (tv."Embedding" <=> CAST({vectorLiteral} AS vector))::double precision AS "Distance"
                FROM "MemoryItem" i
                INNER JOIN "MemoryTextVector" tv
                    ON tv."TenantId" = i."TenantId"
                   AND tv."ItemId" = i."ItemId"
                WHERE i."TenantId" = {tenantId}
                  AND tv."Profile" = {embeddingProfile}
                  AND NOT (i."ItemId" = ANY({forcedIds}))
                  AND (
                    (tv."Embedding" <=> CAST({vectorLiteral} AS vector)) > CAST({cursorDistance} AS double precision)
                    OR (
                      (tv."Embedding" <=> CAST({vectorLiteral} AS vector)) = CAST({cursorDistance} AS double precision)
                      AND i."ItemId" > {cursorItemId}
                    )
                  )
                ORDER BY tv."Embedding" <=> CAST({vectorLiteral} AS vector), i."ItemId"
                LIMIT {requestedCount + 1}
                """)
                .AsNoTracking()
                .ToListAsync(ct);
            var hasMore = rows.Count > requestedCount;
            var pageRows = rows.Take(requestedCount).ToArray();
            var itemIds = forcedItems.Select(item => item.ItemId)
                .Concat(pageRows.Select(row => row.ItemId))
                .Distinct()
                .ToArray();
            var media = await ReadItemMediaReferencesAsync(db, tenantId, itemIds, ct);
            var selected = forcedItems
                .Select(item => ToActiveItem(item, media))
                .Concat(pageRows.Select(row => ToActiveItem(row, media)))
                .ToArray();
            var lastRow = pageRows.LastOrDefault();
            var lastCursor = lastRow is null
                ? cursor
                : new BusinessMemoryCandidateCursor(lastRow.Distance, lastRow.ItemId);
            return new BusinessMemoryCandidatePage(
                state?.ReadStamp,
                selected,
                hasMore,
                lastCursor);
        }, cancellationToken);
    }

    public void ValidateChanges(IReadOnlyList<IBusinessMemoryChange>? changes)
    {
        if (changes is null)
        {
            return;
        }

        var profile = EmbeddingProfile(options);
        var pointedIds = new HashSet<Guid>();
        foreach (var change in changes)
        {
            switch (change)
            {
                case BusinessMemoryCreate create:
                    ValidateStatementAndMedia(create.Statement, create.MediaIds);
                    ValidateEmbedding(create.Embedding, create.EmbeddingProfile, profile);
                    break;
                case BusinessMemoryUpdate update:
                    if (update.ItemId == Guid.Empty || !pointedIds.Add(update.ItemId))
                    {
                        throw new BusinessMemoryValidationException(
                            "One Business Memory item cannot be changed twice in one decision.");
                    }

                    ValidateStatementAndMedia(update.Statement, update.MediaIds);
                    if (!string.Equals(update.EmbeddingProfile, profile, StringComparison.Ordinal))
                    {
                        throw new BusinessMemoryValidationException(
                            "Business Memory embeddings must use the configured active profile.");
                    }

                    if (update.Embedding is not null)
                    {
                        ValidateEmbedding(update.Embedding, update.EmbeddingProfile, profile);
                    }

                    break;
                case BusinessMemoryRemove remove:
                    if (remove.ItemId == Guid.Empty || !pointedIds.Add(remove.ItemId))
                    {
                        throw new BusinessMemoryValidationException(
                            "One Business Memory item cannot be changed twice in one decision.");
                    }

                    break;
                default:
                    throw new BusinessMemoryValidationException(
                        "A Business Memory change must be a create, update or remove.");
            }
        }
    }

    public async Task<BusinessMemoryChangeResult> ApplyChangesInCurrentUnitAsync(
        Guid tenantId,
        Guid ownerId,
        Guid clientMessageId,
        string? observedReadStamp,
        IReadOnlyList<IBusinessMemoryChange>? changes,
        IReadOnlyCollection<Guid> currentMediaIds,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ValidateChanges(changes);
        if (changes is null || changes.Count == 0)
        {
            return new BusinessMemoryChangeResult([], [], []);
        }

        var db = await contexts.GetDbContextAsync();
        await AcquireRootLockAsync(db, tenantId, observedReadStamp, cancellationToken);

        var pointedIds = changes
            .Select(change => change switch
            {
                BusinessMemoryUpdate update => update.ItemId,
                BusinessMemoryRemove remove => remove.ItemId,
                _ => Guid.Empty
            })
            .Where(itemId => itemId != Guid.Empty)
            .Distinct()
            .ToArray();
        var existingItems = pointedIds.Length == 0
            ? new Dictionary<Guid, BusinessMemoryItem>()
            : await db.MemoryItems
                .Where(item => item.TenantId == tenantId && pointedIds.Contains(item.ItemId))
                .ToDictionaryAsync(item => item.ItemId, cancellationToken);
        foreach (var update in changes.OfType<BusinessMemoryUpdate>())
        {
            if (!existingItems.ContainsKey(update.ItemId))
            {
                throw new BusinessMemoryConflictException(
                    "A Business Memory item changed before this teaching was saved.");
            }
        }

        foreach (var remove in changes.OfType<BusinessMemoryRemove>())
        {
            if (!existingItems.ContainsKey(remove.ItemId))
            {
                throw new BusinessMemoryConflictException(
                    "A Business Memory item changed before this teaching was saved.");
            }
        }

        var vectors = pointedIds.Length == 0
            ? new Dictionary<Guid, VectorRow>()
            : (await db.Database.SqlQuery<VectorRow>($"""
                SELECT
                  "ItemId" AS "ItemId",
                  "Profile" AS "Profile",
                  vector_dims("Embedding")::integer AS "Dimensions"
                FROM "MemoryTextVector"
                WHERE "TenantId" = {tenantId}
                  AND "ItemId" = ANY({pointedIds})
                """).AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(row => row.ItemId);

        var referencedMediaIds = changes
            .SelectMany(change => change switch
            {
                BusinessMemoryCreate create => create.MediaIds,
                BusinessMemoryUpdate update => update.MediaIds,
                _ => []
            })
            .Where(mediaId => mediaId != Guid.Empty)
            .Distinct()
            .ToArray();
        var authorizedMedia = referencedMediaIds.Length == 0
            ? new Dictionary<Guid, BusinessMemoryMediaReference>()
            : await mediaStore.ReadReferencesForOwnerAsync(
                tenantId,
                ownerId,
                referencedMediaIds,
                cancellationToken);
        if (referencedMediaIds.Any(mediaId =>
                !currentMediaIds.Contains(mediaId) && !authorizedMedia.ContainsKey(mediaId)))
        {
            throw new BusinessMemoryValidationException(
                "A linked image is not an authorized image from this owner's Business Memory.");
        }

        var createdIds = new List<Guid>();
        var updatedIds = new List<Guid>();
        var removedIds = new List<Guid>();
        var pendingVectors = new List<PendingVector>();

        foreach (var remove in changes.OfType<BusinessMemoryRemove>())
        {
            var item = existingItems[remove.ItemId];
            await DeleteVectorAsync(db, tenantId, item.ItemId, cancellationToken);
            await db.MemoryItemMedia
                .Where(link => link.TenantId == tenantId && link.ItemId == item.ItemId)
                .ExecuteDeleteAsync(cancellationToken);
            db.MemoryItems.Remove(item);
            removedIds.Add(item.ItemId);
        }

        foreach (var update in changes.OfType<BusinessMemoryUpdate>())
        {
            var item = existingItems[update.ItemId];
            var canReuseVector = string.Equals(item.Statement, update.Statement.Trim(), StringComparison.Ordinal) &&
                                 vectors.TryGetValue(item.ItemId, out var currentVector) &&
                                 string.Equals(currentVector.Profile, update.EmbeddingProfile, StringComparison.Ordinal) &&
                                 currentVector.Dimensions == options.EmbeddingDimensions;
            if (!canReuseVector && update.Embedding is null)
            {
                throw new BusinessMemoryValidationException(
                    "A changed Business Memory statement requires a new embedding.");
            }

            item.ReplaceCurrent(update.Statement.Trim(), now, ownerId, clientMessageId);
            await db.MemoryItemMedia
                .Where(link => link.TenantId == tenantId && link.ItemId == item.ItemId)
                .ExecuteDeleteAsync(cancellationToken);
            foreach (var mediaId in update.MediaIds.Distinct())
            {
                db.MemoryItemMedia.Add(new BusinessMemoryItemMedia(tenantId, item.ItemId, mediaId));
            }

            if (!canReuseVector)
            {
                pendingVectors.Add(new PendingVector(
                    item.ItemId,
                    update.EmbeddingProfile,
                    update.Embedding!));
            }

            updatedIds.Add(item.ItemId);
        }

        foreach (var create in changes.OfType<BusinessMemoryCreate>())
        {
            var itemId = Guid.NewGuid();
            db.MemoryItems.Add(new BusinessMemoryItem(
                tenantId,
                itemId,
                create.Statement.Trim(),
                now,
                ownerId,
                clientMessageId));
            foreach (var mediaId in create.MediaIds.Distinct())
            {
                db.MemoryItemMedia.Add(new BusinessMemoryItemMedia(tenantId, itemId, mediaId));
            }

            pendingVectors.Add(new PendingVector(itemId, create.EmbeddingProfile, create.Embedding));
            createdIds.Add(itemId);
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var vector in pendingVectors)
        {
            await UpsertVectorAsync(
                db,
                tenantId,
                vector.ItemId,
                vector.Profile,
                vector.Embedding,
                cancellationToken);
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "MemoryState"
            SET "TenantId" = "TenantId"
            WHERE "TenantId" = {tenantId}
            """, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new BusinessMemoryChangeResult(createdIds, updatedIds, removedIds);
    }

    private static async Task AcquireRootLockAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        string? observedReadStamp,
        CancellationToken cancellationToken)
    {
        var locked = await db.Database.SqlQuery<StateRow>($"""
            SELECT "TenantId" AS "TenantId", xmin::text AS "ReadStamp"
            FROM "MemoryState"
            WHERE "TenantId" = {tenantId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        if (locked.Count == 0)
        {
            if (observedReadStamp is not null)
            {
                throw new BusinessMemoryConflictException(
                    "Business Memory changed before this teaching could be saved.");
            }

            var inserted = await db.Database.SqlQuery<InsertedStateRow>($"""
                INSERT INTO "MemoryState" ("TenantId")
                VALUES ({tenantId})
                ON CONFLICT ("TenantId") DO NOTHING
                RETURNING "TenantId" AS "TenantId"
                """).AsNoTracking().ToListAsync(cancellationToken);
            if (inserted.Count == 0)
            {
                throw new BusinessMemoryConflictException(
                    "Business Memory changed before this teaching could be saved.");
            }

            return;
        }

        if (!string.Equals(locked[0].ReadStamp, observedReadStamp, StringComparison.Ordinal))
        {
            throw new BusinessMemoryConflictException(
                "Business Memory changed before this teaching could be saved.");
        }
    }

    private static async Task<StateRow?> ReadStateRowAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        CancellationToken cancellationToken) =>
        (await db.Database.SqlQuery<StateRow>($"""
            SELECT "TenantId" AS "TenantId", xmin::text AS "ReadStamp"
            FROM "MemoryState"
            WHERE "TenantId" = {tenantId}
            """).AsNoTracking().ToListAsync(cancellationToken))
        .SingleOrDefault();

    private void ValidateEmbedding(
        float[]? embedding,
        string? embeddingProfile,
        string configuredProfile)
    {
        if (embedding is null || string.IsNullOrWhiteSpace(embeddingProfile))
        {
            throw new BusinessMemoryValidationException(
                "Every changed Business Memory item requires an embedding and profile.");
        }

        ValidateVector(embedding);
        if (!string.Equals(embeddingProfile, configuredProfile, StringComparison.Ordinal))
        {
            throw new BusinessMemoryValidationException(
                "Business Memory embeddings must use the configured active profile.");
        }

        if (embedding.Length != options.EmbeddingDimensions)
        {
            throw new BusinessMemoryValidationException(
                "Business Memory embedding dimensions do not match the configured profile.");
        }
    }

    private static void ValidateStatementAndMedia(string? statement, IReadOnlyList<Guid>? mediaIds)
    {
        if (string.IsNullOrWhiteSpace(statement) ||
            mediaIds is null ||
            mediaIds.Any(mediaId => mediaId == Guid.Empty))
        {
            throw new BusinessMemoryValidationException(
                "Every Business Memory item requires a statement and valid image identifiers.");
        }
    }

    private async Task<Dictionary<Guid, BusinessMemoryMediaReference[]>> ReadItemMediaReferencesAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid[] itemIds,
        CancellationToken cancellationToken)
    {
        if (itemIds.Length == 0)
        {
            return [];
        }

        var links = await db.MemoryItemMedia.AsNoTracking()
            .Where(link => link.TenantId == tenantId && itemIds.Contains(link.ItemId))
            .Select(link => new { link.ItemId, link.MediaId })
            .ToListAsync(cancellationToken);
        if (links.Count == 0)
        {
            return [];
        }

        var mediaIds = links.Select(link => link.MediaId).Distinct().ToArray();
        var references = await mediaStore.ReadReferencesByTenantAsync(tenantId, mediaIds, cancellationToken);
        if (links.Any(link => !references.ContainsKey(link.MediaId)))
        {
            throw new BusinessMemoryValidationException(
                "A linked Business Memory image is unavailable.");
        }

        return links
            .OrderBy(link => link.ItemId)
            .ThenBy(link => link.MediaId)
            .GroupBy(link => link.ItemId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(link => references[link.MediaId]).ToArray());
    }

    private static async Task<IReadOnlyList<BusinessMemoryItem>> ReadItemsByIdsAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid[] itemIds,
        CancellationToken cancellationToken)
    {
        var items = await db.MemoryItems.AsNoTracking()
            .Where(item => item.TenantId == tenantId && itemIds.Contains(item.ItemId))
            .ToDictionaryAsync(item => item.ItemId, cancellationToken);
        return itemIds
            .Where(items.ContainsKey)
            .Select(itemId => items[itemId])
            .ToArray();
    }

    private static BusinessMemoryActiveItem ToActiveItem(
        BusinessMemoryItem item,
        IReadOnlyDictionary<Guid, BusinessMemoryMediaReference[]> media) =>
        new(
            item.ItemId,
            item.Statement,
            item.UpdatedAt,
            media.GetValueOrDefault(item.ItemId, []),
            item.OriginOwnerId,
            item.OriginClientMessageId,
            item.LegacyKind,
            item.LegacyKey,
            item.LegacyEffectiveFrom,
            item.LegacyEffectiveUntil,
            item.LegacyStatus,
            item.LegacySourceName,
            item.LegacySourceUri);

    private static BusinessMemoryActiveItem ToActiveItem(
        SearchRow row,
        IReadOnlyDictionary<Guid, BusinessMemoryMediaReference[]> media) =>
        new(
            row.ItemId,
            row.Statement,
            row.UpdatedAt,
            media.GetValueOrDefault(row.ItemId, []),
            row.OriginOwnerId,
            row.OriginClientMessageId,
            row.LegacyKind,
            row.LegacyKey,
            row.LegacyEffectiveFrom,
            row.LegacyEffectiveUntil,
            row.LegacyStatus,
            row.LegacySourceName,
            row.LegacySourceUri,
            row.Score,
            row.Distance);

    private static async Task DeleteVectorAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM "MemoryTextVector"
            WHERE "TenantId" = {tenantId} AND "ItemId" = {itemId}
            """, cancellationToken);
    }

    private static async Task UpsertVectorAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid itemId,
        string profile,
        float[] embedding,
        CancellationToken cancellationToken)
    {
        ValidateVector(embedding);
        var vectorLiteral = VectorLiteral(embedding);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MemoryTextVector" ("TenantId", "ItemId", "Profile", "Embedding")
            VALUES ({tenantId}, {itemId}, {profile}, CAST({vectorLiteral} AS vector))
            ON CONFLICT ("TenantId", "ItemId") DO UPDATE
            SET "Profile" = EXCLUDED."Profile",
                "Embedding" = EXCLUDED."Embedding"
            """, cancellationToken);
    }

    private async Task<IReadOnlyList<BusinessMemoryActiveItem>> ReadActiveItemsAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var items = await db.MemoryItems.AsNoTracking()
            .Where(item => item.TenantId == tenantId)
            .OrderByDescending(item => item.UpdatedAt)
            .ThenBy(item => item.ItemId)
            .ToListAsync(cancellationToken);
        var media = await ReadItemMediaReferencesAsync(
            db,
            tenantId,
            items.Select(item => item.ItemId).ToArray(),
            cancellationToken);
        return items.Select(item => ToActiveItem(item, media)).ToArray();
    }

    private static void ValidateVector(float[]? embedding)
    {
        if (embedding is null || embedding.Length == 0 || embedding.Any(value => !float.IsFinite(value)))
        {
            throw new BusinessMemoryValidationException("Embedding vector is invalid.");
        }
    }

    private static string VectorLiteral(IReadOnlyList<float> values) =>
        "[" + string.Join(",", values.Select(value => value.ToString("R", CultureInfo.InvariantCulture))) + "]";

    private sealed record PendingVector(Guid ItemId, string Profile, float[] Embedding);

    private sealed class StateRow
    {
        public Guid TenantId { get; set; }
        public string ReadStamp { get; set; } = string.Empty;
    }

    private sealed class InsertedStateRow
    {
        public Guid TenantId { get; set; }
    }

    private sealed class VectorRow
    {
        public Guid ItemId { get; set; }
        public string Profile { get; set; } = string.Empty;
        public int Dimensions { get; set; }
    }

    private sealed class CountRow
    {
        public int Count { get; set; }
    }

    private sealed class SearchRow
    {
        public Guid ItemId { get; set; }
        public string Statement { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; }
        public Guid? OriginOwnerId { get; set; }
        public Guid? OriginClientMessageId { get; set; }
        public string? LegacyKind { get; set; }
        public string? LegacyKey { get; set; }
        public DateTimeOffset? LegacyEffectiveFrom { get; set; }
        public DateTimeOffset? LegacyEffectiveUntil { get; set; }
        public string? LegacyStatus { get; set; }
        public string? LegacySourceName { get; set; }
        public string? LegacySourceUri { get; set; }
        public double Score { get; set; }
        public double Distance { get; set; }
    }
}
