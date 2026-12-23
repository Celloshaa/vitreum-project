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

public sealed record BusinessMemoryVersionWrite(
    Guid? ItemId,
    Guid? ObservedVersionId,
    string Statement,
    float[] Embedding,
    string EmbeddingProfile,
    IReadOnlyList<Guid> ImageMediaIds);

public sealed record BusinessMemoryVersionTarget(Guid ItemId, Guid VersionId);

public sealed record BusinessMemoryProposal(
    IReadOnlyList<BusinessMemoryVersionWrite> Writes,
    IReadOnlyList<BusinessMemoryVersionTarget> Retirements);

public sealed record BusinessMemoryCommitRequest(
    Guid TenantId,
    Guid OwnerId,
    Guid ClientMessageId,
    long ObservedHead,
    long? ObservedRevision,
    string? Text,
    IReadOnlyList<BusinessMemoryMediaInput> Images,
    string? Reply,
    string? ErrorCode,
    BusinessMemoryProposal? Proposal);

public sealed record BusinessMemoryMediaReference(Guid MediaId, string ContentType);

public sealed record BusinessMemoryTurnRecord(
    Guid ClientMessageId,
    long Sequence,
    DateTimeOffset CreatedAt,
    string? Text,
    IReadOnlyList<BusinessMemoryMediaReference> Images,
    string? Reply,
    string? ErrorCode,
    bool MemoryChanged);

public sealed record BusinessMemoryStoredMedia(
    Guid MediaId,
    int Ordinal,
    string ContentType,
    byte[] Bytes);

public sealed record BusinessMemoryStoredTurn(
    BusinessMemoryTurnRecord Turn,
    IReadOnlyList<BusinessMemoryStoredMedia> Images);

public sealed record BusinessMemoryMediaContent(byte[] Bytes, string ContentType);

public sealed record BusinessMemoryActiveItem(
    Guid ItemId,
    Guid VersionId,
    int VersionNo,
    string Statement,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<BusinessMemoryMediaReference> Images,
    string? LegacyKind,
    string? LegacyKey,
    string? LegacySourceName,
    string? LegacySourceUri,
    double Score = 0);

public sealed record BusinessMemoryConversationSnapshot(
    long Head,
    long Revision,
    string Style,
    IReadOnlyList<BusinessMemoryTurnRecord> Turns,
    IReadOnlyList<BusinessMemoryActiveItem> Items);

public sealed record BusinessMemoryCommitResult(
    long Head,
    BusinessMemoryTurnRecord Turn,
    bool Replayed);

public sealed class BusinessMemoryConflictException(string message) : Exception(message);

public sealed class BusinessMemoryValidationException(string message) : Exception(message);

public sealed class BusinessMemoryStore(
    IDbContextProvider<VitreumKnowledgeDbContext> contexts,
    IUnitOfWorkManager units,
    AiRuntimeOptions options)
{
    public static string EmbeddingProfile(AiRuntimeOptions options) =>
        $"{options.EmbeddingModel}:{options.EmbeddingDimensions}";

    private async Task<T> ReadAsync<T>(
        Func<VitreumKnowledgeDbContext, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var result = await read(db, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }

    public async Task<BusinessMemoryStoredTurn?> FindTurnAsync(
        Guid tenantId,
        Guid ownerId,
        Guid clientMessageId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(
            (db, ct) => LoadStoredTurnAsync(db, tenantId, ownerId, clientMessageId, ct),
            cancellationToken);

    public async Task<BusinessMemoryCommitResult?> ReplayTurnAsync(
        BusinessMemoryCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.TenantId == Guid.Empty || request.OwnerId == Guid.Empty ||
            request.ClientMessageId == Guid.Empty)
        {
            throw new BusinessMemoryValidationException(
                "Tenant, owner and client message identifiers are required.");
        }

        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = false },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var existing = await LoadStoredTurnAsync(
            db,
            request.TenantId,
            request.OwnerId,
            request.ClientMessageId,
            cancellationToken);
        if (existing is null)
        {
            await uow.CompleteAsync(cancellationToken);
            return null;
        }

        EnsureSameInput(request, existing);
        var head = await ReadCurrentHeadAsync(
            db,
            request.TenantId,
            request.OwnerId,
            cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return new BusinessMemoryCommitResult(head, existing.Turn, Replayed: true);
    }

    public async Task<BusinessMemoryConversationSnapshot> ReadSnapshotAsync(
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = System.Data.IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var state = await db.MemoryStates.AsNoTracking()
            .SingleOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken);
        var turns = await ReadTurnsAsync(db, tenantId, ownerId, cancellationToken);
        var items = await ReadActiveItemsAsync(db, tenantId, cancellationToken);

        await uow.CompleteAsync(cancellationToken);
        return new BusinessMemoryConversationSnapshot(
            turns.Count == 0 ? 0 : turns[^1].Sequence,
            state?.Revision ?? 0,
            state?.Style ?? BusinessMemoryStyles.Match,
            turns,
            items);
    }

    public async Task<IReadOnlyList<BusinessMemoryTurnRecord>> ReadConversationAsync(
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(
            (db, ct) => ReadTurnsAsync(db, tenantId, ownerId, ct),
            cancellationToken);

    public async Task<IReadOnlyList<BusinessMemoryActiveItem>> ReadActiveItemsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(
            (db, ct) => ReadActiveItemsAsync(db, tenantId, ct),
            cancellationToken);

    public async Task<BusinessMemoryMediaContent?> ReadMediaAsync(
        Guid tenantId,
        Guid ownerId,
        Guid mediaId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync<BusinessMemoryMediaContent?>(async (db, ct) =>
        {
            var media = await db.MemoryMedia.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerId == ownerId &&
                    item.MediaId == mediaId)
                .Select(item => new { item.ContentType, item.Bytes })
                .SingleOrDefaultAsync(ct);
            return media is null ? null : new BusinessMemoryMediaContent(media.Bytes, media.ContentType);
        }, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadMediaBatchAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default)
    {
        if (mediaIds.Count == 0)
        {
            return new Dictionary<Guid, BusinessMemoryMediaContent>();
        }

        return await ReadAsync<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>>(async (db, ct) =>
        {
            var rows = await db.MemoryMedia.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerId == ownerId &&
                    mediaIds.Contains(item.MediaId))
                .Select(item => new { item.MediaId, item.ContentType, item.Bytes })
                .ToListAsync(ct);
            return rows.ToDictionary(
                item => item.MediaId,
                item => new BusinessMemoryMediaContent(item.Bytes, item.ContentType));
        }, cancellationToken);
    }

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
            var rows = await (
                from link in db.MemoryVersionImages.AsNoTracking()
                join item in db.MemoryItems.AsNoTracking()
                    on new { link.TenantId, link.ItemId } equals new { item.TenantId, item.ItemId }
                join media in db.MemoryMedia.AsNoTracking()
                    on new { link.TenantId, link.MediaId } equals new { media.TenantId, media.MediaId }
                where link.TenantId == tenantId &&
                      mediaIds.Contains(link.MediaId) &&
                      item.CurrentVersionId == link.VersionId
                select new { media.MediaId, media.ContentType, media.Bytes })
                .ToListAsync(ct);
            return rows
                .GroupBy(row => row.MediaId)
                .ToDictionary(
                    group => group.Key,
                    group => new BusinessMemoryMediaContent(
                        group.First().Bytes,
                        group.First().ContentType));
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<BusinessMemoryActiveItem>> SearchActiveItemsAsync(
        Guid tenantId,
        float[] embedding,
        string embeddingProfile,
        CancellationToken cancellationToken = default)
    {
        ValidateVector(embedding);
        var vectorLiteral = VectorLiteral(embedding);
        return await ReadAsync<IReadOnlyList<BusinessMemoryActiveItem>>(async (db, ct) =>
        {
            var rows = await db.Database.SqlQuery<SearchRow>($"""
            SELECT
                v."ItemId" AS "ItemId",
                v."VersionId" AS "VersionId",
                v."VersionNo" AS "VersionNo",
                v."Statement" AS "Statement",
                i."UpdatedAt" AS "UpdatedAt",
                v."LegacyKind" AS "LegacyKind",
                v."LegacyKey" AS "LegacyKey",
                v."LegacySourceName" AS "LegacySourceName",
                v."LegacySourceUri" AS "LegacySourceUri",
                (1 - (tv."Embedding" <=> CAST({vectorLiteral} AS vector)))::double precision AS "Score"
            FROM "MemoryVersion" v
            INNER JOIN "MemoryItem" i
                ON i."TenantId" = v."TenantId"
               AND i."ItemId" = v."ItemId"
               AND i."CurrentVersionId" = v."VersionId"
            INNER JOIN "MemoryTextVector" tv
                ON tv."TenantId" = v."TenantId"
               AND tv."VersionId" = v."VersionId"
            WHERE i."TenantId" = {tenantId}
              AND tv."Profile" = {embeddingProfile}
            ORDER BY tv."Embedding" <=> CAST({vectorLiteral} AS vector), v."VersionId"
            """)
                .AsNoTracking()
                .ToListAsync(ct);

            var images = await ReadVersionImagesAsync(
                db,
                tenantId,
                rows.Select(row => row.VersionId).ToArray(),
                ct);
            return rows.Select(row => new BusinessMemoryActiveItem(
                    row.ItemId,
                    row.VersionId,
                    row.VersionNo,
                    row.Statement,
                    row.UpdatedAt,
                    images.GetValueOrDefault(row.VersionId, []),
                    row.LegacyKind,
                    row.LegacyKey,
                    row.LegacySourceName,
                    row.LegacySourceUri,
                    row.Score))
                .ToArray();
        }, cancellationToken);
    }

    public async Task<string> GetStyleAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(
            async (db, ct) => await db.MemoryStates.AsNoTracking()
                                  .Where(item => item.TenantId == tenantId)
                                  .Select(item => item.Style)
                                  .SingleOrDefaultAsync(ct)
                              ?? BusinessMemoryStyles.Match,
            cancellationToken);

    public async Task<string> SetStyleAsync(
        Guid tenantId,
        string style,
        CancellationToken cancellationToken = default)
    {
        if (!BusinessMemoryStyles.IsValid(style))
        {
            throw new BusinessMemoryValidationException("Unsupported assistant style.");
        }

        using var uow = units.Begin(isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MemoryState" ("TenantId", "Revision", "Style")
            VALUES ({tenantId}, 0, {style})
            ON CONFLICT ("TenantId") DO UPDATE
            SET "Style" = EXCLUDED."Style"
            """, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return style;
    }

    public async Task<BusinessMemoryCommitResult> CommitTurnAsync(
        BusinessMemoryCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateCommitRequest(request);
        ValidateConfiguredEmbeddings(request);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = System.Data.IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();

        await EnsureStateAsync(db, request.TenantId, cancellationToken);
        var state = await db.MemoryStates
            .FromSqlInterpolated($"""
                SELECT * FROM "MemoryState"
                WHERE "TenantId" = {request.TenantId}
                FOR UPDATE
                """)
            .SingleAsync(cancellationToken);

        var existing = await LoadStoredTurnAsync(
            db,
            request.TenantId,
            request.OwnerId,
            request.ClientMessageId,
            cancellationToken);
        if (existing is not null)
        {
            EnsureSameInput(request, existing);
            var replayHead = await ReadCurrentHeadAsync(
                db,
                request.TenantId,
                request.OwnerId,
                cancellationToken);
            await uow.CompleteAsync(CancellationToken.None);
            return new BusinessMemoryCommitResult(replayHead, existing.Turn, Replayed: true);
        }

        var currentHead = await ReadCurrentHeadAsync(
            db,
            request.TenantId,
            request.OwnerId,
            cancellationToken);
        if (request.ObservedHead != currentHead)
        {
            throw new BusinessMemoryConflictException(
                "The conversation changed before this message was saved.");
        }

        var hasMutation = request.Proposal is not null &&
                          (request.Proposal.Writes.Count > 0 || request.Proposal.Retirements.Count > 0);
        if (hasMutation && request.ObservedRevision != state.Revision)
        {
            throw new BusinessMemoryConflictException(
                "Business Memory changed before this teaching could be saved.");
        }

        var now = DateTimeOffset.UtcNow;
        var turn = new BusinessMemoryTurn(
            request.TenantId,
            request.OwnerId,
            request.ClientMessageId,
            currentHead + 1,
            now,
            request.Text,
            request.Reply,
            request.ErrorCode,
            hasMutation);
        db.MemoryTurns.Add(turn);
        await db.SaveChangesAsync(cancellationToken);

        for (var ordinal = 0; ordinal < request.Images.Count; ordinal++)
        {
            var image = request.Images[ordinal];
            db.MemoryMedia.Add(new BusinessMemoryMedia(
                request.TenantId,
                image.MediaId,
                request.OwnerId,
                request.ClientMessageId,
                ordinal,
                image.ContentType,
                image.Bytes));
        }
        await db.SaveChangesAsync(cancellationToken);

        if (hasMutation)
        {
            await ApplyProposalAsync(db, request, now, cancellationToken);
            state.AdvanceRevision();
            await db.SaveChangesAsync(cancellationToken);
        }

        var record = ToRecord(turn, request.Images.Select(image =>
            new BusinessMemoryMediaReference(image.MediaId, image.ContentType)).ToArray());
        await uow.CompleteAsync(CancellationToken.None);
        return new BusinessMemoryCommitResult(turn.Sequence, record, Replayed: false);
    }

    private static async Task EnsureStateAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MemoryState" ("TenantId", "Revision", "Style")
            VALUES ({tenantId}, 0, {BusinessMemoryStyles.Match})
            ON CONFLICT ("TenantId") DO NOTHING
            """, cancellationToken);
    }

    private static async Task ApplyProposalAsync(
        VitreumKnowledgeDbContext db,
        BusinessMemoryCommitRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var proposal = request.Proposal!;
        var writes = proposal.Writes;
        var retirements = proposal.Retirements;

        if (writes.Count == 0 && retirements.Count == 0)
        {
            throw new BusinessMemoryValidationException("An applied decision must change Business Memory.");
        }

        var allItemIds = writes.Where(write => write.ItemId is not null).Select(write => write.ItemId!.Value)
            .Concat(retirements.Select(retire => retire.ItemId))
            .ToArray();
        if (allItemIds.Length != allItemIds.Distinct().Count())
        {
            throw new BusinessMemoryValidationException("One Business Memory item cannot be changed twice in one decision.");
        }

        var pointedItems = await db.MemoryItems
            .Where(item => item.TenantId == request.TenantId && allItemIds.Contains(item.ItemId))
            .ToDictionaryAsync(item => item.ItemId, cancellationToken);
        var currentVersionIds = pointedItems.Values
            .Select(item => item.CurrentVersionId)
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();
        var currentVersions = currentVersionIds.Length == 0
            ? new Dictionary<Guid, BusinessMemoryVersion>()
            : await db.MemoryVersions
                .Where(version => version.TenantId == request.TenantId &&
                                  currentVersionIds.Contains(version.VersionId))
                .ToDictionaryAsync(version => version.VersionId, cancellationToken);

        foreach (var write in writes)
        {
            if (write.ItemId is not Guid itemId)
            {
                if (write.ObservedVersionId is not null)
                {
                    throw new BusinessMemoryValidationException("A new item cannot replace an existing version.");
                }
                continue;
            }

            if (write.ObservedVersionId is not Guid observedVersionId)
            {
                throw new BusinessMemoryConflictException("A Business Memory item changed before this teaching was saved.");
            }

            if (!pointedItems.TryGetValue(itemId, out var item) ||
                item.CurrentVersionId != observedVersionId ||
                !currentVersions.ContainsKey(observedVersionId))
            {
                throw new BusinessMemoryConflictException("A Business Memory item changed before this teaching was saved.");
            }
        }

        foreach (var retirement in retirements)
        {
            if (!pointedItems.TryGetValue(retirement.ItemId, out var item) ||
                item.CurrentVersionId != retirement.VersionId ||
                !currentVersions.ContainsKey(retirement.VersionId))
            {
                throw new BusinessMemoryConflictException("A Business Memory item changed before this teaching was saved.");
            }
        }

        var requestedMediaIds = request.Images.Select(image => image.MediaId).ToHashSet();
        var referencedMediaIds = writes
            .SelectMany(write => write.ImageMediaIds)
            .Distinct()
            .ToArray();
        var existingMediaIds = referencedMediaIds.Length == 0
            ? []
            : await db.MemoryMedia.AsNoTracking()
                .Where(media => media.TenantId == request.TenantId &&
                                media.OwnerId == request.OwnerId &&
                                referencedMediaIds.Contains(media.MediaId))
                .Select(media => media.MediaId)
                .ToListAsync(cancellationToken);
        foreach (var mediaId in referencedMediaIds)
        {
            if (!requestedMediaIds.Contains(mediaId) && !existingMediaIds.Contains(mediaId))
            {
                throw new BusinessMemoryValidationException(
                    "A linked image is not an authorized image from this owner's Business Memory.");
            }
        }

        var newItems = writes.Where(write => write.ItemId is null)
            .Select(_ => new BusinessMemoryItem(request.TenantId, Guid.NewGuid(), now))
            .ToArray();
        foreach (var item in newItems)
        {
            db.MemoryItems.Add(item);
        }
        await db.SaveChangesAsync(cancellationToken);

        foreach (var retirement in retirements)
        {
            var item = pointedItems[retirement.ItemId];
            item.SetCurrentVersion(null, now);
            await DeleteVectorAsync(db, request.TenantId, retirement.VersionId, cancellationToken);
        }

        var newItemIndex = 0;
        foreach (var write in writes)
        {
            Guid itemId;
            Guid versionId = Guid.NewGuid();
            int versionNo;
            if (write.ItemId is null)
            {
                var item = newItems[newItemIndex++];
                itemId = item.ItemId;
                versionNo = 1;
                item.SetCurrentVersion(versionId, now);
            }
            else
            {
                itemId = write.ItemId.Value;
                var item = pointedItems[itemId];
                var current = currentVersions[write.ObservedVersionId!.Value];
                versionNo = current.VersionNo + 1;
                item.SetCurrentVersion(versionId, now);
                await DeleteVectorAsync(db, request.TenantId, current.VersionId, cancellationToken);
            }

            db.MemoryVersions.Add(new BusinessMemoryVersion(
                request.TenantId,
                itemId,
                versionId,
                versionNo,
                write.Statement,
                now,
                request.OwnerId,
                request.ClientMessageId));
            foreach (var mediaId in write.ImageMediaIds.Distinct())
            {
                db.MemoryVersionImages.Add(new BusinessMemoryVersionImage(
                    request.TenantId,
                    itemId,
                    versionId,
                    mediaId));
            }
            await db.SaveChangesAsync(cancellationToken);
            await InsertVectorAsync(
                db,
                request.TenantId,
                versionId,
                write.EmbeddingProfile,
                write.Embedding,
                cancellationToken);
        }
    }

    private static async Task DeleteVectorAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM "MemoryTextVector"
            WHERE "TenantId" = {tenantId} AND "VersionId" = {versionId}
            """, cancellationToken);
    }

    private static async Task InsertVectorAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid versionId,
        string profile,
        float[] embedding,
        CancellationToken cancellationToken)
    {
        ValidateVector(embedding);
        var vectorLiteral = VectorLiteral(embedding);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MemoryTextVector" ("TenantId", "VersionId", "Profile", "Embedding")
            VALUES ({tenantId}, {versionId}, {profile}, CAST({vectorLiteral} AS vector))
            """, cancellationToken);
    }

    private static async Task<IReadOnlyList<BusinessMemoryTurnRecord>> ReadTurnsAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        var turns = await db.MemoryTurns.AsNoTracking()
            .Where(turn => turn.TenantId == tenantId && turn.OwnerId == ownerId)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(cancellationToken);
        var clientIds = turns.Select(turn => turn.ClientMessageId).ToArray();
        var media = clientIds.Length == 0
            ? []
            : await db.MemoryMedia.AsNoTracking()
                .Where(item => item.TenantId == tenantId &&
                               item.OwnerId == ownerId &&
                               clientIds.Contains(item.ClientMessageId))
                .OrderBy(item => item.ClientMessageId)
                .ThenBy(item => item.Ordinal)
                .ThenBy(item => item.MediaId)
                .Select(item => new StoredMediaMetadata(
                    item.ClientMessageId,
                    item.Ordinal,
                    item.MediaId,
                    item.ContentType))
                .ToListAsync(cancellationToken);
        var byClient = media.GroupBy(item => item.ClientMessageId)
            .ToDictionary(group => group.Key, group => group
                .Select(item => new BusinessMemoryMediaReference(
                    item.MediaId,
                    item.ContentType))
                .ToArray());
        return turns.Select(turn => ToRecord(
                turn,
                byClient.GetValueOrDefault(turn.ClientMessageId, [])))
            .ToArray();
    }

    private static async Task<IReadOnlyList<BusinessMemoryActiveItem>> ReadActiveItemsAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var activeItems = await db.MemoryItems.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.CurrentVersionId != null)
            .OrderByDescending(item => item.UpdatedAt)
            .ThenBy(item => item.ItemId)
            .ToListAsync(cancellationToken);
        var activeVersionIds = activeItems
            .Select(item => item.CurrentVersionId!.Value)
            .ToArray();
        var versions = activeVersionIds.Length == 0
            ? []
            : await db.MemoryVersions.AsNoTracking()
                .Where(version => version.TenantId == tenantId &&
                                  activeVersionIds.Contains(version.VersionId))
                .ToDictionaryAsync(version => version.VersionId, cancellationToken);
        var images = await ReadVersionImagesAsync(
            db,
            tenantId,
            activeVersionIds,
            cancellationToken);
        return activeItems
            .Where(item => versions.ContainsKey(item.CurrentVersionId!.Value))
            .Select(item =>
            {
                var version = versions[item.CurrentVersionId!.Value];
                return new BusinessMemoryActiveItem(
                    item.ItemId,
                    version.VersionId,
                    version.VersionNo,
                    version.Statement,
                    item.UpdatedAt,
                    images.GetValueOrDefault(version.VersionId, []),
                    version.LegacyKind,
                    version.LegacyKey,
                    version.LegacySourceName,
                    version.LegacySourceUri);
            })
            .ToArray();
    }

    private static async Task<Dictionary<Guid, BusinessMemoryMediaReference[]>> ReadVersionImagesAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid[] versionIds,
        CancellationToken cancellationToken)
    {
        if (versionIds.Length == 0)
        {
            return [];
        }

        var rows = await (
                from link in db.MemoryVersionImages.AsNoTracking()
                join media in db.MemoryMedia.AsNoTracking()
                    on new { link.TenantId, link.MediaId } equals new { media.TenantId, media.MediaId }
                where link.TenantId == tenantId && versionIds.Contains(link.VersionId)
                orderby link.VersionId, link.MediaId
                select new
                {
                    link.VersionId,
                    media.MediaId,
                    media.ContentType
                })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.VersionId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => new BusinessMemoryMediaReference(
                        row.MediaId,
                        row.ContentType))
                    .ToArray());
    }

    private static async Task<BusinessMemoryStoredTurn?> LoadStoredTurnAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid ownerId,
        Guid clientMessageId,
        CancellationToken cancellationToken)
    {
        var turn = await db.MemoryTurns.AsNoTracking()
            .SingleOrDefaultAsync(item =>
                item.TenantId == tenantId &&
                item.OwnerId == ownerId &&
                item.ClientMessageId == clientMessageId,
                cancellationToken);
        if (turn is null)
        {
            return null;
        }

        var media = await db.MemoryMedia.AsNoTracking()
            .Where(item =>
                item.TenantId == tenantId &&
                item.OwnerId == ownerId &&
                item.ClientMessageId == clientMessageId)
            .OrderBy(item => item.Ordinal)
            .Select(item => new BusinessMemoryStoredMedia(
                item.MediaId,
                item.Ordinal,
                item.ContentType,
                item.Bytes))
            .ToArrayAsync(cancellationToken);
        return new BusinessMemoryStoredTurn(
            ToRecord(turn, media.Select(item =>
                new BusinessMemoryMediaReference(item.MediaId, item.ContentType)).ToArray()),
            media);
    }

    private static async Task<long> ReadCurrentHeadAsync(
        VitreumKnowledgeDbContext db,
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        return await db.MemoryTurns.AsNoTracking()
                   .Where(item => item.TenantId == tenantId && item.OwnerId == ownerId)
                   .MaxAsync(item => (long?)item.Sequence, cancellationToken)
               ?? 0;
    }

    private static BusinessMemoryTurnRecord ToRecord(
        BusinessMemoryTurn turn,
        IReadOnlyList<BusinessMemoryMediaReference> media) =>
        new(
            turn.ClientMessageId,
            turn.Sequence,
            turn.CreatedAt,
            turn.Text,
            media,
            turn.Reply,
            turn.ErrorCode,
            turn.MemoryChanged);

    private static void EnsureSameInput(
        BusinessMemoryCommitRequest request,
        BusinessMemoryStoredTurn existing)
    {
        var existingText = VstV1Meter.NormalizeExactText(existing.Turn.Text ?? string.Empty);
        var requestedText = VstV1Meter.NormalizeExactText(request.Text ?? string.Empty);
        if (!string.Equals(existingText, requestedText, StringComparison.Ordinal) ||
            existing.Images.Count != request.Images.Count)
        {
            throw new BusinessMemoryConflictException(
                "This message identifier was already used for different content.");
        }

        for (var index = 0; index < request.Images.Count; index++)
        {
            var stored = existing.Images[index];
            var incoming = request.Images[index];
            if (!string.Equals(
                    NormalizeContentType(stored.ContentType),
                    NormalizeContentType(incoming.ContentType),
                    StringComparison.Ordinal) ||
                !stored.Bytes.AsSpan().SequenceEqual(incoming.Bytes))
            {
                throw new BusinessMemoryConflictException(
                    "This message identifier was already used for different content.");
            }
        }
    }

    private static void ValidateCommitRequest(BusinessMemoryCommitRequest request)
    {
        if (request.TenantId == Guid.Empty || request.OwnerId == Guid.Empty ||
            request.ClientMessageId == Guid.Empty)
        {
            throw new BusinessMemoryValidationException("Tenant, owner and client message identifiers are required.");
        }

        if (request.ObservedHead < 0)
        {
            throw new BusinessMemoryValidationException("Observed conversation head cannot be negative.");
        }

        if ((string.IsNullOrWhiteSpace(request.Reply) && string.IsNullOrWhiteSpace(request.ErrorCode)) ||
            (!string.IsNullOrWhiteSpace(request.Reply) && !string.IsNullOrWhiteSpace(request.ErrorCode)))
        {
            throw new BusinessMemoryValidationException("A turn requires exactly one reply or terminal error code.");
        }

        if (request.ErrorCode is not null && request.Proposal is not null)
        {
            throw new BusinessMemoryValidationException("A failed turn cannot change Business Memory.");
        }

        if (string.IsNullOrWhiteSpace(request.Text) && request.Images.Count == 0)
        {
            throw new BusinessMemoryValidationException("A message requires text or an image.");
        }

        if (request.Images.Any(image =>
                image.MediaId == Guid.Empty ||
                image.Bytes.Length == 0 ||
                string.IsNullOrWhiteSpace(image.ContentType)))
        {
            throw new BusinessMemoryValidationException("Every image requires an identifier, content type and bytes.");
        }

        if (request.Images.Select(image => image.MediaId).Distinct().Count() != request.Images.Count)
        {
            throw new BusinessMemoryValidationException("Image identifiers must be unique within a message.");
        }

        if (request.Proposal is not null)
        {
            foreach (var write in request.Proposal.Writes)
            {
                if (string.IsNullOrWhiteSpace(write.Statement) ||
                    string.IsNullOrWhiteSpace(write.EmbeddingProfile) ||
                    write.ImageMediaIds.Any(id => id == Guid.Empty))
                {
                    throw new BusinessMemoryValidationException(
                        "Every Business Memory version requires statement, embedding and image identifiers.");
                }
                ValidateVector(write.Embedding);
            }
        }
    }

    private static void ValidateVector(float[] embedding)
    {
        if (embedding.Length == 0 || embedding.Any(value => !float.IsFinite(value)))
        {
            throw new BusinessMemoryValidationException("Embedding vector is invalid.");
        }
    }

    private void ValidateConfiguredEmbeddings(BusinessMemoryCommitRequest request)
    {
        if (request.Proposal is null)
        {
            return;
        }

        var profile = EmbeddingProfile(options);
        foreach (var write in request.Proposal.Writes)
        {
            if (!string.Equals(write.EmbeddingProfile, profile, StringComparison.Ordinal))
            {
                throw new BusinessMemoryValidationException(
                    "Business Memory embeddings must use the configured active profile.");
            }

            if (write.Embedding.Length != options.EmbeddingDimensions)
            {
                throw new BusinessMemoryValidationException(
                    "Business Memory embedding dimensions do not match the configured profile.");
            }
        }
    }

    private static string NormalizeContentType(string contentType)
    {
        var separator = contentType.IndexOf(';');
        return (separator < 0 ? contentType : contentType[..separator]).Trim().ToLowerInvariant();
    }

    private static string VectorLiteral(IReadOnlyList<float> values) =>
        "[" + string.Join(",", values.Select(value => value.ToString("R", CultureInfo.InvariantCulture))) + "]";

    private sealed class SearchRow
    {
        public Guid ItemId { get; set; }
        public Guid VersionId { get; set; }
        public int VersionNo { get; set; }
        public string Statement { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; }
        public string? LegacyKind { get; set; }
        public string? LegacyKey { get; set; }
        public string? LegacySourceName { get; set; }
        public string? LegacySourceUri { get; set; }
        public double Score { get; set; }
    }

    private sealed record StoredMediaMetadata(
        Guid ClientMessageId,
        int Ordinal,
        Guid MediaId,
        string ContentType);
}
