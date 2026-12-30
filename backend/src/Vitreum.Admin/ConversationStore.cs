using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Vitreum.AI;
using Vitreum.Knowledge;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed record ConversationMediaWrite(
    Guid? Id,
    int Ordinal,
    string Kind,
    string? ContentType,
    byte[]? Bytes,
    string? ProviderAttachmentId,
    string? SourceReference,
    string? UnavailableReason);

internal sealed record ConversationAppendRequest(
    Guid TenantId,
    Guid OwnerUserId,
    Guid? BindingId,
    long? BindingGeneration,
    string Platform,
    string CounterpartyNamespace,
    string CounterpartyNativeId,
    string InteractionType,
    Guid MessageId,
    string SourceIdentity,
    string Actor,
    string? AuthorIdentityNamespace,
    string? AuthorNativeId,
    string Text,
    string? Transcript,
    DateTimeOffset? OccurredAt,
    DateTimeOffset RecordedAt,
    string? ProviderThreadId,
    string? ProviderMessageId,
    string? PostId,
    string? ParentProviderMessageId,
    Guid? ReplyToMessageId,
    string ContentState = ConversationContentStates.Observed,
    string Visibility = ConversationVisibilities.Visible,
    DateTimeOffset? SourceUpdatedAt = null,
    string? ResultReferences = null,
    IReadOnlyList<ConversationMediaWrite>? Media = null,
    bool ScheduleWork = false,
    bool CompareMedia = false);

internal sealed record ConversationAppendResult(
    Conversation Conversation,
    ConversationMessage Message,
    bool Replayed);

internal sealed record ConversationMediaSnapshot(
    Guid Id,
    Guid MessageId,
    int Ordinal,
    string Kind,
    string? ContentType,
    byte[]? Bytes,
    string? ProviderAttachmentId,
    string? SourceReference,
    string? UnavailableReason);

internal sealed record ConversationMessageProjection(
    Guid Id,
    Guid ConversationId,
    long Sequence,
    string SourceIdentity,
    string Actor,
    string? AuthorIdentityNamespace,
    string? AuthorNativeId,
    string Text,
    string? Transcript,
    DateTimeOffset? OccurredAt,
    DateTimeOffset RecordedAt,
    string? ProviderThreadId,
    string? ProviderMessageId,
    string? PostId,
    string? ParentProviderMessageId,
    Guid? ReplyToMessageId,
    string ContentState,
    string Visibility,
    DateTimeOffset? SourceUpdatedAt,
    string? ResultReferences,
    IReadOnlyList<ConversationMediaSnapshot> Media);

internal sealed record ConversationProviderMessage(
    Conversation Conversation,
    ConversationMessageProjection Projection);

internal sealed record ConversationMediaRecord(
    Guid MessageId,
    string? ProviderMessageId,
    ConversationMediaSnapshot Media);

internal sealed record ConversationDeliveryPart(
    int PartIndex,
    SocialOutboundReservation Reservation);

internal sealed record ConversationDeliveryReservation(
    Conversation Conversation,
    ConversationMessage? Message,
    IReadOnlyList<ConversationDeliveryPart> Parts,
    bool Replayed,
    bool Stale = false);

internal sealed record ConversationHandoffItem(
    Guid ConversationId,
    string Platform,
    string InteractionType,
    string CounterpartyNativeId,
    string Reason,
    DateTimeOffset HandedOffAt,
    string? LatestCustomerMessage);

internal sealed record ConversationDeliveryRequest(
    Guid ConversationId,
    Guid BindingId,
    long BindingGeneration,
    string ProviderAccountId,
    Guid MessageId,
    string SourceIdentity,
    string Actor,
    string? AuthorIdentityNamespace,
    string? AuthorNativeId,
    string Text,
    string? ProviderThreadId,
    string? PostId,
    string? ParentProviderMessageId,
    Guid? ReplyToMessageId,
    long? ExpectedRevision,
    IReadOnlyList<SocialOutboundIntent> Intents);

internal sealed class AdminAiClaim(
    Guid tenantId,
    Guid conversationId,
    long revision,
    Guid sourceTurnId,
    Guid claimToken,
    NpgsqlConnection? sessionLock) : IAsyncDisposable
{
    public Guid TenantId { get; } = tenantId;
    public Guid ConversationId { get; } = conversationId;
    public long Revision { get; } = revision;
    public Guid SourceTurnId { get; } = sourceTurnId;
    public Guid ClaimToken { get; } = claimToken;
    public NpgsqlConnection? SessionLock { get; } = sessionLock;

    public async ValueTask DisposeAsync()
    {
        if (SessionLock is null)
        {
            return;
        }

        try
        {
            if (SessionLock.State == ConnectionState.Open)
            {
                await using var command = new NpgsqlCommand(
                    "SELECT pg_advisory_unlock(hashtextextended(@key, 0))",
                    SessionLock);
                command.Parameters.AddWithValue("key", $"conversation:{ConversationId:D}");
                await command.ExecuteNonQueryAsync();
            }
        }
        finally
        {
            await SessionLock.DisposeAsync();
        }
    }
}

public sealed class ConversationStore(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    IUnitOfWorkManager units,
    ICurrentTenant currentTenant,
    IConnectionStringResolver connectionStrings,
    BusinessMemoryStore memory,
    IBusinessMemoryMediaStore mediaStore,
    PersonalizationStore personalizations,
    ISocialOutboundCommandLedger outboundCommands)
{
    internal const string WorkNotifySql = "NOTIFY vitreum_conversation_work";
    private static readonly JsonSerializerOptions ResultJson = new(JsonSerializerDefaults.Web);

    internal Task<BusinessMemoryMediaContent?> ReadForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        Guid mediaId,
        CancellationToken cancellationToken = default) =>
        mediaStore.ReadForOwnerAsync(tenantId, ownerId, mediaId, cancellationToken);

    internal Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadBatchForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default) =>
        mediaStore.ReadBatchForOwnerAsync(tenantId, ownerId, mediaIds, cancellationToken);

    internal Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadBatchByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default) =>
        mediaStore.ReadBatchByTenantAsync(tenantId, mediaIds, cancellationToken);

    internal async Task<BusinessMemoryMediaContent?> ReadMediaAsync(
        Guid tenantId,
        Guid ownerId,
        Guid mediaId,
        CancellationToken cancellationToken = default) =>
        await ReadForOwnerAsync(tenantId, ownerId, mediaId, cancellationToken);

    internal Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadMediaBatchAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default) =>
        ReadBatchForOwnerAsync(tenantId, ownerId, mediaIds, cancellationToken);

    internal async Task<Conversation?> GetConversationAsync(
        Guid tenantId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(
            (db, ct) => db.Conversations.AsNoTracking()
                .SingleOrDefaultAsync(
                    item => item.TenantId == tenantId && item.Id == conversationId,
                    ct),
            cancellationToken);
    }

    internal Task<ConversationAppendResult> AppendNativeMessageAsync(
        ConversationAppendRequest request,
        CancellationToken cancellationToken = default) =>
        AppendNativeMessageCoreAsync(request, true, cancellationToken);

    internal Task<ConversationAppendResult> AppendHistoricalNativeMessageAsync(
        ConversationAppendRequest request,
        CancellationToken cancellationToken = default) =>
        AppendNativeMessageCoreAsync(request, false, cancellationToken);

    private async Task<ConversationAppendResult> AppendNativeMessageCoreAsync(
        ConversationAppendRequest request,
        bool advanceRevision,
        CancellationToken cancellationToken)
    {
        ValidateAppendRequest(request);
        using var tenantScope = currentTenant.Change(request.TenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;
        var root = await EnsureNativeRootAsync(db, request, now, cancellationToken);
        root = await LockConversationAsync(db, root.Id, request.TenantId, cancellationToken);
        if (string.Equals(root.AutomationMode, ConversationAutomationModes.Quarantined, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("A quarantined conversation cannot accept new messages.");
        }

        var existing = await db.ConversationMessages.SingleOrDefaultAsync(
            item => item.TenantId == request.TenantId &&
                    item.ConversationId == root.Id &&
                    item.SourceIdentity == request.SourceIdentity,
            cancellationToken);
        if (existing is not null)
        {
            await EnsureSameNativeInputAsync(
                db,
                existing,
                request,
                cancellationToken);
            await uow.CompleteAsync(CancellationToken.None);
            return new ConversationAppendResult(root, existing, Replayed: true);
        }

        var maxSequence = await db.ConversationMessages.AsNoTracking()
            .Where(item => item.TenantId == request.TenantId && item.ConversationId == root.Id)
            .MaxAsync(item => (long?)item.Sequence, cancellationToken) ?? 0;
        var sequence = Math.Max(root.Revision, maxSequence) + 1;
        var message = new ConversationMessage(
            request.MessageId == Guid.Empty ? Guid.NewGuid() : request.MessageId,
            request.TenantId,
            root.Id,
            sequence,
            request.SourceIdentity,
            request.Actor,
            request.AuthorIdentityNamespace,
            request.AuthorNativeId,
            request.Text ?? string.Empty,
            string.IsNullOrWhiteSpace(request.Transcript) ? null : request.Transcript.Trim(),
            request.OccurredAt,
            request.RecordedAt,
            request.ProviderThreadId,
            request.ProviderMessageId,
            request.PostId,
            request.ParentProviderMessageId,
            request.ReplyToMessageId,
            request.ContentState,
            request.Visibility,
            request.SourceUpdatedAt,
            request.ResultReferences);
        db.ConversationMessages.Add(message);

        foreach (var media in request.Media ?? [])
        {
            db.ConversationMedia.Add(new ConversationMedia(
                media.Id == Guid.Empty || media.Id is null ? Guid.NewGuid() : media.Id.Value,
                request.TenantId,
                message.Id,
                media.Ordinal,
                media.Kind,
                media.ContentType,
                media.Bytes,
                media.ProviderAttachmentId,
                media.SourceReference,
                media.UnavailableReason));
        }

        if (advanceRevision)
        {
            root.SetRevision(sequence, now);
        }
        if (request.Actor == ConversationActors.Customer)
        {
            root.RecordInbound(request.OccurredAt ?? request.RecordedAt, now);
        }
        else if (request.Actor is ConversationActors.Page or ConversationActors.Assistant or ConversationActors.Human)
        {
            root.RecordOutbound(request.OccurredAt ?? request.RecordedAt, now);
        }

        var scheduled = false;
        if (request.ScheduleWork &&
            root.AutomationMode == ConversationAutomationModes.Ai &&
            !root.ProviderStandby &&
            root.AutomationBlockedAt is null &&
            request.Actor == ConversationActors.Customer)
        {
            var transient = root.ReadTransient();
            if (root.InteractionType == ConversationInteractionTypes.Dm)
            {
                // A DM turn answers the frontier of unanswered customer messages.
                // A newer message supersedes earlier queued work; its history includes them.
                transient.Continuations.RemoveAll(item => item.SourceTurnId != message.Id);
                transient.Claim = null;
            }

            var continuation = transient.Continuations.SingleOrDefault(
                item => item.SourceTurnId == message.Id);
            if (continuation is null)
            {
                transient.Continuations.Add(new ConversationContinuationState
                {
                    SourceTurnId = message.Id,
                    Status = ConversationContinuationStatuses.Pending
                });
            }
            else
            {
                continuation.Status = ConversationContinuationStatuses.Pending;
            }

            root.SetTransient(transient, now);
            scheduled = true;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (scheduled)
        {
            await db.Database.ExecuteSqlRawAsync(WorkNotifySql, cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return new ConversationAppendResult(root, message, Replayed: false);
    }

    internal async Task<IReadOnlyList<ConversationMessageProjection>> ReadProjectedMessagesAsync(
        Guid tenantId,
        Guid conversationId,
        long? maxSequence = null,
        string? postId = null,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(
            (db, ct) => ReadProjectedMessagesInUnitAsync(
                db,
                tenantId,
                [conversationId],
                maxSequence,
                postId,
                ct),
            cancellationToken);
    }

    internal async Task<IReadOnlyList<ConversationMessageProjection>> ReadProjectedMessagesForConversationsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> conversationIds,
        CancellationToken cancellationToken = default)
    {
        if (conversationIds.Count == 0)
        {
            return [];
        }

        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(
            (db, ct) => ReadProjectedMessagesInUnitAsync(
                db,
                tenantId,
                conversationIds,
                maxSequence: null,
                postId: null,
                ct),
            cancellationToken);
    }

    internal async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ConversationMediaSnapshot>>> ReadMediaByMessageAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> messageIds,
        CancellationToken cancellationToken = default)
    {
        if (messageIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<ConversationMediaSnapshot>>();
        }

        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var rows = await db.ConversationMedia.AsNoTracking()
                .Where(item => item.TenantId == tenantId && messageIds.Contains(item.MessageId))
                .OrderBy(item => item.MessageId)
                .ThenBy(item => item.Ordinal)
                .ToListAsync(ct);
            return rows
                .GroupBy(item => item.MessageId)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<ConversationMediaSnapshot>)group
                        .Select(ToSnapshot)
                        .ToArray());
        }, cancellationToken);
    }

    internal async Task<IReadOnlyList<ConversationMediaRecord>> ReadMediaForConversationAsync(
        Guid tenantId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var rows = await (
                    from media in db.ConversationMedia.AsNoTracking()
                    join message in db.ConversationMessages.AsNoTracking()
                        on media.MessageId equals message.Id
                    where media.TenantId == tenantId &&
                          message.TenantId == tenantId &&
                          message.ConversationId == conversationId
                    orderby message.Sequence, media.Ordinal, media.Id
                    select new { media, message.ProviderMessageId })
                .ToListAsync(ct);
            return (IReadOnlyList<ConversationMediaRecord>)rows
                .Select(row => new ConversationMediaRecord(
                    row.media.MessageId,
                    row.ProviderMessageId,
                    ToSnapshot(row.media)))
                .ToArray();
        }, cancellationToken);
    }

    internal async Task<IReadOnlyList<Conversation>> ListCommentRootsAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string counterpartyNamespace,
        string counterpartyNativeId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(
            (db, ct) => db.Conversations.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    item.BindingId == bindingId &&
                    item.BindingGeneration == bindingGeneration &&
                    item.Platform == platform &&
                    item.CounterpartyNamespace == counterpartyNamespace &&
                    item.CounterpartyNativeId == counterpartyNativeId &&
                    item.InteractionType == ConversationInteractionTypes.Comment)
                .OrderBy(item => item.CreatedAt)
                .ThenBy(item => item.Id)
                .ToListAsync(ct),
            cancellationToken);
    }

    internal async Task<ConversationProviderMessage?> FindProviderMessageAsync(
        Guid tenantId,
        Guid bindingId,
        long? bindingGeneration,
        string? providerThreadId,
        string providerMessageId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var candidates = await (
                    from message in db.ConversationMessages.AsNoTracking()
                    join matchedConversation in db.Conversations.AsNoTracking()
                        on message.ConversationId equals matchedConversation.Id
                    where message.TenantId == tenantId &&
                          matchedConversation.TenantId == tenantId &&
                          matchedConversation.BindingId == bindingId &&
                          (bindingGeneration == null || matchedConversation.BindingGeneration == bindingGeneration) &&
                          message.ProviderMessageId == providerMessageId
                    select new
                    {
                        matchedConversation.Id,
                        message.ProviderThreadId
                    })
                .ToListAsync(ct);
            var conversations = candidates
                .GroupBy(item => item.Id)
                .Select(group => new
                {
                    Id = group.Key,
                    HasBlankThread = group.Any(item => string.IsNullOrWhiteSpace(item.ProviderThreadId)),
                    MatchesThread = !string.IsNullOrWhiteSpace(providerThreadId) &&
                                    group.Any(item => string.Equals(item.ProviderThreadId, providerThreadId, StringComparison.Ordinal))
                })
                .ToList();
            var match = string.IsNullOrWhiteSpace(providerThreadId)
                ? conversations.FirstOrDefault(item => item.HasBlankThread)
                  ?? (conversations.Count == 1 ? conversations[0] : null)
                : conversations.SingleOrDefault(item => item.MatchesThread);
            if (match is null)
            {
                return null;
            }

            var conversation = await db.Conversations.AsNoTracking()
                .SingleAsync(item => item.Id == match.Id && item.TenantId == tenantId, ct);
            var projections = await ReadProjectedMessagesInUnitAsync(
                db,
                tenantId,
                [conversation.Id],
                maxSequence: null,
                postId: null,
                ct);
            var projection = projections.FirstOrDefault(item =>
                string.Equals(item.ProviderMessageId, providerMessageId, StringComparison.Ordinal));
            return projection is null
                ? null
                : new ConversationProviderMessage(conversation, projection);
        }, cancellationToken);
    }

    internal async Task<ConversationDeliveryReservation?> FindDeliveryAsync(
        Guid tenantId,
        Guid conversationId,
        string sourceIdentity,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var root = await db.Conversations.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.Id == conversationId,
                ct);
            if (root is null)
            {
                return null;
            }

            var message = await db.ConversationMessages.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == tenantId &&
                        item.ConversationId == conversationId &&
                        item.SourceIdentity == sourceIdentity,
                ct);
            if (message is null)
            {
                return null;
            }

            var parts = await LoadDeliveryPartsAsync(db, tenantId, message.Id, ct);
            return new ConversationDeliveryReservation(root, message, parts, Replayed: true);
        }, cancellationToken);
    }

    internal async Task<ConversationDeliveryReservation> ReserveDeliveryAsync(
        Guid tenantId,
        ConversationDeliveryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.BindingId == Guid.Empty ||
            request.BindingGeneration <= 0 ||
            string.IsNullOrWhiteSpace(request.ProviderAccountId) ||
            string.IsNullOrWhiteSpace(request.SourceIdentity) ||
            request.Intents.Count == 0)
        {
            throw new ArgumentException("A complete bound delivery reservation is required.");
        }

        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await LockConversationAsync(db, request.ConversationId, tenantId, cancellationToken);
        if (root.BindingId != request.BindingId || root.BindingGeneration != request.BindingGeneration)
        {
            throw new SocialProviderException("instagram_binding_stale");
        }

        if (request.ExpectedRevision is long expected && root.Revision != expected)
        {
            await uow.CompleteAsync(cancellationToken);
            return new ConversationDeliveryReservation(root, null, [], Replayed: false, Stale: true);
        }

        var existing = await db.ConversationMessages.SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.ConversationId == request.ConversationId &&
                    item.SourceIdentity == request.SourceIdentity,
            cancellationToken);
        if (existing is not null)
        {
            EnsureSameDeliveryRequest(existing, request);
            var existingParts = await LoadDeliveryPartsAsync(db, tenantId, existing.Id, cancellationToken);
            if (existingParts.Count == 0)
            {
                await uow.CompleteAsync(cancellationToken);
                return new ConversationDeliveryReservation(root, existing, existingParts, Replayed: true);
            }
            if (existingParts.Count != request.Intents.Count)
            {
                throw new SocialProviderException("command_intent_conflict");
            }

            await outboundCommands.ReserveInCurrentUnitAsync(
                tenantId,
                request.BindingId,
                request.BindingGeneration,
                request.ProviderAccountId,
                request.Intents,
                cancellationToken);
            for (var index = 0; index < request.Intents.Count; index++)
            {
                var part = existingParts.SingleOrDefault(item => item.PartIndex == index);
                if (part is null ||
                    !string.Equals(
                        part.Reservation.CommandIdentity,
                        request.Intents[index].CommandIdentity,
                        StringComparison.Ordinal))
                {
                    throw new SocialProviderException("command_intent_conflict");
                }
            }

            await uow.CompleteAsync(cancellationToken);
            return new ConversationDeliveryReservation(root, existing, existingParts, Replayed: true);
        }

        var reserved = await outboundCommands.ReserveInCurrentUnitAsync(
            tenantId,
            request.BindingId,
            request.BindingGeneration,
            request.ProviderAccountId,
            request.Intents,
            cancellationToken);
        if (reserved.Count != request.Intents.Count)
        {
            throw new InvalidOperationException("The complete delivery intent set was not reserved.");
        }

        var byIdentity = reserved.ToDictionary(item => item.CommandIdentity, StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;
        var maxSequence = await db.ConversationMessages.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.ConversationId == root.Id)
            .MaxAsync(item => (long?)item.Sequence, cancellationToken) ?? 0;
        var sequence = Math.Max(root.Revision, maxSequence) + 1;
        var parts = new List<ConversationDeliveryPart>(request.Intents.Count);
        var plans = new List<ConversationDeliveryPartPlan>(request.Intents.Count);
        for (var index = 0; index < request.Intents.Count; index++)
        {
            var identity = request.Intents[index].CommandIdentity;
            if (!byIdentity.TryGetValue(identity, out var reservation))
            {
                throw new InvalidOperationException("An outbound delivery part was not reserved.");
            }

            parts.Add(new ConversationDeliveryPart(index, reservation));
            plans.Add(new ConversationDeliveryPartPlan(index, reservation.Id, identity));
        }

        var message = new ConversationMessage(
            request.MessageId == Guid.Empty ? Guid.NewGuid() : request.MessageId,
            tenantId,
            root.Id,
            sequence,
            request.SourceIdentity,
            request.Actor,
            request.AuthorIdentityNamespace,
            request.AuthorNativeId,
            request.Text,
            null,
            null,
            now,
            request.ProviderThreadId,
            null,
            request.PostId,
            request.ParentProviderMessageId,
            request.ReplyToMessageId,
            ConversationContentStates.Observed,
            ConversationVisibilities.Visible,
            null,
            ConversationDeliveryReferences.CreatePending(plans));
        db.ConversationMessages.Add(message);
        foreach (var part in parts)
        {
            db.ConversationEffectLinks.Add(new ConversationEffectLink(
                message.Id,
                part.PartIndex,
                part.Reservation.Id));
        }

        root.SetRevision(sequence, now);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return new ConversationDeliveryReservation(root, message, parts, Replayed: false);
    }

    internal async Task ApplyDeliveryPartResultAsync(
        Guid tenantId,
        Guid conversationId,
        Guid messageId,
        int partIndex,
        SocialOutboundReservation part,
        InstagramWriteResult result,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await LockConversationAsync(db, conversationId, tenantId, cancellationToken);
        var link = await db.ConversationEffectLinks.AsNoTracking().SingleOrDefaultAsync(
            item => item.MessageId == messageId && item.PartIndex == partIndex,
            cancellationToken);
        if (link is null || link.OperationId != part.Id)
        {
            throw new InvalidOperationException("The delivery part is not linked to this message.");
        }

        var message = await db.ConversationMessages.SingleOrDefaultAsync(
            item => item.TenantId == tenantId && item.ConversationId == conversationId && item.Id == messageId,
            cancellationToken);
        if (message is null)
        {
            throw new InvalidOperationException("The reserved delivery message was not found.");
        }

        await outboundCommands.UpdateResultInCurrentUnitAsync(
            tenantId,
            part.CommandIdentity,
            result,
            result.RequestId,
            cancellationToken);
        var now = DateTimeOffset.UtcNow;
        message.RecordDeliveryPart(
            partIndex,
            result.State,
            result.ResourceId,
            result.RequestId,
            occurredAt,
            now);
        if (ConversationDeliveryStates.IsDelivered(result.State))
        {
            root.RecordOutbound(occurredAt, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    internal async Task<bool> RecordProviderReadAsync(
        Guid tenantId,
        Guid bindingId,
        long? bindingGeneration,
        string? providerThreadId,
        string providerMessageId,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var candidates = await outboundCommands.ReadByResourceAsync(
            tenantId,
            bindingId,
            bindingGeneration,
            providerMessageId,
            cancellationToken);
        if (candidates.Count > 0)
        {
            var operationIds = candidates.Select(item => item.Id).ToArray();
            var matches = await (
                    from link in db.ConversationEffectLinks.AsNoTracking()
                    join linkedMessage in db.ConversationMessages.AsNoTracking()
                        on link.MessageId equals linkedMessage.Id
                    join conversation in db.Conversations.AsNoTracking()
                        on linkedMessage.ConversationId equals conversation.Id
                    where operationIds.Contains(link.OperationId) &&
                          linkedMessage.TenantId == tenantId &&
                          conversation.TenantId == tenantId &&
                          conversation.BindingId == bindingId &&
                          (bindingGeneration == null || conversation.BindingGeneration == bindingGeneration) &&
                          (string.IsNullOrWhiteSpace(providerThreadId) ||
                           linkedMessage.ProviderThreadId == providerThreadId)
                    select new { link.PartIndex, link.MessageId })
                .ToListAsync(cancellationToken);
            if (matches.Count != 1)
            {
                await uow.CompleteAsync(cancellationToken);
                return false;
            }

            var matched = matches[0];
            var message = await db.ConversationMessages.SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.Id == matched.MessageId,
                cancellationToken);
            if (message is null || !message.RecordProviderRead(matched.PartIndex, changedAt))
            {
                await uow.CompleteAsync(cancellationToken);
                return false;
            }

            await db.SaveChangesAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
            return true;
        }

        var providerMessage = await FindProviderMessageAsync(
            tenantId,
            bindingId,
            bindingGeneration,
            providerThreadId,
            providerMessageId,
            cancellationToken);
        if (providerMessage is null)
        {
            await uow.CompleteAsync(cancellationToken);
            return false;
        }

        if (await db.ConversationEffectLinks.AsNoTracking().AnyAsync(
                item => item.MessageId == providerMessage.Projection.Id,
                cancellationToken))
        {
            await uow.CompleteAsync(cancellationToken);
            return false;
        }

        var legacyMessage = await db.ConversationMessages.SingleOrDefaultAsync(
            item => item.TenantId == tenantId && item.Id == providerMessage.Projection.Id,
            cancellationToken);
        if (legacyMessage is null || !legacyMessage.RecordProviderRead(0, changedAt))
        {
            await uow.CompleteAsync(cancellationToken);
            return false;
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return true;
    }

    internal async Task UpsertMediaAsync(
        Guid tenantId,
        Guid messageId,
        IReadOnlyList<ConversationMediaWrite> media,
        string? transcript,
        CancellationToken cancellationToken = default)
    {
        if (media.Count == 0 && string.IsNullOrWhiteSpace(transcript))
        {
            return;
        }

        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var message = await db.ConversationMessages.SingleOrDefaultAsync(
            item => item.TenantId == tenantId && item.Id == messageId,
            cancellationToken);
        if (message is null)
        {
            await uow.CompleteAsync(cancellationToken);
            return;
        }

        message.CompleteTranscript(transcript);
        foreach (var write in media)
        {
            var existing = write.Id is Guid id && id != Guid.Empty
                ? await db.ConversationMedia.SingleOrDefaultAsync(
                    item => item.TenantId == tenantId && item.MessageId == messageId && item.Id == id,
                    cancellationToken)
                : await db.ConversationMedia.SingleOrDefaultAsync(
                    item => item.TenantId == tenantId && item.MessageId == messageId && item.Ordinal == write.Ordinal,
                    cancellationToken);
            if (existing is null)
            {
                db.ConversationMedia.Add(new ConversationMedia(
                    write.Id is Guid newId && newId != Guid.Empty ? newId : Guid.NewGuid(),
                    tenantId,
                    messageId,
                    write.Ordinal,
                    write.Kind,
                    write.ContentType,
                    write.Bytes,
                    write.ProviderAttachmentId,
                    write.SourceReference,
                    write.UnavailableReason));
            }
            else
            {
                existing.Update(
                    write.Kind,
                    write.ContentType,
                    write.Bytes,
                    write.ProviderAttachmentId,
                    write.SourceReference,
                    write.UnavailableReason);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    internal async Task<bool> CancelUnfinishedWorkForSourceAsync(
        Guid tenantId,
        Guid conversationId,
        Guid sourceTurnId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await LockConversationAsync(db, conversationId, tenantId, cancellationToken);
        var transient = root.ReadTransient();
        var removed = transient.Continuations.RemoveAll(item => item.SourceTurnId == sourceTurnId) > 0;
        if (removed)
        {
            if (transient.Claim?.SourceTurnId == sourceTurnId)
            {
                transient.Claim = null;
            }

            root.SetTransient(transient, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return removed;
    }

    internal async Task SetAutomationModeAsync(
        Guid tenantId,
        Guid conversationId,
        string mode,
        bool resumePending,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await LockConversationAsync(db, conversationId, tenantId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        root.SetAutomationMode(mode, now);
        if (mode != ConversationAutomationModes.Ai)
        {
            root.FenceClaim();
        }

        var notify = false;
        if (resumePending && mode == ConversationAutomationModes.Ai)
        {
            var source = await db.ConversationMessages.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.ConversationId == conversationId &&
                    item.Actor == ConversationActors.Customer &&
                    item.ContentState != ConversationContentStates.Deleted)
                .OrderByDescending(item => item.Sequence)
                .FirstOrDefaultAsync(cancellationToken);
            if (source is not null)
            {
                var transient = root.ReadTransient();
                var continuation = transient.Continuations.SingleOrDefault(
                    item => item.SourceTurnId == source.Id);
                if (continuation is null)
                {
                    transient.Continuations.Add(new ConversationContinuationState
                    {
                        SourceTurnId = source.Id,
                        Status = ConversationContinuationStatuses.Pending
                    });
                }
                else
                {
                    continuation.Status = ConversationContinuationStatuses.Pending;
                }

                root.SetTransient(transient, now);
                notify = true;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        if (notify)
        {
            await db.Database.ExecuteSqlRawAsync(WorkNotifySql, cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
    }

    internal async Task RecordHandoffAsync(
        Guid tenantId,
        Guid conversationId,
        Guid sourceMessageId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await LockConversationAsync(db, conversationId, tenantId, cancellationToken);
        root.RecordHandoff(sourceMessageId, reason, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    internal async Task<IReadOnlyList<ConversationHandoffItem>> ListOpenHandoffsAsync(
        Guid tenantId,
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var conversations = await db.Conversations.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    item.HandoffState == ConversationHandoffStates.Open &&
                    item.InteractionType != ConversationInteractionTypes.KbChat)
                .OrderByDescending(item => item.HandoffAt)
                .Select(item => new
                {
                    item.Id,
                    item.Platform,
                    item.InteractionType,
                    item.CounterpartyNativeId,
                    item.HandoffReason,
                    item.HandoffAt
                })
                .ToListAsync(ct);
            if (conversations.Count == 0)
            {
                return Array.Empty<ConversationHandoffItem>();
            }

            var conversationIds = conversations.Select(item => item.Id).ToArray();
            var messages = await db.ConversationMessages.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    conversationIds.Contains(item.ConversationId) &&
                    item.Actor == ConversationActors.Customer &&
                    item.ContentState != ConversationContentStates.Deleted &&
                    item.Visibility != ConversationVisibilities.Hidden)
                .OrderByDescending(item => item.Sequence)
                .Select(item => new { item.ConversationId, item.Text })
                .ToListAsync(ct);
            var latestByConversation = messages
                .GroupBy(item => item.ConversationId)
                .ToDictionary(group => group.Key, group => group.First().Text);
            return (IReadOnlyList<ConversationHandoffItem>)conversations.Select(item => new ConversationHandoffItem(
                        item.Id,
                        item.Platform,
                        item.InteractionType,
                        item.CounterpartyNativeId,
                        item.HandoffReason ?? string.Empty,
                        item.HandoffAt ?? DateTimeOffset.MinValue,
                        latestByConversation.GetValueOrDefault(item.Id)))
                .ToArray();
        }, cancellationToken);
    }

    internal async Task<int> SetProviderControlForCounterpartyAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        string counterpartyNativeId,
        bool standby,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var conversations = await db.Conversations
            .Where(item =>
                item.TenantId == tenantId &&
                item.BindingId == bindingId &&
                item.BindingGeneration == bindingGeneration &&
                item.CounterpartyNativeId == counterpartyNativeId &&
                (item.InteractionType == ConversationInteractionTypes.Dm ||
                 item.InteractionType == ConversationInteractionTypes.Comment))
            .ToListAsync(cancellationToken);
        foreach (var conversation in conversations)
        {
            conversation.SetProviderControl(standby, changedAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return conversations.Count;
    }

    internal async Task<int> SetProviderControlForThreadAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        string providerThreadId,
        bool standby,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerThreadId))
        {
            return 0;
        }

        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var conversationIds = await db.ConversationMessages.AsNoTracking()
            .Where(item =>
                item.TenantId == tenantId &&
                item.ProviderThreadId == providerThreadId)
            .Select(item => item.ConversationId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        var conversations = await db.Conversations
            .Where(item =>
                item.TenantId == tenantId &&
                item.BindingId == bindingId &&
                item.BindingGeneration == bindingGeneration &&
                item.InteractionType == ConversationInteractionTypes.Dm &&
                conversationIds.Contains(item.Id))
            .ToListAsync(cancellationToken);
        foreach (var conversation in conversations)
        {
            conversation.SetProviderControl(standby, changedAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return conversations.Count;
    }

    internal async Task<int> SetAutomationBlockedForBindingAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        bool blocked,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var conversations = await db.Conversations
            .Where(item =>
                item.TenantId == tenantId &&
                item.BindingId == bindingId &&
                item.BindingGeneration == bindingGeneration &&
                (item.InteractionType == ConversationInteractionTypes.Dm ||
                 item.InteractionType == ConversationInteractionTypes.Comment))
            .ToListAsync(cancellationToken);
        foreach (var conversation in conversations)
        {
            conversation.SetAutomationBlocked(blocked, changedAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return conversations.Count;
    }

    internal async Task<AdminAiClaim?> TryClaimWorkAsync(CancellationToken cancellationToken = default)
    {
        var candidates = await ReadAsync(async (db, ct) => await db.Database
            .SqlQuery<ConversationClaimCandidate>($"""
                SELECT c."Id" AS "Id"
                FROM "VitreumConversations" AS c
                INNER JOIN "VitreumInstagramAccounts" AS account
                    ON account."Id" = c."BindingId"
                   AND account."TenantId" = c."TenantId"
                   AND account."OwnerUserId" = c."OwnerUserId"
                INNER JOIN "VitreumUserProviderConnections" AS connection
                    ON connection."Id" = account."UserProviderConnectionId"
                   AND connection."TenantId" = account."TenantId"
                   AND connection."UserId" = account."OwnerUserId"
                WHERE c."TenantId" IS NOT NULL
                  AND c."InteractionType" IN ('dm','comment')
                  AND c."AutomationMode" = 'ai'
                  AND NOT c."ProviderStandby"
                  AND c."AutomationBlockedAt" IS NULL
                  AND account."Connected"
                  AND account."AuthorizationGeneration" = c."BindingGeneration"
                  AND connection."Platform" = c."Platform"
                  AND c."Transient" IS NOT NULL
                  AND jsonb_typeof(c."Transient" -> 'continuations') = 'array'
                  AND EXISTS (
                      SELECT 1
                      FROM jsonb_array_elements(c."Transient" -> 'continuations') AS item
                      WHERE item ->> 'status' IN ('pending','claimed'))
                ORDER BY c."UpdatedAt", c."Id"
                """).ToListAsync(ct), cancellationToken);

        foreach (var candidate in candidates)
        {
            var connection = new NpgsqlConnection(await connectionStrings.ResolveAsync());
            await connection.OpenAsync(cancellationToken);
            var acquired = false;
            try
            {
                await using (var lockCommand = new NpgsqlCommand(
                                 "SELECT pg_try_advisory_lock(hashtextextended(@key, 0))",
                                 connection))
                {
                    lockCommand.Parameters.AddWithValue("key", $"conversation:{candidate.Id:D}");
                    acquired = await lockCommand.ExecuteScalarAsync(cancellationToken) is true;
                }

                if (!acquired)
                {
                    await connection.DisposeAsync();
                    continue;
                }

                var claim = await ClaimCandidateAsync(candidate.Id, connection, cancellationToken);
                if (claim is not null)
                {
                    return claim;
                }

                await using var unlock = new NpgsqlCommand(
                    "SELECT pg_advisory_unlock(hashtextextended(@key, 0))",
                    connection);
                unlock.Parameters.AddWithValue("key", $"conversation:{candidate.Id:D}");
                await unlock.ExecuteNonQueryAsync(cancellationToken);
                await connection.DisposeAsync();
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                await connection.DisposeAsync();
                throw new InvalidOperationException("Conversation work claim failed.", exception);
            }
        }

        return null;
    }

    internal async Task<bool> CompleteWorkAsync(
        AdminAiClaim claim,
        bool completed,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(claim.TenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await LockConversationAsync(db, claim.ConversationId, claim.TenantId, cancellationToken);
        var transient = root.ReadTransient();
        if (transient.Claim is null ||
            transient.Claim.ClaimToken != claim.ClaimToken ||
            transient.Claim.SourceTurnId != claim.SourceTurnId)
        {
            await uow.CompleteAsync(cancellationToken);
            return false;
        }

        var continuation = transient.Continuations.SingleOrDefault(
            item => item.SourceTurnId == claim.SourceTurnId);
        if (completed)
        {
            transient.Continuations.RemoveAll(item => item.SourceTurnId == claim.SourceTurnId);
        }
        else if (continuation is not null)
        {
            continuation.Status = ConversationContinuationStatuses.Pending;
        }

        transient.Claim = null;
        root.SetTransient(transient, DateTimeOffset.UtcNow);
        var notify = completed && transient.Continuations.Any(
            item => item.Status == ConversationContinuationStatuses.Pending);
        await db.SaveChangesAsync(cancellationToken);
        if (notify)
        {
            await db.Database.ExecuteSqlRawAsync(WorkNotifySql, cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return true;
    }

    internal async Task<ConversationMessageProjection?> FindMessageBySourceIdentityAsync(
        Guid tenantId,
        Guid conversationId,
        string sourceIdentity,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var message = await db.ConversationMessages.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == tenantId &&
                        item.ConversationId == conversationId &&
                        item.SourceIdentity == sourceIdentity,
                ct);
            if (message is null)
            {
                return null;
            }

            var projections = await ReadProjectedMessagesInUnitAsync(
                db,
                tenantId,
                [conversationId],
                maxSequence: null,
                postId: null,
                ct);
            return projections.FirstOrDefault(item => item.Id == message.Id);
        }, cancellationToken);
    }

    internal async Task<IReadOnlyList<ConversationMessageProjection>> ReadCounterpartyPublicMessagesAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string counterpartyNamespace,
        string counterpartyNativeId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var conversationIds = await db.Conversations.AsNoTracking()
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    item.BindingId == bindingId &&
                    item.BindingGeneration == bindingGeneration &&
                    item.Platform == platform &&
                    item.CounterpartyNamespace == counterpartyNamespace &&
                    item.CounterpartyNativeId == counterpartyNativeId &&
                    item.InteractionType == ConversationInteractionTypes.Comment)
                .Select(item => item.Id)
                .ToArrayAsync(ct);
            if (conversationIds.Length == 0)
            {
                return [];
            }

            var projections = await ReadProjectedMessagesInUnitAsync(
                db,
                tenantId,
                conversationIds,
                maxSequence: null,
                postId: null,
                ct);
            return projections
                .OrderBy(item => item.OccurredAt ?? item.RecordedAt)
                .ThenBy(item => item.Sequence)
                .ThenBy(item => item.Id)
                .ToArray();
        }, cancellationToken);
    }

    internal async Task<BusinessMemoryCommitResult?> ReplayTurnAsync(
        BusinessMemoryCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateKbCommitRequest(request);
        using var tenantScope = currentTenant.Change(request.TenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var root = await FindKbRootAsync(db, request.TenantId, request.OwnerId, ct);
            if (root is null)
            {
                return null;
            }

            var input = await db.ConversationMessages.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == request.TenantId &&
                        item.ConversationId == root.Id &&
                        item.SourceIdentity == request.ClientMessageId.ToString("D"),
                ct);
            if (input is null)
            {
                return null;
            }

            var turn = await ReadKbTurnAsync(db, request.TenantId, root.Id, input, ct);
            await EnsureSameKbInputAsync(db, request, input, ct);
            return new BusinessMemoryCommitResult(root.Revision, turn, Replayed: true);
        }, cancellationToken);
    }

    internal async Task<BusinessMemoryConversationSnapshot> ReadSnapshotAsync(
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await FindKbRootAsync(db, tenantId, ownerId, cancellationToken);
        var turns = root is null
            ? []
            : await ReadKbTurnsAsync(db, tenantId, root.Id, cancellationToken);
        var state = await memory.ReadStateAsync(tenantId, cancellationToken);
        var turnsById = turns
            .Where(turn => turn.ConversationMessageId is not null)
            .GroupBy(turn => turn.ConversationMessageId!.Value)
            .ToDictionary(group => group.Key, group => group.First());
        var transient = root?.ReadTransient();
        var pending = transient is null
            ? []
            : transient.Continuations
                .Where(item => item.Status == ConversationContinuationStatuses.Pending &&
                               string.Equals(item.Kind, "clarification", StringComparison.Ordinal))
                .OrderBy(item => turnsById.TryGetValue(item.SourceTurnId, out var turn) ? turn.Sequence : long.MaxValue)
                .ThenBy(item => item.SourceTurnId)
                .Select(item => new
                {
                    sourceTurnId = item.SourceTurnId,
                    sourceIdentity = item.SourceIdentity,
                    questionText = turnsById.TryGetValue(item.SourceTurnId, out var turn) ? turn.Reply : null,
                    capabilities = item.Capabilities ?? [],
                    missingFields = item.MissingFields ?? [],
                    relatedItemIds = item.RelatedItemIds ?? []
                })
                .ToArray();
        await uow.CompleteAsync(cancellationToken);
        return new BusinessMemoryConversationSnapshot(
            root?.Revision ?? 0,
            state.ReadStamp,
            turns,
            root?.CompactionSummary,
            root?.CompactedThroughSequence,
            pending.Length == 0 ? null : JsonSerializer.Serialize(pending, ResultJson));
    }

    internal async Task<IReadOnlyList<BusinessMemoryTurnRecord>> ReadConversationAsync(
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var root = await FindKbRootAsync(db, tenantId, ownerId, ct);
            return root is null
                ? []
                : await ReadKbTurnsAsync(db, tenantId, root.Id, ct);
        }, cancellationToken);
    }

    internal async Task<bool> PublishKbCompactionAsync(
        Guid tenantId, Guid ownerId, long expectedBoundary, long throughSequence,
        string summary, CancellationToken cancellationToken)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(new AbpUnitOfWorkOptions
        {
            IsTransactional = true,
            IsolationLevel = IsolationLevel.RepeatableRead
        }, requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await FindKbRootAsync(db, tenantId, ownerId, cancellationToken);
        if (root is null) return false;
        root = await LockConversationAsync(db, root.Id, tenantId, cancellationToken);
        if ((root.CompactedThroughSequence ?? 0) != expectedBoundary || throughSequence > root.Revision)
            return false;
        root.SetCompaction(summary, throughSequence, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return true;
    }

    internal async Task<BusinessMemoryCommitResult> CommitKbTurnAsync(
        BusinessMemoryCommitRequest request,
        IReadOnlyList<PersonalizationPatch>? settingsPatches = null,
        IReadOnlyList<string>? pendingCapabilities = null,
        IReadOnlyList<string>? pendingMissingFields = null,
        bool clearPending = false,
        string? clearPendingSourceIdentity = null,
        Guid? clearPendingSourceTurnId = null,
        IReadOnlyList<Guid>? pendingRelatedItemIds = null,
        CancellationToken cancellationToken = default)
    {
        ValidateKbCommitRequest(request);
        memory.ValidateChanges(request.Changes);
        var hasMutation = request.Changes is { Count: > 0 };
        using var tenantScope = currentTenant.Change(request.TenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({KbScopeKey(request.TenantId, request.OwnerId)}, 0))
            """, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var root = await FindKbRootAsync(db, request.TenantId, request.OwnerId, cancellationToken);
        if (root is null)
        {
            root = new Conversation(
                DeterministicGuid(KbScopeKey(request.TenantId, request.OwnerId)),
                request.TenantId,
                request.OwnerId,
                bindingId: null,
                bindingGeneration: null,
                "internal",
                "vitreum",
                request.OwnerId.ToString("D"),
                ConversationInteractionTypes.KbChat,
                now);
            db.Conversations.Add(root);
            await db.SaveChangesAsync(cancellationToken);
        }

        root = await LockConversationAsync(db, root.Id, request.TenantId, cancellationToken);
        var input = await db.ConversationMessages.SingleOrDefaultAsync(
            item => item.TenantId == request.TenantId &&
                    item.ConversationId == root.Id &&
                    item.SourceIdentity == request.ClientMessageId.ToString("D"),
            cancellationToken);
        if (input is not null)
        {
            var existingTurn = await ReadKbTurnAsync(db, request.TenantId, root.Id, input, cancellationToken);
            await EnsureSameKbInputAsync(db, request, input, cancellationToken);
            await uow.CompleteAsync(CancellationToken.None);
            return new BusinessMemoryCommitResult(root.Revision, existingTurn, Replayed: true);
        }

        if (request.ObservedHead != root.Revision)
        {
            throw new BusinessMemoryConflictException(
                "The conversation changed before this message was saved.");
        }

        var turnNumber = root.Revision + 1;
        var inputSequence = turnNumber * 2 - 1;
        var inputReferences = request.ErrorCode is null
            ? null
            : JsonSerializer.Serialize(
                new { errorCode = request.ErrorCode, memoryChanged = false },
                ResultJson);
        var inputMessage = new ConversationMessage(
            Guid.NewGuid(),
            request.TenantId,
            root.Id,
            inputSequence,
            request.ClientMessageId.ToString("D"),
            ConversationActors.Owner,
            "vitreum",
            request.OwnerId.ToString("D"),
            request.Text ?? string.Empty,
            transcript: null,
            now,
            now,
            providerThreadId: null,
            providerMessageId: null,
            postId: null,
            parentProviderMessageId: null,
            replyToMessageId: null,
            ConversationContentStates.Observed,
            ConversationVisibilities.Visible,
            sourceUpdatedAt: null,
            inputReferences);
        db.ConversationMessages.Add(inputMessage);

        for (var ordinal = 0; ordinal < request.Images.Count; ordinal++)
        {
            var image = request.Images[ordinal];
            db.ConversationMedia.Add(new ConversationMedia(
                image.MediaId,
                request.TenantId,
                inputMessage.Id,
                ordinal,
                "image",
                image.ContentType,
                image.Bytes,
                providerAttachmentId: null,
                sourceReference: null,
                unavailableReason: null));
        }

        Guid? replyMessageId = null;
        if (!string.IsNullOrWhiteSpace(request.Reply))
        {
            replyMessageId = Guid.NewGuid();
            var replyReferences = JsonSerializer.Serialize(
                new
                {
                    memoryChanged = hasMutation,
                    outcome = request.Result?.Outcome,
                    evidenceIds = request.Result?.EvidenceIds ?? [],
                    resultReferences = request.Result?.ResultReferences ?? []
                },
                ResultJson);
            db.ConversationMessages.Add(new ConversationMessage(
                replyMessageId.Value,
                request.TenantId,
                root.Id,
                inputSequence + 1,
                request.ClientMessageId.ToString("D") + ":reply",
                ConversationActors.Assistant,
                authorIdentityNamespace: null,
                authorNativeId: null,
                request.Reply.Trim(),
                transcript: null,
                now,
                now,
                providerThreadId: null,
                providerMessageId: null,
                postId: null,
                parentProviderMessageId: null,
                inputMessage.Id,
                ConversationContentStates.Observed,
                ConversationVisibilities.Visible,
                sourceUpdatedAt: null,
                replyReferences));
        }

        await db.SaveChangesAsync(cancellationToken);
        if (hasMutation)
        {
            await memory.ApplyChangesInCurrentUnitAsync(
                request.TenantId,
                request.OwnerId,
                request.ClientMessageId,
                request.ObservedReadStamp,
                request.Changes,
                request.Images.Select(item => item.MediaId).ToArray(),
                now,
                cancellationToken);
        }

        if (settingsPatches is { Count: > 0 })
        {
            foreach (var settingsPatch in settingsPatches)
            {
                await personalizations.ApplyInUnitAsync(
                    request.TenantId,
                    request.OwnerId,
                    settingsPatch,
                    PersonalizationChannelRegistry.KbChatKey,
                    cancellationToken);
            }
        }

        ConversationTransientState? transient = null;
        if (request.Compaction is not null)
        {
            root.SetCompaction(request.Compaction.Summary, request.Compaction.ThroughSequence, now);
            transient = root.ReadTransient();
        }

        if (clearPending || pendingMissingFields is { Count: > 0 })
        {
            transient ??= root.ReadTransient();
            if (clearPending)
            {
                transient.Continuations.RemoveAll(
                    item => item.Status == ConversationContinuationStatuses.Pending &&
                            string.Equals(item.Kind, "clarification", StringComparison.Ordinal) &&
                            (clearPendingSourceTurnId is Guid sourceTurnId
                                ? item.SourceTurnId == sourceTurnId
                                : clearPendingSourceIdentity is null ||
                                  string.Equals(item.SourceIdentity, clearPendingSourceIdentity, StringComparison.Ordinal)));
            }

            if (pendingMissingFields is { Count: > 0 })
            {
                transient.Continuations.Add(new ConversationContinuationState
                {
                    SourceTurnId = inputMessage.Id,
                    SourceIdentity = request.ClientMessageId.ToString("D"),
                    Status = ConversationContinuationStatuses.Pending,
                    Kind = "clarification",
                    Capabilities = pendingCapabilities?.ToList(),
                    MissingFields = pendingMissingFields.ToList(),
                    RelatedItemIds = pendingRelatedItemIds?
                        .Where(itemId => itemId != Guid.Empty)
                        .Distinct()
                        .ToList()
                });
            }
        }

        if (transient is not null)
        {
            root.SetTransient(transient, now);
        }

        root.SetRevision(turnNumber, now);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(CancellationToken.None);

        var record = new BusinessMemoryTurnRecord(
            request.ClientMessageId,
            turnNumber,
            now,
            request.Text,
            request.Images.Select(item => new BusinessMemoryMediaReference(item.MediaId, item.ContentType)).ToArray(),
            string.IsNullOrWhiteSpace(request.Reply) ? null : request.Reply.Trim(),
            request.ErrorCode,
            hasMutation,
            ConversationMessageId: inputMessage.Id,
            ReplyMessageId: replyMessageId,
            Transcript: inputMessage.Transcript);
        return new BusinessMemoryCommitResult(turnNumber, record, Replayed: false);
    }

    private async Task<IReadOnlyList<ConversationDeliveryPart>> LoadDeliveryPartsAsync(
        VitreumAdminDbContext db,
        Guid tenantId,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var links = await db.ConversationEffectLinks.AsNoTracking()
            .Where(item => item.MessageId == messageId)
            .OrderBy(item => item.PartIndex)
            .ToListAsync(cancellationToken);
        if (links.Count == 0)
        {
            return [];
        }

        var operations = await outboundCommands.ReadByOperationIdsAsync(
            tenantId,
            links.Select(item => item.OperationId).ToArray(),
            cancellationToken);
        var byId = operations.ToDictionary(item => item.Id);
        return links
            .Where(link => byId.ContainsKey(link.OperationId))
            .Select(link => new ConversationDeliveryPart(link.PartIndex, byId[link.OperationId]))
            .ToArray();
    }

    private static void EnsureSameDeliveryRequest(
        ConversationMessage existing,
        ConversationDeliveryRequest request)
    {
        if (!string.Equals(existing.Actor, request.Actor, StringComparison.Ordinal) ||
            !string.Equals(existing.Text, request.Text, StringComparison.Ordinal) ||
            !string.Equals(existing.AuthorIdentityNamespace, request.AuthorIdentityNamespace, StringComparison.Ordinal) ||
            !string.Equals(existing.AuthorNativeId, request.AuthorNativeId, StringComparison.Ordinal) ||
            !string.Equals(existing.ProviderThreadId, request.ProviderThreadId, StringComparison.Ordinal) ||
            !string.Equals(existing.PostId, request.PostId, StringComparison.Ordinal) ||
            !string.Equals(existing.ParentProviderMessageId, request.ParentProviderMessageId, StringComparison.Ordinal) ||
            existing.ReplyToMessageId != request.ReplyToMessageId)
        {
            throw new SocialProviderException("command_intent_conflict");
        }
    }

    private async Task<T> ReadAsync<T>(
        Func<VitreumAdminDbContext, CancellationToken, Task<T>> read,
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

    private static async Task<Conversation> EnsureNativeRootAsync(
        VitreumAdminDbContext db,
        ConversationAppendRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var scopeKey = NativeScopeKey(request);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({scopeKey}, 0))
            """, cancellationToken);
        var root = await db.Conversations.SingleOrDefaultAsync(
            item =>
                item.TenantId == request.TenantId &&
                item.OwnerUserId == request.OwnerUserId &&
                item.BindingId == request.BindingId &&
                item.BindingGeneration == request.BindingGeneration &&
                item.Platform == request.Platform &&
                item.CounterpartyNamespace == request.CounterpartyNamespace &&
                item.CounterpartyNativeId == request.CounterpartyNativeId &&
                item.InteractionType == request.InteractionType,
            cancellationToken);
        if (root is not null)
        {
            return root;
        }

        root = new Conversation(
            DeterministicGuid(scopeKey),
            request.TenantId,
            request.OwnerUserId,
            request.BindingId,
            request.BindingGeneration,
            request.Platform,
            request.CounterpartyNamespace,
            request.CounterpartyNativeId,
            request.InteractionType,
            now);
        db.Conversations.Add(root);
        await db.SaveChangesAsync(cancellationToken);
        return root;
    }

    private static async Task<Conversation> LockConversationAsync(
        VitreumAdminDbContext db,
        Guid conversationId,
        Guid tenantId,
        CancellationToken cancellationToken) =>
        await db.Conversations.FromSqlInterpolated($"""
            SELECT * FROM "VitreumConversations"
            WHERE "Id" = {conversationId} AND "TenantId" = {tenantId}
            FOR UPDATE
            """).SingleAsync(cancellationToken);

    private async Task<AdminAiClaim?> ClaimCandidateAsync(
        Guid conversationId,
        NpgsqlConnection sessionLock,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.RepeatableRead
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var root = await db.Conversations.FromSqlInterpolated($"""
                SELECT * FROM "VitreumConversations"
                WHERE "Id" = {conversationId}
                FOR UPDATE
                """)
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(cancellationToken);
        if (root is null)
        {
            await uow.CompleteAsync(cancellationToken);
            return null;
        }

        if (root.TenantId is not Guid rootTenantId ||
            root.Transient is null ||
            root.AutomationMode != ConversationAutomationModes.Ai ||
            root.ProviderStandby ||
            root.AutomationBlockedAt is not null)
        {
            await uow.CompleteAsync(cancellationToken);
            return null;
        }

        var transient = root.ReadTransient();
        var continuationIds = transient.Continuations.Select(item => item.SourceTurnId).ToArray();
        var sequences = continuationIds.Length == 0
            ? new Dictionary<Guid, long>()
            : await db.ConversationMessages.AsNoTracking()
                .Where(item => item.TenantId == rootTenantId && continuationIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.Sequence, cancellationToken);
        if (root.InteractionType == ConversationInteractionTypes.Dm && transient.Continuations.Count > 0)
        {
            var latestSequence = await db.ConversationMessages.AsNoTracking()
                .Where(item => item.TenantId == rootTenantId && item.ConversationId == root.Id)
                .MaxAsync(item => (long?)item.Sequence, cancellationToken) ?? 0;
            var removed = transient.Continuations.RemoveAll(item =>
                (item.Status is ConversationContinuationStatuses.Pending or ConversationContinuationStatuses.Claimed) &&
                sequences.GetValueOrDefault(item.SourceTurnId) < latestSequence);
            if (removed > 0)
            {
                if (transient.Claim is not null &&
                    transient.Continuations.All(item => item.SourceTurnId != transient.Claim.SourceTurnId))
                {
                    transient.Claim = null;
                }

                root.SetTransient(transient, DateTimeOffset.UtcNow);
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        var candidates = transient.Continuations
            .Where(item => item.Status == ConversationContinuationStatuses.Pending)
            .ToArray();
        if (candidates.Length == 0)
        {
            candidates = transient.Continuations
                .Where(item => item.Status == ConversationContinuationStatuses.Claimed)
                .ToArray();
        }

        var continuation = candidates
            .OrderByDescending(item => sequences.GetValueOrDefault(item.SourceTurnId))
            .ThenBy(item => item.SourceTurnId)
            .FirstOrDefault();
        if (continuation is null)
        {
            await uow.CompleteAsync(cancellationToken);
            return null;
        }

        if (root.InteractionType == ConversationInteractionTypes.Dm)
        {
            transient.Continuations.RemoveAll(item => item.SourceTurnId != continuation.SourceTurnId);
        }

        var token = Guid.NewGuid();
        continuation.Status = ConversationContinuationStatuses.Claimed;
        transient.Claim = new ConversationClaimState
        {
            ClaimToken = token,
            SourceTurnId = continuation.SourceTurnId
        };
        root.SetTransient(transient, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return new AdminAiClaim(
            rootTenantId,
            root.Id,
            root.Revision,
            continuation.SourceTurnId,
            token,
            sessionLock);
    }

    private static async Task<IReadOnlyList<ConversationMessageProjection>> ReadProjectedMessagesInUnitAsync(
        VitreumAdminDbContext db,
        Guid tenantId,
        IReadOnlyCollection<Guid> conversationIds,
        long? maxSequence,
        string? postId,
        CancellationToken cancellationToken)
    {
        var query = db.ConversationMessages.AsNoTracking()
            .Where(item => item.TenantId == tenantId && conversationIds.Contains(item.ConversationId));
        if (maxSequence is long sequence)
        {
            query = query.Where(item => item.Sequence <= sequence);
        }

        if (!string.IsNullOrWhiteSpace(postId))
        {
            query = query.Where(item => item.PostId == postId);
        }

        var messages = await query
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (messages.Count == 0)
        {
            return [];
        }

        var messageIds = messages.Select(message => message.Id).ToArray();
        var media = await db.ConversationMedia.AsNoTracking()
            .Where(item => item.TenantId == tenantId && messageIds.Contains(item.MessageId))
            .OrderBy(item => item.Ordinal)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var mediaByMessage = media
            .GroupBy(item => item.MessageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<ConversationMediaSnapshot>)group.Select(ToSnapshot).ToArray());

        var projections = new List<ConversationMessageProjection>();
        foreach (var group in messages.GroupBy(
                     item => (
                         item.ConversationId,
                         Key: string.IsNullOrWhiteSpace(item.ProviderMessageId)
                             ? "id:" + item.Id.ToString("N")
                             : "provider:" + item.ProviderMessageId)))
        {
            var ordered = group.OrderBy(item => item.Sequence).ToArray();
            var canonical = ordered[0];
            var deleted = ordered.LastOrDefault(item => item.ContentState == ConversationContentStates.Deleted);
            var latest = ordered
                .OrderByDescending(item => item.SourceUpdatedAt ?? DateTimeOffset.MinValue)
                .ThenByDescending(item => item.Sequence)
                .First();
            var current = deleted ?? latest;
            var resultReference = ordered
                .Where(item => !string.IsNullOrWhiteSpace(item.ResultReferences))
                .OrderByDescending(item => item.SourceUpdatedAt ?? DateTimeOffset.MinValue)
                .ThenByDescending(item => item.Sequence)
                .FirstOrDefault();
            projections.Add(new ConversationMessageProjection(
                canonical.Id,
                canonical.ConversationId,
                canonical.Sequence,
                canonical.SourceIdentity,
                canonical.Actor,
                canonical.AuthorIdentityNamespace,
                canonical.AuthorNativeId,
                current.ContentState == ConversationContentStates.Deleted ? string.Empty : current.Text,
                canonical.Transcript ?? current.Transcript,
                canonical.OccurredAt ?? current.OccurredAt,
                canonical.RecordedAt,
                canonical.ProviderThreadId ?? current.ProviderThreadId,
                canonical.ProviderMessageId,
                canonical.PostId ?? current.PostId,
                canonical.ParentProviderMessageId ?? current.ParentProviderMessageId,
                canonical.ReplyToMessageId,
                current.ContentState,
                current.Visibility,
                current.SourceUpdatedAt,
                resultReference?.ResultReferences ?? current.ResultReferences,
                mediaByMessage.GetValueOrDefault(canonical.Id, [])));
        }

        return projections
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.Id)
            .ToArray();
    }

    private static async Task EnsureSameNativeInputAsync(
        VitreumAdminDbContext db,
        ConversationMessage existing,
        ConversationAppendRequest request,
        CancellationToken cancellationToken)
    {
        var existingText = VstV1Meter.NormalizeExactText(existing.Text);
        var requestedText = VstV1Meter.NormalizeExactText(request.Text ?? string.Empty);
        if (!string.Equals(existingText, requestedText, StringComparison.Ordinal) ||
            existing.Actor != request.Actor ||
            existing.AuthorIdentityNamespace != request.AuthorIdentityNamespace ||
            existing.AuthorNativeId != request.AuthorNativeId ||
            !string.Equals(
                existing.Transcript,
                string.IsNullOrWhiteSpace(request.Transcript) ? null : request.Transcript.Trim(),
                StringComparison.Ordinal) ||
            existing.ProviderThreadId != request.ProviderThreadId ||
            existing.ProviderMessageId != request.ProviderMessageId ||
            existing.PostId != request.PostId ||
            existing.ParentProviderMessageId != request.ParentProviderMessageId ||
            existing.ReplyToMessageId != request.ReplyToMessageId ||
            existing.ContentState != request.ContentState ||
            existing.Visibility != request.Visibility ||
            existing.SourceUpdatedAt != request.SourceUpdatedAt)
        {
            throw new BusinessMemoryConflictException(
                "This message identifier was already used for different content.");
        }

        if (!request.CompareMedia)
        {
            return;
        }

        var existingMedia = await db.ConversationMedia.AsNoTracking()
            .Where(item => item.TenantId == request.TenantId && item.MessageId == existing.Id)
            .OrderBy(item => item.Ordinal)
            .ToListAsync(cancellationToken);
        var incoming = request.Media ?? [];
        if (existingMedia.Count != incoming.Count)
        {
            throw new BusinessMemoryConflictException(
                "This message identifier was already used for different content.");
        }

        for (var index = 0; index < incoming.Count; index++)
        {
            var stored = existingMedia[index];
            var requested = incoming[index];
            if (!string.Equals(
                    NormalizeContentType(stored.ContentType),
                    NormalizeContentType(requested.ContentType),
                    StringComparison.Ordinal) ||
                stored.Bytes is null ||
                requested.Bytes is null ||
                !stored.Bytes.AsSpan().SequenceEqual(requested.Bytes))
            {
                throw new BusinessMemoryConflictException(
                    "This message identifier was already used for different content.");
            }
        }
    }

    private static async Task<Conversation?> FindKbRootAsync(
        VitreumAdminDbContext db,
        Guid tenantId,
        Guid ownerId,
        CancellationToken cancellationToken) =>
        await db.Conversations.SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.OwnerUserId == ownerId &&
                    item.InteractionType == ConversationInteractionTypes.KbChat,
            cancellationToken);

    private static async Task<IReadOnlyList<BusinessMemoryTurnRecord>> ReadKbTurnsAsync(
        VitreumAdminDbContext db,
        Guid tenantId,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var messages = await db.ConversationMessages.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.ConversationId == conversationId)
            .OrderBy(item => item.Sequence)
            .ToListAsync(cancellationToken);
        var messageIds = messages.Select(message => message.Id).ToArray();
        var media = await db.ConversationMedia.AsNoTracking()
            .Where(item => item.TenantId == tenantId && messageIds.Contains(item.MessageId))
            .OrderBy(item => item.Ordinal)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var mediaByMessage = media
            .GroupBy(item => item.MessageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<ConversationMediaSnapshot>)group.Select(ToSnapshot).ToArray());
        var replies = messages
            .Where(item => item.SourceIdentity.EndsWith(":reply", StringComparison.Ordinal))
            .GroupBy(item => item.SourceIdentity[..^":reply".Length])
            .ToDictionary(group => group.Key, group => group.OrderByDescending(item => item.Sequence).First());
        var turns = new List<BusinessMemoryTurnRecord>();
        foreach (var input in messages.Where(item =>
                     item.Actor == ConversationActors.Owner &&
                     !item.SourceIdentity.EndsWith(":reply", StringComparison.Ordinal)))
        {
            if (!Guid.TryParse(input.SourceIdentity, out var clientMessageId))
            {
                continue;
            }

            replies.TryGetValue(input.SourceIdentity, out var reply);
            var references = ReadResultReferences(reply?.ResultReferences ?? input.ResultReferences);
            var mediaReferences = mediaByMessage.GetValueOrDefault(input.Id, [])
                .Where(item => item.Bytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(item.ContentType))
                .Select(item => new BusinessMemoryMediaReference(item.Id, item.ContentType!))
                .ToArray();
            turns.Add(new BusinessMemoryTurnRecord(
                clientMessageId,
                (input.Sequence + 1) / 2,
                input.RecordedAt,
                input.Text,
                mediaReferences,
                reply?.Text,
                reply is null ? references.ErrorCode : null,
                reply is null ? references.MemoryChanged : references.MemoryChanged,
                ConversationMessageId: input.Id,
                ReplyMessageId: reply?.Id,
                Transcript: input.Transcript));
        }

        return turns;
    }

    private static async Task<BusinessMemoryTurnRecord> ReadKbTurnAsync(
        VitreumAdminDbContext db,
        Guid tenantId,
        Guid conversationId,
        ConversationMessage input,
        CancellationToken cancellationToken)
    {
        var reply = await db.ConversationMessages.AsNoTracking().SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.ConversationId == conversationId &&
                    item.SourceIdentity == input.SourceIdentity + ":reply",
            cancellationToken);
        var media = await db.ConversationMedia.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.MessageId == input.Id)
            .OrderBy(item => item.Ordinal)
            .ToListAsync(cancellationToken);
        var references = ReadResultReferences(reply?.ResultReferences ?? input.ResultReferences);
        return new BusinessMemoryTurnRecord(
            Guid.Parse(input.SourceIdentity),
            (input.Sequence + 1) / 2,
            input.RecordedAt,
            input.Text,
            media
                .Where(item => item.Bytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(item.ContentType))
                .Select(item => new BusinessMemoryMediaReference(item.Id, item.ContentType!))
                .ToArray(),
            reply?.Text,
            reply is null ? references.ErrorCode : null,
            references.MemoryChanged,
            ConversationMessageId: input.Id,
            ReplyMessageId: reply?.Id,
            Transcript: input.Transcript);
    }

    private static async Task EnsureSameKbInputAsync(
        VitreumAdminDbContext db,
        BusinessMemoryCommitRequest request,
        ConversationMessage existing,
        CancellationToken cancellationToken)
    {
        var existingText = VstV1Meter.NormalizeExactText(existing.Text);
        var requestedText = VstV1Meter.NormalizeExactText(request.Text ?? string.Empty);
        if (!string.Equals(existingText, requestedText, StringComparison.Ordinal))
        {
            throw new BusinessMemoryConflictException(
                "This message identifier was already used for different content.");
        }

        var storedMedia = await db.ConversationMedia.AsNoTracking()
            .Where(item => item.TenantId == request.TenantId && item.MessageId == existing.Id)
            .OrderBy(item => item.Ordinal)
            .ToListAsync(cancellationToken);
        if (storedMedia.Count != request.Images.Count)
        {
            throw new BusinessMemoryConflictException(
                "This message identifier was already used for different content.");
        }

        for (var index = 0; index < storedMedia.Count; index++)
        {
            var stored = storedMedia[index];
            var incoming = request.Images[index];
            if (stored.Ordinal != index ||
                stored.Id != incoming.MediaId ||
                !string.Equals(
                    NormalizeContentType(stored.ContentType),
                    NormalizeContentType(incoming.ContentType),
                    StringComparison.Ordinal) ||
                stored.Bytes is null ||
                !stored.Bytes.AsSpan().SequenceEqual(incoming.Bytes))
            {
                throw new BusinessMemoryConflictException(
                    "This message identifier was already used for different content.");
            }
        }
    }

    private static void ValidateAppendRequest(ConversationAppendRequest request)
    {
        if (request.TenantId == Guid.Empty ||
            request.OwnerUserId == Guid.Empty ||
            request.BindingId is not Guid bindingId ||
            bindingId == Guid.Empty ||
            request.BindingGeneration is not long generation ||
            generation <= 0 ||
            string.IsNullOrWhiteSpace(request.Platform) ||
            string.IsNullOrWhiteSpace(request.CounterpartyNamespace) ||
            string.IsNullOrWhiteSpace(request.CounterpartyNativeId) ||
            !ConversationInteractionTypes.IsNative(request.InteractionType) ||
            string.IsNullOrWhiteSpace(request.SourceIdentity))
        {
            throw new BusinessMemoryValidationException(
                "A native message requires verified tenant, owner, binding, platform, counterpart and source identity.");
        }
    }

    private static void ValidateKbCommitRequest(BusinessMemoryCommitRequest request)
    {
        if (request.TenantId == Guid.Empty || request.OwnerId == Guid.Empty ||
            request.ClientMessageId == Guid.Empty)
        {
            throw new BusinessMemoryValidationException(
                "Tenant, owner and client message identifiers are required.");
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

        if (request.ErrorCode is not null && request.Changes is { Count: > 0 })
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
    }

    private static (string? ErrorCode, bool MemoryChanged) ReadResultReferences(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, false);
        }

        using var document = JsonDocument.Parse(value);
        string? errorCode = null;
        var memoryChanged = false;
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (string.Equals(property.Name, "errorCode", StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.String)
            {
                errorCode = property.Value.GetString();
            }
            else if (string.Equals(property.Name, "memoryChanged", StringComparison.OrdinalIgnoreCase) &&
                     property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                memoryChanged = property.Value.GetBoolean();
            }
        }

        return (errorCode, memoryChanged);
    }

    private static string NormalizeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return string.Empty;
        }

        var separator = contentType.IndexOf(';');
        return (separator < 0 ? contentType : contentType[..separator]).Trim().ToLowerInvariant();
    }

    private static ConversationMediaSnapshot ToSnapshot(ConversationMedia media) =>
        new(
            media.Id,
            media.MessageId,
            media.Ordinal,
            media.Kind,
            media.ContentType,
            media.Bytes,
            media.ProviderAttachmentId,
            media.SourceReference,
            media.UnavailableReason);

    private static string KbScopeKey(Guid tenantId, Guid ownerId) =>
        $"kb-chat:{tenantId:D}:{ownerId:D}";

    private static string NativeScopeKey(ConversationAppendRequest request) =>
        $"conversation:{request.TenantId:D}:{request.OwnerUserId:D}:{request.BindingId:D}:{request.BindingGeneration}:{request.Platform}:{request.CounterpartyNamespace}:{request.CounterpartyNativeId}:{request.InteractionType}";

    internal static Guid DeterministicGuid(string value)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        return Guid.Parse(
            hash[..8] + "-" + hash[8..12] + "-" + hash[12..16] + "-" + hash[16..20] + "-" + hash[20..32]);
    }

    private sealed class ConversationClaimCandidate
    {
        public Guid Id { get; set; }
    }
}

internal sealed class ConversationMediaReader(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    IUnitOfWorkManager units,
    ICurrentTenant currentTenant) : IBusinessMemoryMediaStore
{
    public async Task<BusinessMemoryMediaContent?> ReadForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        Guid mediaId,
        CancellationToken cancellationToken = default)
    {
        var rows = await ReadBatchForOwnerAsync(
            tenantId,
            ownerId,
            [mediaId],
            cancellationToken);
        return rows.GetValueOrDefault(mediaId);
    }

    public async Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadBatchForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default)
    {
        if (mediaIds.Count == 0)
        {
            return new Dictionary<Guid, BusinessMemoryMediaContent>();
        }

        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var rows = await (
                    from media in db.ConversationMedia.AsNoTracking()
                    join message in db.ConversationMessages.AsNoTracking()
                        on media.MessageId equals message.Id
                    join conversation in db.Conversations.AsNoTracking()
                        on message.ConversationId equals conversation.Id
                    where media.TenantId == tenantId &&
                          message.TenantId == tenantId &&
                          conversation.TenantId == tenantId &&
                          conversation.OwnerUserId == ownerId &&
                          conversation.InteractionType == ConversationInteractionTypes.KbChat &&
                          mediaIds.Contains(media.Id) &&
                          media.Bytes != null &&
                          media.ContentType != null
                    select new { media.Id, media.Bytes, media.ContentType })
                .ToListAsync(ct);
            return rows
                .GroupBy(row => row.Id)
                .ToDictionary(
                    group => group.Key,
                    group => new BusinessMemoryMediaContent(
                        group.First().Bytes!,
                        group.First().ContentType!));
        }, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadBatchByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default)
    {
        if (mediaIds.Count == 0)
        {
            return new Dictionary<Guid, BusinessMemoryMediaContent>();
        }

        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var rows = await (
                    from media in db.ConversationMedia.AsNoTracking()
                    join message in db.ConversationMessages.AsNoTracking()
                        on media.MessageId equals message.Id
                    join conversation in db.Conversations.AsNoTracking()
                        on message.ConversationId equals conversation.Id
                    where media.TenantId == tenantId &&
                          message.TenantId == tenantId &&
                          conversation.TenantId == tenantId &&
                          conversation.InteractionType == ConversationInteractionTypes.KbChat &&
                          mediaIds.Contains(media.Id) &&
                          media.Bytes != null &&
                          media.ContentType != null
                    select new { media.Id, media.Bytes, media.ContentType })
                .ToListAsync(ct);
            return rows
                .GroupBy(row => row.Id)
                .ToDictionary(
                    group => group.Key,
                    group => new BusinessMemoryMediaContent(
                        group.First().Bytes!,
                        group.First().ContentType!));
        }, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaReference>> ReadReferencesByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default)
    {
        if (mediaIds.Count == 0)
        {
            return new Dictionary<Guid, BusinessMemoryMediaReference>();
        }

        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var rows = await (
                    from media in db.ConversationMedia.AsNoTracking()
                    join message in db.ConversationMessages.AsNoTracking()
                        on media.MessageId equals message.Id
                    join conversation in db.Conversations.AsNoTracking()
                        on message.ConversationId equals conversation.Id
                    where media.TenantId == tenantId &&
                          message.TenantId == tenantId &&
                          conversation.TenantId == tenantId &&
                          conversation.InteractionType == ConversationInteractionTypes.KbChat &&
                          mediaIds.Contains(media.Id)
                    select new { media.Id, media.ContentType })
                .ToListAsync(ct);
            return rows
                .GroupBy(row => row.Id)
                .ToDictionary(
                    group => group.Key,
                    group => new BusinessMemoryMediaReference(
                        group.Key,
                        group.First().ContentType ?? "application/octet-stream"));
        }, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaReference>> ReadReferencesForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default)
    {
        if (mediaIds.Count == 0)
        {
            return new Dictionary<Guid, BusinessMemoryMediaReference>();
        }

        using var tenantScope = currentTenant.Change(tenantId);
        return await ReadAsync(async (db, ct) =>
        {
            var rows = await (
                    from media in db.ConversationMedia.AsNoTracking()
                    join message in db.ConversationMessages.AsNoTracking()
                        on media.MessageId equals message.Id
                    join conversation in db.Conversations.AsNoTracking()
                        on message.ConversationId equals conversation.Id
                    where media.TenantId == tenantId &&
                          message.TenantId == tenantId &&
                          conversation.TenantId == tenantId &&
                          conversation.OwnerUserId == ownerId &&
                          conversation.InteractionType == ConversationInteractionTypes.KbChat &&
                          mediaIds.Contains(media.Id)
                    select new { media.Id, media.ContentType })
                .ToListAsync(ct);
            return rows
                .GroupBy(row => row.Id)
                .ToDictionary(
                    group => group.Key,
                    group => new BusinessMemoryMediaReference(
                        group.Key,
                        group.First().ContentType ?? "application/octet-stream"));
        }, cancellationToken);
    }

    private async Task<T> ReadAsync<T>(
        Func<VitreumAdminDbContext, CancellationToken, Task<T>> read,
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
}
