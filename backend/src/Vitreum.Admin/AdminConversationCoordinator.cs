using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record AdminSendResult(
    string CommandIdentity,
    string State,
    string? ProviderResourceId,
    long ConversationRevision,
    bool Sent);

internal sealed class AdminConversationCoordinator(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICurrentTenant currentTenant,
    ConversationCore conversations,
    AdminInstagramOperations instagram,
    IInstagramBindingReader bindings,
    InstagramChannelEvidenceReader evidence,
    AdminInstagramMediaResolver media,
    ILogger<AdminConversationCoordinator> logger)
{
    private static readonly Action<ILogger, Guid, string, Exception?> LogDmBlocked =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogDmBlocked)),
            "Instagram DM automation blocked for conversation {ConversationId} after provider code {ProviderCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogDmEvidenceFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(2, nameof(LogDmEvidenceFailed)),
            "Instagram DM evidence read failed for conversation {ConversationId} with code {FailureCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogDmDraftFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(3, nameof(LogDmDraftFailed)),
            "Instagram DM draft failed for conversation {ConversationId} with code {FailureCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogCommentBlocked =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(4, nameof(LogCommentBlocked)),
            "Instagram comment automation blocked for conversation {ConversationId} after provider code {ProviderCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogCommentEvidenceFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(5, nameof(LogCommentEvidenceFailed)),
            "Instagram comment evidence read failed for conversation {ConversationId} with code {FailureCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogCommentDecisionFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(6, nameof(LogCommentDecisionFailed)),
            "Instagram comment decision failed for conversation {ConversationId} with code {FailureCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogDeliveryBlocked =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(7, nameof(LogDeliveryBlocked)),
            "Instagram delivery blocked for conversation {ConversationId} after provider code {ProviderCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogDeliveryFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(8, nameof(LogDeliveryFailed)),
            "Instagram delivery failed for conversation {ConversationId} with provider code {ProviderCode}.");

    private static readonly Action<ILogger, Guid, string, Exception?> LogDeliveryException =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(9, nameof(LogDeliveryException)),
            "Instagram delivery failed for conversation {ConversationId} ({ExceptionType}).");

    public async Task<AdminSendResult> DraftAndSendAsync(
        Guid tenantId,
        Guid conversationId,
        long? expectedRevision = null,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var db = await contexts.GetDbContextAsync();

        var conversation = await db.Conversations.SingleAsync(
            x => x.Id == conversationId && x.TenantId == tenantId,
            cancellationToken);

        var revision = expectedRevision ?? conversation.Revision;
        var commandIdentity = CommandIdentity(conversation, revision);

        if (conversation.Revision != revision)
        {
            return Terminal(commandIdentity, "stale", revision);
        }

        if (conversation.AutomationBlockedAt is not null)
        {
            return Terminal(commandIdentity, "blocked", revision);
        }

        if (conversation.AccountBindingId is not Guid bindingId ||
            !await bindings.IsConnectedAsync(tenantId, bindingId, cancellationToken))
        {
            return Terminal(commandIdentity, "identity_unresolved", revision);
        }

        if (conversation.ProviderStandby ||
            !string.Equals(conversation.Ownership, "ai", StringComparison.Ordinal))
        {
            return Terminal(commandIdentity, "human_owned", revision);
        }

        var existing = await db.Messages.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.CommandIdentity == commandIdentity,
            cancellationToken);

        if (existing is not null)
        {
            return new(
                commandIdentity,
                "already_sent",
                existing.ProviderMessageId,
                revision,
                Sent: true);
        }

        return conversation.Channel switch
        {
            "dm" => await ProcessDirectMessageAsync(
                db,
                conversation,
                bindingId,
                revision,
                commandIdentity,
                cancellationToken),
            "public_comment" => await ProcessPublicCommentAsync(
                db,
                conversation,
                bindingId,
                revision,
                commandIdentity,
                cancellationToken),
            _ => Terminal(commandIdentity, "unsupported_channel", revision)
        };
    }

    public async Task<AdminSendResult> DirectHumanSendAsync(
        Guid tenantId,
        Guid conversationId,
        string requestId,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 96)
        {
            throw new ArgumentException("A bounded human request id is required.", nameof(requestId));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Human reply text is required.", nameof(text));
        }

        using var tenantScope = currentTenant.Change(tenantId);
        var db = await contexts.GetDbContextAsync();

        var conversation = await db.Conversations.SingleAsync(
            x => x.Id == conversationId && x.TenantId == tenantId,
            cancellationToken);

        conversation.SetOwnership("human");
        var revision = conversation.Revision;
        var commandIdentity = $"admin.human.reply:{conversation.Id:N}:{requestId.Trim()}";

        var existing = await db.Messages.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.CommandIdentity == commandIdentity,
            cancellationToken);

        if (existing is not null)
        {
            return new(
                commandIdentity,
                "already_sent",
                existing.ProviderMessageId,
                revision,
                Sent: true);
        }

        var providerResult = await instagram.ExecuteAsync(
            tenantId,
            commandIdentity,
            new SendMessage(conversation.ProviderConversationId, text),
            cancellationToken);

        var sentAt = DateTimeOffset.UtcNow;
        db.Messages.Add(new AdminMessage(
            Guid.NewGuid(),
            tenantId,
            conversation.Id,
            conversation.CustomerId,
            providerResult.ResourceId,
            providerEventId: null,
            commandIdentity,
            revision,
            "outbound",
            "human",
            text,
            sentAt,
            "direct-human"));

        conversation.RecordOutbound(sentAt);
        await db.SaveChangesAsync(cancellationToken);

        return new(
            commandIdentity,
            providerResult.State,
            providerResult.ResourceId,
            revision,
            Sent: true);
    }

    public async Task SetAiOwnershipAsync(
        Guid tenantId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var db = await contexts.GetDbContextAsync();
        var conversation = await db.Conversations.SingleAsync(
            x => x.Id == conversationId && x.TenantId == tenantId,
            cancellationToken);

        conversation.SetOwnership("ai");
        conversation.ScheduleAi(conversation.Revision, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<AdminSendResult> ProcessDirectMessageAsync(
        VitreumAdminDbContext db,
        AdminConversation conversation,
        Guid bindingId,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        DmPreparation prepared;
        try
        {
            prepared = await PrepareDirectMessageAsync(
                db,
                conversation,
                bindingId,
                revision,
                commandIdentity,
                cancellationToken);
        }
        catch (SocialProviderException exception) when (IsAutomationBlocking(exception))
        {
            await BlockAsync(db, conversation, cancellationToken);
            LogDmBlocked(logger, conversation.Id, exception.Code, null);
            return Terminal(commandIdentity, "blocked", revision);
        }
        catch (InstagramChannelReadException exception)
        {
            LogDmEvidenceFailed(logger, conversation.Id, exception.Code, null);
            return Terminal(commandIdentity, "failed", revision);
        }

        if (prepared.Terminal is not null)
        {
            return prepared.Terminal;
        }

        var draft = await conversations.RunDmDraftAsync(prepared.Request!, cancellationToken);
        if (draft.ErrorCode is not null || string.IsNullOrWhiteSpace(draft.Text))
        {
            LogDmDraftFailed(logger, conversation.Id, draft.ErrorCode ?? "empty_draft", null);
            return Terminal(commandIdentity, "failed", revision);
        }

        return await DeliverAsync(
            db,
            conversation,
            revision,
            commandIdentity,
            draft.Text,
            "ai",
            new SendMessage(conversation.ProviderConversationId, draft.Text),
            cancellationToken);
    }

    private async Task<DmPreparation> PrepareDirectMessageAsync(
        VitreumAdminDbContext db,
        AdminConversation conversation,
        Guid bindingId,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        var messages = await evidence.ReadMessagesAsync(
            conversation.TenantId!.Value,
            conversation.ProviderConversationId,
            cancellationToken);
        var inboundMessages = await db.Messages
            .AsNoTracking()
            .Where(x => x.TenantId == conversation.TenantId &&
                        x.ConversationId == conversation.Id &&
                        x.ProviderDeletedAt == null &&
                        x.Direction == "inbound" &&
                        x.ConversationRevision <= revision)
            .ToListAsync(cancellationToken);
        var inboundIds = inboundMessages
            .Where(x => !string.IsNullOrWhiteSpace(x.ProviderMessageId))
            .Select(x => x.ProviderMessageId!)
            .ToHashSet(StringComparer.Ordinal);
        var targetMatches = messages
            .Select((row, index) => new { Row = row, Index = index })
            .Where(item => !string.IsNullOrWhiteSpace(item.Row.Id) && inboundIds.Contains(item.Row.Id))
            .ToArray();
        if (targetMatches.Length == 0)
        {
            return DmFailed(Terminal(commandIdentity, "no_message", revision));
        }

        var target = targetMatches[^1];
        if (messages.Count(item => string.Equals(item.Id, target.Row.Id, StringComparison.Ordinal)) != 1)
        {
            return DmFailed(Terminal(
                commandIdentity,
                "failed",
                revision));
        }

        var targetProviderMessageId = target.Row.Id;
        var observedAt = conversation.LastInboundAt ?? inboundMessages.Max(x => x.OccurredAt);
        if (!string.Equals(target.Row.Direction.Value, "incoming", StringComparison.OrdinalIgnoreCase))
        {
            return DmFailed(Terminal(commandIdentity, "skipped", revision));
        }

        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(
            item => item.TenantId == conversation.TenantId && item.Id == conversation.CustomerId,
            cancellationToken);
        if (customer is null ||
            string.IsNullOrWhiteSpace(target.Row.SenderId) ||
            !string.Equals(target.Row.SenderId, customer.ProviderCustomerId, StringComparison.Ordinal))
        {
            return DmFailed(Terminal(commandIdentity, "identity_unresolved", revision));
        }

        var stored = (await db.Messages
                .AsNoTracking()
                .Where(x => x.TenantId == conversation.TenantId &&
                            x.ConversationId == conversation.Id &&
                            x.ProviderMessageId != null)
                .ToListAsync(cancellationToken))
            .GroupBy(x => x.ProviderMessageId!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var cacheRows = await db.MessageMedia
            .Where(x => x.TenantId == conversation.TenantId && x.ConversationId == conversation.Id)
            .ToListAsync(cancellationToken);
        var cache = new Dictionary<(string ProviderMessageId, int Ordinal), AdminMessageMedia>();
        foreach (var row in cacheRows)
        {
            cache[(row.ProviderMessageId, row.Ordinal)] = row;
        }

        var history = new List<ChannelConversationMessage>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < target.Index; index++)
        {
            var providerMessage = messages[index];
            if (providerMessage.IsDeleted == true ||
                string.IsNullOrWhiteSpace(providerMessage.Id) ||
                !seen.Add(providerMessage.Id))
            {
                continue;
            }

            stored.TryGetValue(providerMessage.Id, out var storedMessage);
            if (storedMessage?.ProviderDeletedAt is not null)
            {
                continue;
            }

            var resolved = await media.ResolveAsync(
                db,
                conversation.TenantId!.Value,
                conversation.Id,
                conversation.ProviderConversationId,
                providerMessage,
                storedMessage?.Text,
                storedMessage?.Transcript,
                cache,
                "history",
                cancellationToken);
            if (string.IsNullOrWhiteSpace(resolved.Text) && resolved.Media.Count == 0)
            {
                continue;
            }

            history.Add(new ChannelConversationMessage(
                providerMessage.Id,
                string.Equals(providerMessage.Direction.Value, "incoming", StringComparison.OrdinalIgnoreCase)
                    ? "customer"
                    : "page",
                resolved.Text,
                InstagramChannelEvidenceReader.ParseTimestamp(
                    providerMessage.CreatedAt ?? providerMessage.SentAt,
                    observedAt.AddMilliseconds(index - target.Index)),
                resolved.Media));
        }

        stored.TryGetValue(targetProviderMessageId, out var storedTarget);
        var current = await media.ResolveAsync(
            db,
            conversation.TenantId!.Value,
            conversation.Id,
            conversation.ProviderConversationId,
            target.Row,
            storedTarget?.Text,
            storedTarget?.Transcript,
            cache,
            "current",
            cancellationToken);
        if (string.IsNullOrWhiteSpace(current.Text) && current.Media.Count == 0)
        {
            return DmFailed(Terminal(commandIdentity, "no_message", revision));
        }

        await db.SaveChangesAsync(cancellationToken);

        var quotedMessageId = AdminInstagramMediaResolver.ReadQuotedMessageId(
            target.Row.Metadata,
            storedTarget?.ReplyToProviderMessageId);
        var referent = !string.IsNullOrWhiteSpace(quotedMessageId)
            ? history.LastOrDefault(item => string.Equals(item.MessageId, quotedMessageId, StringComparison.Ordinal))?.Text
            : null;
        referent ??= history.LastOrDefault(item => !string.IsNullOrWhiteSpace(item.Text))?.Text;

        return new DmPreparation(
            new ChannelConversationRequest(
                conversation.TenantId!.Value,
                bindingId,
                ConversationChannel.DirectMessage,
                conversation.ProviderConversationId,
                customer.ProviderCustomerId,
                target.Row.Id,
                quotedMessageId,
                current.Text,
                referent,
                SourcePostText: null,
                history,
                current.Media,
                SourceMedia: []),
            null);
    }

    private async Task<AdminSendResult> ProcessPublicCommentAsync(
        VitreumAdminDbContext db,
        AdminConversation conversation,
        Guid bindingId,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        CommentPreparation prepared;
        try
        {
            prepared = await PreparePublicCommentAsync(
                db,
                conversation,
                bindingId,
                revision,
                commandIdentity,
                cancellationToken);
        }
        catch (SocialProviderException exception) when (IsAutomationBlocking(exception))
        {
            await BlockAsync(db, conversation, cancellationToken);
            LogCommentBlocked(logger, conversation.Id, exception.Code, null);
            return Terminal(commandIdentity, "blocked", revision);
        }
        catch (InstagramChannelReadException exception)
        {
            LogCommentEvidenceFailed(logger, conversation.Id, exception.Code, null);
            return Terminal(commandIdentity, "failed", revision);
        }

        if (prepared.Terminal is not null)
        {
            return prepared.Terminal;
        }

        var request = prepared.Request!;
        var outcome = await conversations.RunCommentDecisionAsync(
            request,
            cancellationToken);
        if (outcome.ErrorCode is not null || outcome.Decision is null)
        {
            LogCommentDecisionFailed(logger, conversation.Id, outcome.ErrorCode ?? "invalid_decision", null);
            return Terminal(commandIdentity, "failed", revision);
        }

        if (outcome.Decision.Kind == PublicCommentDecisionKinds.NoReply)
        {
            return Terminal(commandIdentity, "no_reply", revision);
        }

        return await DeliverAsync(
            db,
            conversation,
            revision,
            commandIdentity,
            outcome.Decision.Reply,
            "ai-comment",
            new ReplyComment(request.MessageId, outcome.Decision.Reply, conversation.PlatformPostId),
            cancellationToken);
    }

    private async Task<CommentPreparation> PreparePublicCommentAsync(
        VitreumAdminDbContext db,
        AdminConversation conversation,
        Guid bindingId,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        var postId = conversation.PlatformPostId;
        var commentId = conversation.PlatformCommentId;
        if (string.IsNullOrWhiteSpace(postId) || string.IsNullOrWhiteSpace(commentId))
        {
            return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
        }

        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(
            item => item.TenantId == conversation.TenantId && item.Id == conversation.CustomerId,
            cancellationToken);
        if (customer is null || string.IsNullOrWhiteSpace(customer.ProviderCustomerId))
        {
            return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
        }

        var threadRead = await evidence.ReadCommentThreadAsync(
            conversation.TenantId!.Value,
            postId,
            commentId,
            conversation.LastInboundAt ?? conversation.CreatedAt,
            cancellationToken);
        string replyTargetId;
        string? parentId;
        string message;
        string? parentMessage;
        IReadOnlyList<ChannelConversationMessage> history;
        if (threadRead.Thread is { } thread)
        {
            var comment = thread.Current.Comment;
            if (!string.Equals(comment.FromValue?.Id, customer.ProviderCustomerId, StringComparison.Ordinal))
            {
                return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
            }

            if (comment.FromValue?.IsOwner == true || comment.IsHidden == true || comment.CanReply == false)
            {
                return CommentFailed(Terminal(commandIdentity, "skipped", revision));
            }

            replyTargetId = comment.Id;
            parentId = thread.Current.ParentId;
            message = comment.Message.Trim();
            var parent = parentId is not null &&
                         thread.Nodes.TryGetValue(parentId, out var parentNode) &&
                         parentNode.Comment.IsHidden != true
                ? parentNode
                : null;
            parentMessage = parent?.Comment.Message.Trim();
            history = thread.History;
        }
        else if (threadRead.SkipReason == "comment_not_found")
        {
            var activity = await db.SocialActivities.AsNoTracking()
                .Where(item => item.TenantId == conversation.TenantId &&
                               item.AccountBindingId == bindingId &&
                               item.CustomerId == conversation.CustomerId &&
                               item.Kind == SocialActivityKind.Comment &&
                               item.ResourceId == commentId &&
                               item.PlatformPostId == postId)
                .OrderByDescending(item => item.OccurredAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (activity is null || !InstagramChannelEvidenceReader.HasTextContent(activity.Text))
            {
                return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
            }

            replyTargetId = commentId;
            parentId = null;
            message = activity.Text!.Trim();
            parentMessage = null;
            history = [];
        }
        else
        {
            return CommentFailed(Terminal(commandIdentity, "skipped", revision));
        }

        var post = await evidence.ReadSourcePostAsync(
            conversation.TenantId!.Value,
            postId,
            cancellationToken);
        IReadOnlyList<ChannelConversationMedia> sourceMedia = post is null
            ? []
            : await media.ResolvePostMediaAsync(postId, post.MediaItems, cancellationToken);

        return new CommentPreparation(
            new ChannelConversationRequest(
                conversation.TenantId!.Value,
                bindingId,
                ConversationChannel.PublicComment,
                postId,
                customer.ProviderCustomerId,
                replyTargetId,
                parentId,
                message,
                parentMessage,
                SourcePostText: post?.Content?.Trim(),
                history,
                CurrentMedia: [],
                SourceMedia: sourceMedia),
            null);
    }

    private async Task<AdminSendResult> DeliverAsync(
        VitreumAdminDbContext db,
        AdminConversation conversation,
        long revision,
        string commandIdentity,
        string text,
        string source,
        InstagramCommand command,
        CancellationToken cancellationToken)
    {
        await db.Entry(conversation).ReloadAsync(cancellationToken);
        if (conversation.AutomationBlockedAt is not null)
        {
            return Terminal(commandIdentity, "blocked", revision);
        }

        if (conversation.ProviderStandby ||
            !string.Equals(conversation.Ownership, "ai", StringComparison.Ordinal))
        {
            return Terminal(commandIdentity, "human_owned", revision);
        }

        if (conversation.Revision != revision)
        {
            return Terminal(commandIdentity, "stale", revision);
        }

        InstagramWriteResult providerResult;
        try
        {
            providerResult = await instagram.ExecuteAsync(
                conversation.TenantId!.Value,
                commandIdentity,
                command,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SocialProviderException exception)
        {
            if (IsAutomationBlocking(exception))
            {
                await BlockAsync(db, conversation, cancellationToken);
                LogDeliveryBlocked(logger, conversation.Id, exception.Code, null);
                return Terminal(commandIdentity, "blocked", revision);
            }

            LogDeliveryFailed(logger, conversation.Id, exception.Code, null);
            return Terminal(commandIdentity, "failed", revision);
        }
        catch (Exception exception)
        {
            LogDeliveryException(logger, conversation.Id, exception.GetType().Name, exception);
            return Terminal(commandIdentity, "failed", revision);
        }

        var sentAt = DateTimeOffset.UtcNow;
        db.Messages.Add(new AdminMessage(
            Guid.NewGuid(),
            conversation.TenantId!.Value,
            conversation.Id,
            conversation.CustomerId,
            providerResult.ResourceId,
            providerEventId: null,
            commandIdentity,
            revision,
            "outbound",
            "ai",
            text,
            sentAt,
            source));
        conversation.RecordOutbound(sentAt);
        await db.SaveChangesAsync(cancellationToken);

        return new(
            commandIdentity,
            providerResult.State,
            providerResult.ResourceId,
            revision,
            Sent: true);
    }

    private static async Task BlockAsync(
        VitreumAdminDbContext db,
        AdminConversation conversation,
        CancellationToken cancellationToken)
    {
        conversation.SetAutomationBlocked(true, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string CommandIdentity(AdminConversation conversation, long revision) =>
        conversation.Channel == "public_comment"
            ? $"admin.ai.comment:{conversation.Id:N}:r{revision}"
            : $"admin.ai.reply:{conversation.Id:N}:r{revision}";

    private static AdminSendResult Terminal(string commandIdentity, string state, long revision) =>
        new(commandIdentity, state, null, revision, Sent: false);

    private static DmPreparation DmFailed(AdminSendResult result) => new(null, result);

    private static CommentPreparation CommentFailed(AdminSendResult result) => new(null, result);

    private static bool IsAutomationBlocking(SocialProviderException exception)
    {
        if (exception.Code is
            "instagram_connection_required" or
            "reconnect_required" or
            "insufficient_permissions" or
            "provider_credentials_invalid" or
            "platform_beta_restricted" or
            "account_restricted")
        {
            return true;
        }

        var details = exception.Details;
        var evidence = string.Join(
            ' ',
            new[]
            {
                details?.ProviderCode,
                details?.ProviderSubcode,
                details?.ProviderType,
                details?.ProviderMessage
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
        return evidence.Contains("challenge", StringComparison.OrdinalIgnoreCase) ||
               evidence.Contains("checkpoint", StringComparison.OrdinalIgnoreCase) ||
               evidence.Contains("restricted", StringComparison.OrdinalIgnoreCase) ||
               evidence.Contains("permission", StringComparison.OrdinalIgnoreCase) ||
               evidence.Contains("disabled", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record DmPreparation(
        ChannelConversationRequest? Request,
        AdminSendResult? Terminal);

    private sealed record CommentPreparation(
        ChannelConversationRequest? Request,
        AdminSendResult? Terminal);
}
