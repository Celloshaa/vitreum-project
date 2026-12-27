using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;
namespace Vitreum.Social;

public sealed record SocialOutboundIntent(string CommandIdentity, InstagramCommand Command);

public sealed record SocialOutboundReservation(
    Guid Id,
    string CommandIdentity,
    string Operation,
    string IdempotencyKey,
    string Fingerprint,
    string AuthorizedCommand,
    string State,
    string? ResourceId,
    string? ResultJson,
    string? ProviderRequestId,
    Guid? BindingId,
    long? BindingGeneration,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public interface ISocialOutboundCommandLedger
{
    Task<IReadOnlyList<SocialOutboundReservation>> ReserveInCurrentUnitAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        string providerAccountId,
        IReadOnlyList<SocialOutboundIntent> intents,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SocialOutboundReservation>> ReadAsync(
        Guid tenantId,
        IReadOnlyCollection<string> identities,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SocialOutboundReservation>> ReadByOperationIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> operationIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SocialOutboundReservation>> ReadByResourceAsync(
        Guid tenantId,
        Guid bindingId,
        long? bindingGeneration,
        string resourceId,
        CancellationToken cancellationToken = default);

    Task UpdateResultInCurrentUnitAsync(
        Guid tenantId,
        string identity,
        InstagramWriteResult result,
        string? providerRequestId,
        CancellationToken cancellationToken = default);
}

public static class InstagramCommandCodec
{
    public static string Serialize(InstagramCommand command) => JsonSerializer.Serialize(command, command.GetType());

    public static InstagramCommand Deserialize(string operation, string authorizedCommand) => operation switch
    {
        nameof(SendMessage) => JsonSerializer.Deserialize<SendMessage>(authorizedCommand) ?? throw new JsonException(),
        nameof(ReplyComment) => JsonSerializer.Deserialize<ReplyComment>(authorizedCommand) ?? throw new JsonException(),
        nameof(MarkRead) => JsonSerializer.Deserialize<MarkRead>(authorizedCommand) ?? throw new JsonException(),
        _ => throw new NotSupportedException("The authorized command cannot be replayed by this adapter.")
    };
}

internal sealed class SocialCommandExecutor(IDbContextProvider<VitreumSocialDbContext> contexts, IUnitOfWorkManager units)
    : ISocialOutboundCommandLedger
{
    internal static string Fingerprint(string accountId, InstagramCommand command) =>
        Fingerprint(accountId, command.GetType().Name, InstagramCommandCodec.Serialize(command));

    private static string Fingerprint(string accountId, string operation, string authorizedCommand) =>
        Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(accountId + ":" + operation + ":" + authorizedCommand)));

    public async Task<IReadOnlyList<SocialOutboundReservation>> ReserveInCurrentUnitAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        string providerAccountId,
        IReadOnlyList<SocialOutboundIntent> intents,
        CancellationToken cancellationToken = default)
    {
        if (units.Current?.Options.IsTransactional != true)
            throw new InvalidOperationException("Outbound reservation requires an active PostgreSQL transaction.");
        if (bindingId == Guid.Empty || bindingGeneration <= 0 || string.IsNullOrWhiteSpace(providerAccountId))
            throw new ArgumentException("An exact binding, generation and provider account are required.");
        if (intents.Count == 0) return [];

        var distinct = intents.GroupBy(item => item.CommandIdentity, StringComparer.Ordinal)
            .Select(group => group.Single())
            .ToArray();
        var db = await contexts.GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;
        foreach (var intent in distinct)
        {
            if (string.IsNullOrWhiteSpace(intent.CommandIdentity) || intent.CommandIdentity.Length > 256)
                throw new ArgumentException("Bounded command identity required.");
            var operation = intent.Command.GetType().Name;
            var authorized = InstagramCommandCodec.Serialize(intent.Command);
            var fingerprint = Fingerprint(providerAccountId, operation, authorized);
            var key = SocialOutboundCommand.Key(tenantId, intent.CommandIdentity);
            var id = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "VitreumSocialOutboundCommands"
                    ("Id","TenantId","BindingId","BindingGeneration","CommandIdentity","Operation","ProviderAccountId","IdempotencyKey","AuthorizedCommand","State","Attempts","CreatedAt","UpdatedAt","Fingerprint")
                VALUES
                    ({id},{tenantId},{bindingId},{bindingGeneration},{intent.CommandIdentity},{operation},{providerAccountId},{key},CAST({authorized} AS jsonb),'pending',0,{now},{now},{fingerprint})
                ON CONFLICT ("TenantId","CommandIdentity") DO NOTHING
                """, cancellationToken);
        }

        var identities = distinct.Select(item => item.CommandIdentity).ToArray();
        var rows = await db.OutboundCommands.AsNoTracking()
            .Where(item => item.TenantId == tenantId && identities.Contains(item.CommandIdentity))
            .ToDictionaryAsync(item => item.CommandIdentity, StringComparer.Ordinal, cancellationToken);
        var reservations = new List<SocialOutboundReservation>(distinct.Length);
        foreach (var intent in distinct)
        {
            if (!rows.TryGetValue(intent.CommandIdentity, out var row))
                throw new InvalidOperationException("Outbound reservation was not persisted.");
            var operation = intent.Command.GetType().Name;
            var authorized = InstagramCommandCodec.Serialize(intent.Command);
            var fingerprint = Fingerprint(providerAccountId, operation, authorized);
            if (row.Fingerprint != fingerprint ||
                row.Operation != operation ||
                row.ProviderAccountId != providerAccountId ||
                row.BindingId != bindingId ||
                row.BindingGeneration != bindingGeneration)
            {
                throw new SocialProviderException("command_intent_conflict");
            }

            reservations.Add(ToReservation(row));
        }

        return reservations;
    }

    public async Task<IReadOnlyList<SocialOutboundReservation>> ReadAsync(
        Guid tenantId,
        IReadOnlyCollection<string> identities,
        CancellationToken cancellationToken = default)
    {
        if (identities.Count == 0) return [];
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var rows = await db.OutboundCommands.AsNoTracking()
            .Where(item => item.TenantId == tenantId && identities.Contains(item.CommandIdentity))
            .ToListAsync(cancellationToken);
        if (uow is not null) await uow.CompleteAsync(cancellationToken);
        var byIdentity = rows.ToDictionary(item => item.CommandIdentity, StringComparer.Ordinal);
        return identities
            .Select(identity => byIdentity.GetValueOrDefault(identity))
            .Where(row => row is not null)
            .Select(row => ToReservation(row!))
            .ToArray();
    }

    public async Task<IReadOnlyList<SocialOutboundReservation>> ReadByOperationIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> operationIds,
        CancellationToken cancellationToken = default)
    {
        if (operationIds.Count == 0) return [];
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var rows = await db.OutboundCommands.AsNoTracking()
            .Where(item => item.TenantId == tenantId && operationIds.Contains(item.Id))
            .ToListAsync(cancellationToken);
        if (uow is not null) await uow.CompleteAsync(cancellationToken);
        return rows.Select(ToReservation).ToArray();
    }

    public async Task<IReadOnlyList<SocialOutboundReservation>> ReadByResourceAsync(
        Guid tenantId,
        Guid bindingId,
        long? bindingGeneration,
        string resourceId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || bindingId == Guid.Empty || string.IsNullOrWhiteSpace(resourceId)) return [];
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var rows = await db.OutboundCommands.AsNoTracking()
            .Where(item => item.TenantId == tenantId &&
                           item.BindingId == bindingId &&
                           (bindingGeneration == null || item.BindingGeneration == bindingGeneration) &&
                           item.ResourceId == resourceId &&
                           (item.Operation == nameof(SendMessage) || item.Operation == nameof(ReplyComment)))
            .OrderByDescending(item => item.UpdatedAt)
            .ToListAsync(cancellationToken);
        if (uow is not null) await uow.CompleteAsync(cancellationToken);
        return rows.Select(ToReservation).ToArray();
    }

    public async Task UpdateResultInCurrentUnitAsync(
        Guid tenantId,
        string identity,
        InstagramWriteResult result,
        string? providerRequestId,
        CancellationToken cancellationToken = default)
    {
        if (units.Current?.Options.IsTransactional != true)
            throw new InvalidOperationException("Outbound result update requires an active PostgreSQL transaction.");
        var db = await contexts.GetDbContextAsync();
        var command = await db.OutboundCommands.SingleAsync(
            item => item.TenantId == tenantId && item.CommandIdentity == identity,
            cancellationToken);
        command.State = result.State;
        command.ResourceId = result.ResourceId;
        command.ResultJson = JsonSerializer.Serialize(result, (JsonSerializerOptions?)null);
        command.ProviderRequestId = providerRequestId;
        command.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    internal async Task<InstagramWriteResult> ExecuteAsync(Guid tenant, string identity, string accountId, InstagramCommand command,
        Func<string, InstagramWriteResult> action, CancellationToken ct) =>
        await ExecuteAsync(tenant, null, null, identity, accountId, command, action, ct);

    internal async Task<InstagramWriteResult> ExecuteAsync(Guid tenant, Guid? bindingId, long? bindingGeneration,
        string identity, string accountId, InstagramCommand command,
        Func<string, InstagramWriteResult> action, CancellationToken ct,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult>? readback = null)
    {
        if (string.IsNullOrWhiteSpace(identity) || identity.Length > 256) throw new ArgumentException("Bounded command identity required.");
        var authorized = InstagramCommandCodec.Serialize(command);
        var fingerprint = Fingerprint(accountId, command);
        var key = SocialOutboundCommand.Key(tenant, identity);
        var operation = command.GetType().Name;
        SocialOutboundCommand? recoverable = null;
        using (var uow = units.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await contexts.GetDbContextAsync(); var now = DateTimeOffset.UtcNow; var id = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "VitreumSocialOutboundCommands"
                    ("Id","TenantId","BindingId","BindingGeneration","CommandIdentity","Operation","ProviderAccountId","IdempotencyKey","AuthorizedCommand","State","Attempts","CreatedAt","UpdatedAt","Fingerprint")
                VALUES
                    ({id},{tenant},{bindingId},{bindingGeneration},{identity},{operation},{accountId},{key},CAST({authorized} AS jsonb),'pending',0,{now},{now},{fingerprint})
                ON CONFLICT ("TenantId","CommandIdentity") DO NOTHING
                """, ct);
            var commandRow = await db.OutboundCommands.SingleAsync(x => x.TenantId == tenant && x.CommandIdentity == identity, ct);
            if (commandRow.Fingerprint != fingerprint ||
                commandRow.Operation != operation ||
                commandRow.ProviderAccountId != accountId ||
                (bindingId is not null &&
                 (commandRow.BindingId != bindingId || commandRow.BindingGeneration != bindingGeneration)))
            {
                throw new SocialProviderException("command_intent_conflict");
            }

            if (commandRow.ResultJson is not null && commandRow.State != "ambiguous")
            {
                await uow.CompleteAsync(ct);
                return Stored(commandRow);
            }

            if (commandRow.State == "ambiguous" || commandRow.State == "pending" && commandRow.Attempts > 0)
            {
                if (commandRow.State == "pending")
                {
                    commandRow.State = "ambiguous";
                    commandRow.UpdatedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(ct);
                }

                recoverable = commandRow;
                await uow.CompleteAsync(ct);
            }
            else if (commandRow.State != "pending")
            {
                await uow.CompleteAsync(ct);
                return Stored(commandRow);
            }
            else
            {
                commandRow.Attempts = 1;
                commandRow.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
                await uow.CompleteAsync(ct);
            }
        }

        if (recoverable is not null)
            return await ReconcileRecoverableAsync(tenant, recoverable, readback, ct);

        InstagramWriteResult result;
        try { result = action(key); }
        catch (SocialProviderException e)
        {
            // Only local refusals are known to precede execution. Provider 429/5xx/network remain ambiguous.
            var state = e.Code == "provider_not_configured" || e.Details?.RefusedBeforeExecution == true ? "failed" : "ambiguous";
            await StoreAsync(tenant, identity, new(null, state), e.Details?.RequestId, CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await StoreAsync(tenant, identity, new(null, "ambiguous"), null, CancellationToken.None); throw;
        }
        await StoreAsync(tenant, identity, result, result.RequestId, ct); return result;
    }

    internal async Task<InstagramWriteResult> ResolveAsync(Guid tenant, string identity, string resourceId,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult> read, CancellationToken ct,
        Guid? bindingId = null, long? bindingGeneration = null)
    {
        // Resolution never sends a write; insufficient read evidence leaves the reservation untouched.
        SocialOutboundCommand command;
        using (var readUow = units.Begin(requiresNew: true, isTransactional: false))
        {
            var readDb = await contexts.GetDbContextAsync();
            command = await readDb.OutboundCommands.AsNoTracking()
                .SingleAsync(x => x.TenantId == tenant && x.CommandIdentity == identity, ct);
            await readUow.CompleteAsync(ct);
        }

        if (bindingId is not null &&
            (command.BindingId != bindingId || command.BindingGeneration != bindingGeneration))
            throw new SocialProviderException("command_intent_conflict");
        if (command.ResultJson is not null && command.State is not ("pending" or "ambiguous"))
            return Stored(command);

        var resolvedResourceId = command.Operation switch
        {
            nameof(CreatePost) => ResolvePostResource(command, resourceId, read),
            nameof(SendMessage) => ReconcileSendMessage(command, DeserializeCommand<SendMessage>(command), read, ct)
                ?? throw new SocialProviderException("reconciliation_unproven"),
            nameof(ReplyComment) => ReconcileReplyComment(command, DeserializeCommand<ReplyComment>(command), read, ct)
                ?? throw new SocialProviderException("reconciliation_unproven"),
            _ => throw new SocialProviderException("reconciliation_unsupported")
        };

        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        var current = await db.OutboundCommands.SingleAsync(x => x.TenantId == tenant && x.CommandIdentity == identity, ct);
        if (bindingId is not null &&
            (current.BindingId != bindingId || current.BindingGeneration != bindingGeneration))
            throw new SocialProviderException("command_intent_conflict");

        InstagramWriteResult resolved;
        if (current.State is "pending" or "ambiguous")
        {
            current.State = "reconciled";
            current.ResourceId = resolvedResourceId;
            current.UpdatedAt = DateTimeOffset.UtcNow;
            resolved = new InstagramWriteResult(resolvedResourceId, current.State);
        }
        else
        {
            resolved = Stored(current);
        }

        current.ResultJson = JsonSerializer.Serialize(resolved);
        await db.SaveChangesAsync(ct);
        await uow.CompleteAsync(ct);
        return resolved;
    }

    private async Task<InstagramWriteResult> ReconcileRecoverableAsync(
        Guid tenant,
        SocialOutboundCommand snapshot,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult>? readback,
        CancellationToken ct)
    {
        if (readback is null)
            return new InstagramWriteResult(snapshot.ResourceId, "ambiguous");

        string? resourceId = null;
        try
        {
            resourceId = snapshot.Operation switch
            {
                nameof(SendMessage) => ReconcileSendMessage(snapshot, DeserializeCommand<SendMessage>(snapshot), readback, ct),
                nameof(ReplyComment) => ReconcileReplyComment(snapshot, DeserializeCommand<ReplyComment>(snapshot), readback, ct),
                _ => null
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new InstagramWriteResult(snapshot.ResourceId, "ambiguous");
        }

        if (resourceId is null)
            return new InstagramWriteResult(snapshot.ResourceId, "ambiguous");

        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        var current = await db.OutboundCommands.SingleAsync(
            x => x.TenantId == tenant && x.CommandIdentity == snapshot.CommandIdentity,
            ct);
        if (current.State is "pending" or "ambiguous")
        {
            current.State = "reconciled";
            current.ResourceId = resourceId;
            current.UpdatedAt = DateTimeOffset.UtcNow;
            var reconciled = new InstagramWriteResult(resourceId, current.State);
            current.ResultJson = JsonSerializer.Serialize(reconciled);
            await db.SaveChangesAsync(ct);
            await uow.CompleteAsync(ct);
            return reconciled;
        }

        var stored = Stored(current);
        await uow.CompleteAsync(ct);
        return stored;
    }

    private static T DeserializeCommand<T>(SocialOutboundCommand row) where T : InstagramCommand =>
        JsonSerializer.Deserialize<T>(row.AuthorizedCommand ?? string.Empty) ?? throw new JsonException();

    private static string ResolvePostResource(
        SocialOutboundCommand command,
        string resourceId,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult> read)
    {
        if (string.IsNullOrWhiteSpace(resourceId))
            throw new SocialProviderException("reconciliation_unproven");
        var evidence = read(new Post(resourceId), new SocialPageRequest());
        if (!string.Equals(evidence.Id, resourceId, StringComparison.Ordinal) ||
            !string.Equals(evidence.CorrelationId, command.IdempotencyKey, StringComparison.Ordinal))
            throw new SocialProviderException("reconciliation_unproven");
        return resourceId;
    }

    private static string? ReconcileSendMessage(
        SocialOutboundCommand row,
        SendMessage send,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult> read,
        CancellationToken ct)
    {
        if (send.Options is not null || send.ReplyTo is not null ||
            send.AttachmentUrl is not null || send.AttachmentType is not null ||
            string.IsNullOrWhiteSpace(send.ConversationId) || string.IsNullOrWhiteSpace(send.Text))
            return null;

        string? match = null;
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var result = read(
                new Messages(send.ConversationId, NewestFirst: false),
                new SocialPageRequest(Cursor: cursor));
            if (result.Payload is not InstagramProviderListConversationMessagesResponse page ||
                page.Data is null || page.Pagination is null)
                throw new SocialProviderException("reconciliation_unproven");

            foreach (var message in page.Data)
            {
                if (message is null ||
                    !string.Equals(message.AccountId, row.ProviderAccountId, StringComparison.Ordinal) ||
                    !string.Equals(message.Platform, "instagram", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(message.Direction.Value, "outgoing", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(message.ConversationId, send.ConversationId, StringComparison.Ordinal) ||
                    message.IsDeleted == true || message.IsEdited == true ||
                    message.DeliveryError is not null ||
                    message.DeliveryStatus is { } deliveryStatus &&
                    (string.Equals(deliveryStatus.Value, "failed", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(deliveryStatus.Value, "deleted", StringComparison.OrdinalIgnoreCase)) ||
                    message.Attachments is { Count: > 0 } ||
                    !string.Equals(message.Message, send.Text, StringComparison.Ordinal) ||
                    string.IsNullOrWhiteSpace(message.Id))
                    continue;

                if (match is not null)
                    return null;
                match = message.Id;
            }

            if (!page.Pagination.HasMore)
                return match;
            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
                throw new SocialProviderException("reconciliation_unproven");
            cursor = next;
        }
    }

    private static string? ReconcileReplyComment(
        SocialOutboundCommand row,
        ReplyComment reply,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult> read,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reply.Text) || !TryReplyTarget(row, reply, out var postId, out var targetCommentId))
            return null;

        var nodes = ReadCommentTree(postId, read, ct);
        if (nodes is null || nodes.Count == 0)
            return null;

        var parents = nodes.Values
            .Where(node => TryOwnedComment(row, postId, node.Comment, out var leaf) &&
                           string.Equals(leaf, targetCommentId, StringComparison.Ordinal))
            .ToArray();
        if (parents.Length != 1)
            return null;

        var parent = parents[0];
        var matches = nodes.Values
            .Where(node => string.Equals(node.ParentId, parent.Comment.Id, StringComparison.Ordinal) &&
                           node.Comment.FromValue?.IsOwner == true &&
                           node.Comment.IsHidden != true &&
                           string.Equals(node.Comment.Message, reply.Text, StringComparison.Ordinal) &&
                           TryOwnedComment(row, postId, node.Comment, out _))
            .Select(node => node.Comment.Id)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private sealed record CommentNode(InstagramProviderComment Comment, string? ParentId);

    private static Dictionary<string, CommentNode>? ReadCommentTree(
        string postId,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult> read,
        CancellationToken ct)
    {
        var nodes = new Dictionary<string, CommentNode>(StringComparer.Ordinal);
        var conflicts = new HashSet<string>(StringComparer.Ordinal);
        var pendingParents = new Queue<string>();
        var expandedParents = new HashSet<string>(StringComparer.Ordinal);

        void AddTree(InstagramProviderComment comment, string? inheritedParent)
        {
            if (string.IsNullOrWhiteSpace(comment.Id) ||
                string.Equals(comment.Id, inheritedParent, StringComparison.Ordinal))
                return;

            var parentId = string.IsNullOrWhiteSpace(comment.ParentId) ? inheritedParent : comment.ParentId;
            if (!string.IsNullOrWhiteSpace(parentId) &&
                string.Equals(parentId, comment.Id, StringComparison.Ordinal))
            {
                conflicts.Add(comment.Id);
                return;
            }

            if (nodes.TryGetValue(comment.Id, out var existing))
            {
                if (!string.Equals(existing.ParentId, parentId, StringComparison.Ordinal) ||
                    !string.Equals(existing.Comment.Message, comment.Message, StringComparison.Ordinal) ||
                    !string.Equals(existing.Comment.FromValue?.Id, comment.FromValue?.Id, StringComparison.Ordinal) ||
                    existing.Comment.FromValue?.IsOwner != comment.FromValue?.IsOwner ||
                    existing.Comment.IsHidden != comment.IsHidden ||
                    !string.Equals(existing.Comment.PlatformCommentId, comment.PlatformCommentId, StringComparison.Ordinal))
                    conflicts.Add(comment.Id);
                return;
            }

            nodes.Add(comment.Id, new CommentNode(comment, parentId));
            if (comment.RepliesHasMore == true)
                pendingParents.Enqueue(comment.Id);

            foreach (var nested in comment.Replies ?? [])
                AddTree(nested, comment.Id);
        }

        foreach (var root in ReadAllCommentPages(postId, parentId: null, read, ct))
            AddTree(root, null);

        while (pendingParents.Count > 0)
        {
            var parentId = pendingParents.Dequeue();
            if (!expandedParents.Add(parentId))
                continue;
            foreach (var reply in ReadAllCommentPages(postId, parentId, read, ct))
                AddTree(reply, parentId);
        }

        return conflicts.Count == 0 ? nodes : null;
    }

    private static List<InstagramProviderComment> ReadAllCommentPages(
        string postId,
        string? parentId,
        Func<InstagramRead, SocialPageRequest, InstagramProviderResult> read,
        CancellationToken ct)
    {
        var rows = new List<InstagramProviderComment>();
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var result = read(
                new Comments(postId, parentId),
                new SocialPageRequest(Cursor: cursor));
            if (result.Payload is not InstagramProviderListPostCommentsResponse page ||
                page.Data is null || page.Pagination is null)
                throw new SocialProviderException("reconciliation_unproven");

            rows.AddRange(page.Data.Where(item => item is not null));
            if (!page.Pagination.HasMore)
                return rows;
            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
                throw new SocialProviderException("reconciliation_unproven");
            cursor = next;
        }
    }

    private static bool TryReplyTarget(
        SocialOutboundCommand row,
        ReplyComment reply,
        out string postId,
        out string platformCommentId)
    {
        postId = string.Empty;
        platformCommentId = string.Empty;
        if (string.IsNullOrWhiteSpace(reply.CommentId))
            return false;

        if (reply.CommentId.Contains(':', StringComparison.Ordinal))
        {
            if (!TryParseCommentComposite(reply.CommentId, out var accountId, out postId, out platformCommentId) ||
                !string.Equals(accountId, row.ProviderAccountId, StringComparison.Ordinal) ||
                !string.IsNullOrWhiteSpace(reply.PostId) &&
                !string.Equals(reply.PostId, postId, StringComparison.Ordinal))
                return false;
            return true;
        }

        if (string.IsNullOrWhiteSpace(reply.PostId))
            return false;
        postId = reply.PostId;
        platformCommentId = reply.CommentId;
        return true;
    }

    private static bool TryOwnedComment(
        SocialOutboundCommand row,
        string postId,
        InstagramProviderComment comment,
        out string platformCommentId)
    {
        platformCommentId = string.Empty;
        if (!string.IsNullOrWhiteSpace(comment.Platform) &&
            !string.Equals(comment.Platform, "instagram", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!TryParseCommentComposite(comment.Id, out var accountId, out var commentPostId, out platformCommentId) ||
            !string.Equals(accountId, row.ProviderAccountId, StringComparison.Ordinal) ||
            !string.Equals(commentPostId, postId, StringComparison.Ordinal))
            return false;
        return string.IsNullOrWhiteSpace(comment.PlatformCommentId) ||
               string.Equals(comment.PlatformCommentId, platformCommentId, StringComparison.Ordinal);
    }

    private static bool TryParseCommentComposite(
        string? value,
        out string accountId,
        out string postId,
        out string platformCommentId)
    {
        accountId = postId = platformCommentId = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var parts = value.Split(':');
        if (parts.Length != 3 || parts.Any(string.IsNullOrWhiteSpace))
            return false;
        accountId = parts[0];
        postId = parts[1];
        platformCommentId = parts[2];
        return true;
    }

    private static InstagramWriteResult Stored(SocialOutboundCommand row) =>
        row.ResultJson is null
            ? new(row.ResourceId, row.State)
            : JsonSerializer.Deserialize<InstagramWriteResult>(row.ResultJson) ?? new(row.ResourceId, row.State);

    private static SocialOutboundReservation ToReservation(SocialOutboundCommand row) =>
        new(
            row.Id,
            row.CommandIdentity,
            row.Operation,
            row.IdempotencyKey,
            row.Fingerprint ?? string.Empty,
            row.AuthorizedCommand ?? string.Empty,
            row.State,
            row.ResourceId,
            row.ResultJson,
            row.ProviderRequestId,
            row.BindingId,
            row.BindingGeneration,
            row.CreatedAt,
            row.UpdatedAt);

    private async Task StoreAsync(Guid tenant, string identity, InstagramWriteResult result, string? requestId, CancellationToken ct)
    {
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        await db.OutboundCommands.Where(x => x.TenantId == tenant && x.CommandIdentity == identity).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.State, result.State).SetProperty(x => x.ResourceId, result.ResourceId)
            .SetProperty(x => x.ResultJson, JsonSerializer.Serialize(result, (JsonSerializerOptions?)null)).SetProperty(x => x.ProviderRequestId, requestId).SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);
        await uow.CompleteAsync(ct);
    }
}
