using System.Globalization;
using System.Text.Json;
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
    IAccountBindingReader bindings,
    ConversationStore conversationStore,
    InstagramChannelEvidenceReader evidence,
    AdminInstagramMediaResolver media,
    ILogger<AdminConversationCoordinator> logger,
    ISocialReadReceiptReconciler? readReceipts = null)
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

    private static readonly Action<ILogger, Guid, string, Exception?> LogReceiptReconcileFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(10, nameof(LogReceiptReconcileFailed)),
            "Instagram read receipt reconciliation failed for binding {BindingId} ({ExceptionType}).");

    public async Task<AdminSendResult> DraftAndSendAsync(
        Guid tenantId,
        Guid conversationId,
        long? expectedRevision = null,
        Guid? sourceTurnId = null,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var root = await conversationStore.GetConversationAsync(tenantId, conversationId, cancellationToken)
                   ?? throw new InvalidOperationException("Conversation was not found.");
        var revision = expectedRevision ?? root.Revision;
        var projections = await conversationStore.ReadProjectedMessagesAsync(
            tenantId,
            conversationId,
            maxSequence: revision,
            postId: null,
            cancellationToken);
        var source = sourceTurnId is Guid requested
            ? projections.SingleOrDefault(item => item.Id == requested)
            : projections
                .Where(item =>
                    item.Actor == ConversationActors.Customer &&
                    item.ContentState != ConversationContentStates.Deleted)
                .OrderBy(item => item.OccurredAt ?? item.RecordedAt)
                .ThenBy(item => item.Sequence)
                .LastOrDefault();
        var commandIdentity = CommandIdentity(root, source?.Id ?? sourceTurnId ?? Guid.Empty);

        var reservedReplay = await conversationStore.FindDeliveryAsync(
            tenantId,
            conversationId,
            commandIdentity,
            cancellationToken);
        if (reservedReplay is not null)
        {
            return await ResumeDeliveryAsync(reservedReplay, cancellationToken);
        }

        if (root.Revision != revision)
        {
            return Terminal(commandIdentity, "stale", revision);
        }

        if (root.AutomationBlockedAt is not null)
        {
            return Terminal(commandIdentity, "blocked", revision);
        }

        var binding = await ResolveBindingAsync(root, cancellationToken);
        if (binding is null)
        {
            return Terminal(commandIdentity, "identity_unresolved", revision);
        }

        if (root.ProviderStandby ||
            !string.Equals(root.AutomationMode, ConversationAutomationModes.Ai, StringComparison.Ordinal))
        {
            return Terminal(commandIdentity, "human_owned", revision);
        }

        if (source is null ||
            source.Actor != ConversationActors.Customer ||
            source.ContentState == ConversationContentStates.Deleted)
        {
            return Terminal(commandIdentity, "no_message", revision);
        }

        return root.InteractionType switch
        {
            ConversationInteractionTypes.Dm => await ProcessDirectMessageAsync(
                root,
                binding,
                projections,
                source,
                revision,
                commandIdentity,
                cancellationToken),
            ConversationInteractionTypes.Comment => await ProcessPublicCommentAsync(
                root,
                binding,
                projections,
                source,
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
        var root = await conversationStore.GetConversationAsync(tenantId, conversationId, cancellationToken)
                   ?? throw new InvalidOperationException("Conversation was not found.");
        var commandIdentity = $"admin.human.reply:{root.Id:N}:{requestId.Trim()}";
        var replay = await conversationStore.FindDeliveryAsync(
            tenantId,
            conversationId,
            commandIdentity,
            cancellationToken);
        if (replay is not null)
        {
            return await ResumeDeliveryAsync(replay, cancellationToken);
        }

        var binding = await ResolveBindingAsync(root, cancellationToken)
                      ?? throw new InvalidOperationException("A connected verified account binding is required.");
        var projections = await conversationStore.ReadProjectedMessagesAsync(
            tenantId,
            conversationId,
            cancellationToken: cancellationToken);
        var source = projections.LastOrDefault(item =>
            item.Actor == ConversationActors.Customer &&
            item.ContentState != ConversationContentStates.Deleted);
        if (string.Equals(root.InteractionType, ConversationInteractionTypes.Dm, StringComparison.Ordinal))
        {
            var providerConversationId = projections
                .Where(item => !string.IsNullOrWhiteSpace(item.ProviderThreadId))
                .OrderByDescending(item => item.Sequence)
                .Select(item => item.ProviderThreadId)
                .FirstOrDefault()
                ?? throw new InvalidOperationException("A provider conversation id is required for human send.");

            await conversationStore.SetAutomationModeAsync(
                tenantId,
                conversationId,
                ConversationAutomationModes.Human,
                resumePending: false,
                cancellationToken);
            return await DeliverAsync(
                root,
                binding,
                expectedRevision: null,
                commandIdentity,
                text,
                ConversationActors.Human,
                part => new SendMessage(providerConversationId, part),
                providerThreadId: providerConversationId,
                postId: null,
                parentProviderMessageId: null,
                replyToMessageId: null,
                maximumCharacters: InstagramNativeLimits.DirectMessageCharacters,
                cancellationToken);
        }

        if (string.Equals(root.InteractionType, ConversationInteractionTypes.Comment, StringComparison.Ordinal))
        {
            if (source is null ||
                string.IsNullOrWhiteSpace(source.ProviderMessageId) ||
                string.IsNullOrWhiteSpace(source.PostId))
            {
                throw new InvalidOperationException("A provider comment and post id are required for human reply.");
            }

            await conversationStore.SetAutomationModeAsync(
                tenantId,
                conversationId,
                ConversationAutomationModes.Human,
                resumePending: false,
                cancellationToken);
            return await DeliverAsync(
                root,
                binding,
                expectedRevision: null,
                commandIdentity,
                text,
                ConversationActors.Human,
                part => new ReplyComment(source.ProviderMessageId, part, source.PostId),
                providerThreadId: null,
                postId: source.PostId,
                parentProviderMessageId: source.ProviderMessageId,
                replyToMessageId: source.Id,
                maximumCharacters: InstagramNativeLimits.CommentCharacters,
                cancellationToken);
        }

        throw new InvalidOperationException("Human send is only supported for DM and comment conversations.");
    }

    public Task SetAiOwnershipAsync(
        Guid tenantId,
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        conversationStore.SetAutomationModeAsync(
            tenantId,
            conversationId,
            ConversationAutomationModes.Ai,
            resumePending: true,
            cancellationToken);

    private async Task<AdminSendResult> ProcessDirectMessageAsync(
        Conversation root,
        VitreumAccountBinding binding,
        IReadOnlyList<ConversationMessageProjection> projections,
        ConversationMessageProjection source,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        DmPreparation prepared;
        try
        {
            prepared = await PrepareDirectMessageAsync(
                root,
                binding,
                projections,
                source,
                revision,
                commandIdentity,
                cancellationToken);
        }
        catch (SocialProviderException exception) when (IsAutomationBlocking(exception))
        {
            await BlockAsync(root, binding, cancellationToken);
            LogDmBlocked(logger, root.Id, exception.Code, null);
            return Terminal(commandIdentity, "blocked", revision);
        }
        catch (InstagramChannelReadException exception)
        {
            LogDmEvidenceFailed(logger, root.Id, exception.Code, null);
            return Terminal(commandIdentity, "failed", revision);
        }

        if (prepared.Terminal is not null)
        {
            return prepared.Terminal;
        }

        var draft = await conversations.RunDmDraftAsync(prepared.Request!, cancellationToken);
        if (draft.HandoffReason is not null)
        {
            await conversationStore.RecordHandoffAsync(
                root.TenantId!.Value,
                root.Id,
                source.Id,
                draft.HandoffReason,
                cancellationToken);
        }

        if (draft.ErrorCode is not null || string.IsNullOrWhiteSpace(draft.Text))
        {
            LogDmDraftFailed(logger, root.Id, draft.ErrorCode ?? "empty_draft", null);
            return Terminal(
                commandIdentity,
                draft.HandoffReason is not null && draft.ErrorCode == "business.no_reply"
                    ? "no_reply"
                    : "failed",
                revision);
        }

        var request = prepared.Request!;
        return await DeliverAsync(
            root,
            binding,
            revision,
            commandIdentity,
            draft.Text,
            ConversationActors.Assistant,
            part => new SendMessage(request.ConversationId, part),
            request.ConversationId,
            postId: null,
            parentProviderMessageId: null,
            replyToMessageId: source.Id,
            maximumCharacters: InstagramNativeLimits.DirectMessageCharacters,
            cancellationToken);
    }

    private async Task<DmPreparation> PrepareDirectMessageAsync(
        Conversation root,
        VitreumAccountBinding binding,
        IReadOnlyList<ConversationMessageProjection> projections,
        ConversationMessageProjection source,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        var providerConversationId = source.ProviderThreadId
            ?? projections.Where(item => item.Sequence <= source.Sequence)
                .OrderByDescending(item => item.Sequence)
                .Select(item => item.ProviderThreadId)
                .FirstOrDefault(item => !string.IsNullOrWhiteSpace(item));
        if (string.IsNullOrWhiteSpace(providerConversationId) ||
            string.IsNullOrWhiteSpace(source.ProviderMessageId))
        {
            return DmFailed(Terminal(commandIdentity, "no_message", revision));
        }

        var providerMessages = await evidence.ReadMessagesAsync(
            root.TenantId!.Value,
            binding.Id,
            binding.AuthorizationGeneration,
            providerConversationId,
            cancellationToken);
        var providerById = providerMessages
            .Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .GroupBy(item => item.Id!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        if (!providerById.TryGetValue(source.ProviderMessageId, out var targetMatches) ||
            targetMatches.Length != 1)
        {
            return DmFailed(Terminal(commandIdentity, "no_message", revision));
        }

        var targetProvider = targetMatches[0];
        if (!string.Equals(
                targetProvider.Direction.Value,
                "incoming",
                StringComparison.OrdinalIgnoreCase))
        {
            return DmFailed(Terminal(commandIdentity, "skipped", revision));
        }

        var counterpartyId = root.CounterpartyNativeId;
        if (string.IsNullOrWhiteSpace(counterpartyId) ||
            !string.Equals(targetProvider.SenderId, counterpartyId, StringComparison.Ordinal) ||
            source.AuthorNativeId is not null &&
            !string.Equals(source.AuthorNativeId, counterpartyId, StringComparison.Ordinal))
        {
            return DmFailed(Terminal(commandIdentity, "identity_unresolved", revision));
        }

        var observedAt = root.LastInboundAt ?? source.OccurredAt ?? source.RecordedAt;
        var history = new List<ChannelConversationMessage>();
        var privateHistory = new List<ChannelConversationMessage>();
        foreach (var projection in projections.Where(item =>
                     item.Sequence < source.Sequence &&
                     item.ContentState != ConversationContentStates.Deleted &&
                     item.Visibility != ConversationVisibilities.Hidden &&
                     item.Actor is ConversationActors.Customer or ConversationActors.Page
                         or ConversationActors.Assistant or ConversationActors.Human))
        {
            var resolved = await ResolveProjectionAsync(
                root,
                providerConversationId,
                projection,
                providerById,
                "history",
                cancellationToken);
            if (string.IsNullOrWhiteSpace(resolved.Text) && resolved.Media.Count == 0)
            {
                continue;
            }

            privateHistory.Add(new ChannelConversationMessage(
                projection.ProviderMessageId ?? projection.Id.ToString("N"),
                ProjectionSpeaker(projection.Actor),
                resolved.Text,
                projection.OccurredAt ?? projection.RecordedAt,
                resolved.Media));
        }

        var knownProviderMessageIds = projections
            .Where(item => !string.IsNullOrWhiteSpace(item.ProviderMessageId))
            .Select(item => item.ProviderMessageId!)
            .ToHashSet(StringComparer.Ordinal);
        var targetIndex = -1;
        for (var index = 0; index < providerMessages.Count; index++)
        {
            if (string.Equals(providerMessages[index].Id, source.ProviderMessageId, StringComparison.Ordinal))
            {
                targetIndex = index;
                break;
            }
        }
        if (targetIndex > 0)
        {
            for (var index = 0; index < targetIndex; index++)
            {
                var providerMessage = providerMessages[index];
                if (string.IsNullOrWhiteSpace(providerMessage.Id) ||
                    knownProviderMessageIds.Contains(providerMessage.Id) ||
                    providerMessage.IsDeleted == true)
                {
                    continue;
                }

                var resolved = await media.ResolveAsync(
                    root.TenantId!.Value,
                    providerConversationId,
                    providerMessage,
                    storedText: null,
                    storedTranscript: null,
                    storedMedia: [],
                    labelPrefix: "history",
                    cancellationToken: cancellationToken);
                if (string.IsNullOrWhiteSpace(resolved.Text) && resolved.Media.Count == 0)
                {
                    continue;
                }

                var incoming = string.Equals(
                    providerMessage.Direction.Value,
                    "incoming",
                    StringComparison.OrdinalIgnoreCase);
                await conversationStore.AppendNativeMessageAsync(
                    new ConversationAppendRequest(
                        root.TenantId!.Value,
                        root.OwnerUserId,
                        binding.Id,
                        binding.AuthorizationGeneration,
                        binding.Platform,
                        root.CounterpartyNamespace,
                        root.CounterpartyNativeId,
                        ConversationInteractionTypes.Dm,
                        Guid.NewGuid(),
                        $"provider-message:{providerMessage.Id}",
                        incoming ? ConversationActors.Customer : ConversationActors.Page,
                        root.CounterpartyNamespace,
                        string.IsNullOrWhiteSpace(providerMessage.SenderId)
                            ? root.CounterpartyNativeId
                            : providerMessage.SenderId.Trim(),
                        providerMessage.ContentNotRetained == true
                            ? string.Empty
                            : providerMessage.Message?.Trim() ?? string.Empty,
                        resolved.Transcript,
                        ParseProviderTimestamp(providerMessage, observedAt.AddMilliseconds(index - targetIndex)),
                        DateTimeOffset.UtcNow,
                        providerConversationId,
                        providerMessage.Id,
                        PostId: null,
                        ParentProviderMessageId: AdminInstagramMediaResolver.ReadQuotedMessageId(
                            providerMessage.Metadata,
                            null),
                        ReplyToMessageId: null,
                        ContentState: ConversationContentStates.Observed,
                        Visibility: ConversationVisibilities.Visible,
                        SourceUpdatedAt: null,
                        ResultReferences: null,
                        Media: resolved.Writes,
                        ScheduleWork: false,
                        CompareMedia: false),
                    cancellationToken,
                    advanceRevision: false);
                knownProviderMessageIds.Add(providerMessage.Id);
                privateHistory.Add(new ChannelConversationMessage(
                    providerMessage.Id,
                    incoming ? "customer" : "page",
                    resolved.Text,
                    ParseProviderTimestamp(providerMessage, observedAt.AddMilliseconds(index - targetIndex)),
                    resolved.Media));
            }
        }

        history.AddRange(privateHistory
            .OrderBy(item => item.OccurredAt)
            .ThenBy(item => item.MessageId, StringComparer.Ordinal));

        var publicMessages = await conversationStore.ReadCounterpartyPublicMessagesAsync(
            root.TenantId!.Value,
            root.OwnerUserId,
            binding.Id,
            binding.AuthorizationGeneration,
            root.Platform,
            root.CounterpartyNamespace,
            root.CounterpartyNativeId,
            cancellationToken);
        foreach (var projection in publicMessages.Where(item =>
                     item.ContentState != ConversationContentStates.Deleted &&
                     item.Visibility != ConversationVisibilities.Hidden &&
                     item.Actor is ConversationActors.Customer or ConversationActors.Page
                         or ConversationActors.Assistant or ConversationActors.Human))
        {
            var publicMedia = ToChannelMedia(projection.Media, "public");
            var publicText = AdminInstagramMediaResolver.AppendTranscript(
                projection.Text,
                projection.Transcript);
            if (string.IsNullOrWhiteSpace(publicText) && publicMedia.Length == 0)
            {
                continue;
            }

            history.Add(new ChannelConversationMessage(
                "public:" + (projection.ProviderMessageId ?? projection.Id.ToString("N")),
                ProjectionSpeaker(projection.Actor),
                publicText,
                projection.OccurredAt ?? projection.RecordedAt,
                publicMedia));
        }

        var postIds = publicMessages
            .Where(item => !string.IsNullOrWhiteSpace(item.PostId))
            .Select(item => item.PostId!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        foreach (var postId in postIds)
        {
            var observed = await evidence.ReadCachedSourcePostAsync(
                root.TenantId!.Value,
                binding.Id,
                binding.AuthorizationGeneration,
                root.OwnerUserId,
                root.Platform,
                postId,
                cancellationToken);
            if (observed is null || string.IsNullOrWhiteSpace(observed.Content))
            {
                continue;
            }

            var postObservedAt = observed.ObservedAt ?? publicMessages
                .Where(item => string.Equals(item.PostId, postId, StringComparison.Ordinal))
                .Select(item => (DateTimeOffset?)(item.OccurredAt ?? item.RecordedAt))
                .Min() ?? DateTimeOffset.UtcNow;
            history.Add(new ChannelConversationMessage(
                "post:" + postId,
                "context",
                observed.Content.Trim(),
                postObservedAt,
                []));
        }

        history = history
            .OrderBy(item => item.OccurredAt)
            .ThenBy(item => item.MessageId, StringComparer.Ordinal)
            .ToList();

        var current = await ResolveProjectionAsync(
            root,
            providerConversationId,
            source,
            providerById,
            "current",
            cancellationToken);
        if (string.IsNullOrWhiteSpace(current.Text) && current.Media.Count == 0)
        {
            return DmFailed(Terminal(commandIdentity, "no_message", revision));
        }

        var quotedMessageId = AdminInstagramMediaResolver.ReadQuotedMessageId(
            targetProvider.Metadata,
            source.ParentProviderMessageId);
        var referent = !string.IsNullOrWhiteSpace(quotedMessageId)
            ? history.LastOrDefault(item =>
                string.Equals(item.MessageId, quotedMessageId, StringComparison.Ordinal))?.Text
            : null;
        referent ??= history.LastOrDefault(item => !string.IsNullOrWhiteSpace(item.Text))?.Text;

        return new DmPreparation(
            new ChannelConversationRequest(
                root.TenantId!.Value,
                root.OwnerUserId,
                binding.Id,
                ConversationChannel.DirectMessage,
                providerConversationId,
                root.CounterpartyNativeId,
                source.ProviderMessageId,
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
        Conversation root,
        VitreumAccountBinding binding,
        IReadOnlyList<ConversationMessageProjection> projections,
        ConversationMessageProjection source,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        CommentPreparation prepared;
        try
        {
            prepared = await PreparePublicCommentAsync(
                root,
                binding,
                projections,
                source,
                revision,
                commandIdentity,
                cancellationToken);
        }
        catch (SocialProviderException exception) when (IsAutomationBlocking(exception))
        {
            await BlockAsync(root, binding, cancellationToken);
            LogCommentBlocked(logger, root.Id, exception.Code, null);
            return Terminal(commandIdentity, "blocked", revision);
        }
        catch (InstagramChannelReadException exception)
        {
            LogCommentEvidenceFailed(logger, root.Id, exception.Code, null);
            return Terminal(commandIdentity, "failed", revision);
        }

        if (prepared.Terminal is not null)
        {
            return prepared.Terminal;
        }

        var request = prepared.Request!;
        var outcome = await conversations.RunCommentDecisionAsync(request, cancellationToken);
        if (outcome.HandoffReason is not null)
        {
            await conversationStore.RecordHandoffAsync(
                root.TenantId!.Value,
                root.Id,
                source.Id,
                outcome.HandoffReason,
                cancellationToken);
        }

        if (outcome.ErrorCode is not null ||
            (!outcome.NoReply && string.IsNullOrWhiteSpace(outcome.Text)))
        {
            LogCommentDecisionFailed(logger, root.Id, outcome.ErrorCode ?? "invalid_decision", null);
            return Terminal(commandIdentity, "failed", revision);
        }

        if (outcome.NoReply)
        {
            return Terminal(commandIdentity, "no_reply", revision);
        }

        return await DeliverAsync(
            root,
            binding,
            revision,
            commandIdentity,
            outcome.Text!,
            ConversationActors.Assistant,
            part => new ReplyComment(request.MessageId, part, request.ConversationId),
            providerThreadId: null,
            postId: request.ConversationId,
            parentProviderMessageId: request.MessageId,
            replyToMessageId: source.Id,
            maximumCharacters: InstagramNativeLimits.CommentCharacters,
            cancellationToken);
    }

    private async Task<CommentPreparation> PreparePublicCommentAsync(
        Conversation root,
        VitreumAccountBinding binding,
        IReadOnlyList<ConversationMessageProjection> projections,
        ConversationMessageProjection source,
        long revision,
        string commandIdentity,
        CancellationToken cancellationToken)
    {
        var postId = source.PostId;
        var commentId = source.ProviderMessageId;
        if (string.IsNullOrWhiteSpace(postId) || string.IsNullOrWhiteSpace(commentId))
        {
            return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
        }

        var threadRead = await evidence.ReadCommentThreadAsync(
            root.TenantId!.Value,
            binding.Id,
            binding.AuthorizationGeneration,
            postId,
            commentId,
            root.LastInboundAt ?? source.OccurredAt ?? source.RecordedAt,
            cancellationToken);
        string replyTargetId;
        string? parentId;
        string message;
        string? parentMessage;
        if (threadRead.Thread is { } thread)
        {
            var comment = thread.Current.Comment;
            if (!string.Equals(comment.FromValue?.Id, root.CounterpartyNativeId, StringComparison.Ordinal) ||
                source.AuthorNativeId is not null &&
                !string.Equals(source.AuthorNativeId, root.CounterpartyNativeId, StringComparison.Ordinal))
            {
                return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
            }

            if (comment.FromValue?.IsOwner == true || comment.IsHidden == true || comment.CanReply == false)
            {
                return CommentFailed(Terminal(commandIdentity, "skipped", revision));
            }

            replyTargetId = comment.Id;
            parentId = thread.Current.ParentId;
            message = string.IsNullOrWhiteSpace(source.Text)
                ? comment.Message.Trim()
                : source.Text;
            var parent = parentId is not null &&
                         thread.Nodes.TryGetValue(parentId, out var parentNode) &&
                         parentNode.Comment.IsHidden != true
                ? parentNode
                : null;
            parentMessage = parent?.Comment.Message.Trim();
        }
        else if (threadRead.SkipReason == "comment_not_found")
        {
            replyTargetId = commentId;
            parentId = source.ParentProviderMessageId;
            message = source.Text;
            parentMessage = null;
        }
        else
        {
            return CommentFailed(Terminal(commandIdentity, "skipped", revision));
        }

        if (string.IsNullOrWhiteSpace(message) && source.Media.Count == 0)
        {
            var db = await contexts.GetDbContextAsync();
            var activity = await db.SocialActivities.AsNoTracking()
                .Where(item => item.TenantId == root.TenantId &&
                               item.AccountBindingId == binding.Id &&
                               item.Kind == SocialActivityKind.Comment &&
                               item.ResourceId == commentId &&
                               item.PlatformPostId == postId)
                .OrderByDescending(item => item.OccurredAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (activity is null || !InstagramChannelEvidenceReader.HasTextContent(activity.Text))
            {
                return CommentFailed(Terminal(commandIdentity, "identity_unresolved", revision));
            }

            message = activity.Text!.Trim();
        }

        var postScope = await conversationStore.ReadProjectedMessagesAsync(
            root.TenantId!.Value,
            root.Id,
            maxSequence: source.Sequence,
            postId,
            cancellationToken);
        var e05History = postScope
            .Where(item =>
                item.Sequence < source.Sequence &&
                item.ContentState != ConversationContentStates.Deleted &&
                item.Visibility != ConversationVisibilities.Hidden &&
                item.Actor is ConversationActors.Customer or ConversationActors.Page
                    or ConversationActors.Assistant or ConversationActors.Human)
            .Select(item => new ChannelConversationMessage(
                item.ProviderMessageId ?? item.Id.ToString("N"),
                ProjectionSpeaker(item.Actor),
                AdminInstagramMediaResolver.AppendTranscript(item.Text, item.Transcript),
                item.OccurredAt ?? item.RecordedAt,
                ToChannelMedia(item.Media, "history")))
            .Where(item => !string.IsNullOrWhiteSpace(item.Text) || item.Media.Count > 0)
            .ToArray();
        var knownHistoryIds = e05History.Select(item => item.MessageId).ToHashSet(StringComparer.Ordinal);
        var threadHistory = (threadRead.Thread?.History ?? [])
            .Where(item =>
                string.Equals(item.Speaker, "page", StringComparison.Ordinal) ||
                string.Equals(item.AuthorId, root.CounterpartyNativeId, StringComparison.Ordinal))
            .Where(item => knownHistoryIds.Add(item.MessageId))
            .ToArray();
        var history = e05History
            .Concat(threadHistory)
            .OrderBy(item => item.OccurredAt)
            .ThenBy(item => item.MessageId, StringComparer.Ordinal)
            .ToArray();

        var post = await evidence.ReadSourcePostAsync(
            root.TenantId!.Value,
            binding.Id,
            binding.AuthorizationGeneration,
            root.OwnerUserId,
            root.Platform,
            postId,
            forceRefresh: false,
            cancellationToken);
        IReadOnlyList<ChannelConversationMedia> sourceMedia = post is null
            ? []
            : await media.ResolvePostMediaAsync(postId, post.MediaItems, cancellationToken);

        return new CommentPreparation(
            new ChannelConversationRequest(
                root.TenantId!.Value,
                root.OwnerUserId,
                binding.Id,
                ConversationChannel.PublicComment,
                postId,
                root.CounterpartyNativeId,
                replyTargetId,
                parentId,
                message,
                parentMessage,
                SourcePostText: post?.Content?.Trim(),
                history,
                CurrentMedia: ToChannelMedia(source.Media, "current"),
                SourceMedia: sourceMedia,
                SourcePostObservedAt: post?.ObservedAt),
            null);
    }

    private async Task<AdminSendResult> DeliverAsync(
        Conversation root,
        VitreumAccountBinding binding,
        long? expectedRevision,
        string commandIdentity,
        string text,
        string actor,
        Func<string, InstagramCommand> commandFactory,
        string? providerThreadId,
        string? postId,
        string? parentProviderMessageId,
        Guid? replyToMessageId,
        int maximumCharacters,
        CancellationToken cancellationToken)
    {
        var tenantId = root.TenantId!.Value;
        var fresh = await conversationStore.GetConversationAsync(tenantId, root.Id, cancellationToken);
        if (fresh is null)
        {
            return Terminal(commandIdentity, "stale", expectedRevision ?? root.Revision);
        }

        var isAssistant = string.Equals(actor, ConversationActors.Assistant, StringComparison.Ordinal);
        var handoffTriggerReply = isAssistant && IsHandoffTriggerReply(fresh, replyToMessageId);
        if (isAssistant && fresh.AutomationBlockedAt is not null)
        {
            return Terminal(commandIdentity, "blocked", expectedRevision ?? fresh.Revision);
        }

        if (isAssistant &&
            (fresh.ProviderStandby ||
             (!handoffTriggerReply &&
              !string.Equals(fresh.AutomationMode, ConversationAutomationModes.Ai, StringComparison.Ordinal))))
        {
            return Terminal(commandIdentity, "human_owned", expectedRevision ?? fresh.Revision);
        }

        if (expectedRevision is long revision && fresh.Revision != revision)
        {
            return Terminal(commandIdentity, "stale", revision);
        }

        var currentBinding = await ResolveBindingAsync(fresh, cancellationToken);
        if (currentBinding is null)
        {
            return Terminal(commandIdentity, "identity_unresolved", fresh.Revision);
        }

        var parts = InstagramNativeLimits.SplitText(text, maximumCharacters);
        var intents = parts
            .Select((part, index) => new SocialOutboundIntent(
                parts.Count == 1 ? commandIdentity : $"{commandIdentity}:part:{index}",
                commandFactory(part)))
            .ToArray();

        ConversationDeliveryReservation reserved;
        try
        {
            reserved = await conversationStore.ReserveDeliveryAsync(
                tenantId,
                new ConversationDeliveryRequest(
                    fresh.Id,
                    currentBinding.Id,
                    currentBinding.AuthorizationGeneration,
                    currentBinding.ProviderAccountId,
                    Guid.NewGuid(),
                    commandIdentity,
                    actor,
                    AdminSocialInboundConsumer.CounterpartyNamespace(currentBinding),
                    currentBinding.VerifiedNativeAccountId,
                    text,
                    providerThreadId,
                    postId,
                    parentProviderMessageId,
                    replyToMessageId,
                    expectedRevision,
                    intents),
                cancellationToken);
        }
        catch (SocialProviderException exception) when (exception.Code == "instagram_binding_stale")
        {
            return Terminal(commandIdentity, "identity_unresolved", fresh.Revision);
        }
        catch (SocialProviderException exception) when (exception.Code == "command_intent_conflict")
        {
            return Terminal(commandIdentity, "conflict", fresh.Revision);
        }

        if (reserved.Stale || reserved.Message is null)
        {
            return Terminal(commandIdentity, "stale", reserved.Conversation.Revision);
        }

        var reservedMessage = reserved.Message;
        return await DispatchReservedAsync(
            reserved.Conversation,
            currentBinding,
            reservedMessage,
            reserved.Parts,
            cancellationToken);
    }

    private async Task<AdminSendResult> ResumeDeliveryAsync(
        ConversationDeliveryReservation replay,
        CancellationToken cancellationToken)
    {
        var root = replay.Conversation;
        if (replay.Message is null)
        {
            return Terminal(root.Id.ToString("N"), "stale", root.Revision);
        }

        var message = replay.Message;
        if (replay.Parts.Count == 0)
        {
            return new(
                message.SourceIdentity,
                "already_sent",
                message.ProviderMessageId,
                root.Revision,
                Sent: true);
        }

        var allDelivered = replay.Parts.All(part => ConversationDeliveryStates.IsDelivered(part.Reservation.State));
        var synced = replay.Parts.All(part =>
            part.Reservation.State == "pending" ||
            string.Equals(
                ConversationDeliveryReferences.ReadPartState(message.ResultReferences, part.PartIndex),
                part.Reservation.State,
                StringComparison.Ordinal));
        if (allDelivered && synced)
        {
            return new(
                message.SourceIdentity,
                "already_sent",
                message.ProviderMessageId,
                root.Revision,
                Sent: true);
        }

        var isAssistant = string.Equals(message.Actor, ConversationActors.Assistant, StringComparison.Ordinal);
        var handoffTriggerReply = isAssistant && IsHandoffTriggerReply(root, message.ReplyToMessageId);
        if (isAssistant && root.AutomationBlockedAt is not null)
        {
            return Terminal(message.SourceIdentity, "blocked", root.Revision);
        }

        if (isAssistant &&
            (root.ProviderStandby ||
             (!handoffTriggerReply &&
              !string.Equals(root.AutomationMode, ConversationAutomationModes.Ai, StringComparison.Ordinal))))
        {
            return Terminal(message.SourceIdentity, "human_owned", root.Revision);
        }

        var binding = await ResolveBindingAsync(root, cancellationToken);
        if (binding is null)
        {
            return Terminal(message.SourceIdentity, "identity_unresolved", root.Revision);
        }

        return await DispatchReservedAsync(root, binding, message, replay.Parts, cancellationToken);
    }

    private async Task<AdminSendResult> DispatchReservedAsync(
        Conversation root,
        VitreumAccountBinding binding,
        ConversationMessage message,
        IReadOnlyList<ConversationDeliveryPart> parts,
        CancellationToken cancellationToken)
    {
        var tenantId = root.TenantId!.Value;
        var stopDispatch = false;
        var delivered = false;
        foreach (var part in parts.OrderBy(item => item.PartIndex))
        {
            var reservation = part.Reservation;
            InstagramWriteResult result;
            if (reservation.State == "ambiguous")
            {
                try
                {
                    result = await instagram.ResolveBoundCommandAsync(
                        tenantId,
                        binding.Id,
                        binding.AuthorizationGeneration,
                        reservation.CommandIdentity,
                        reservation.ResourceId ?? string.Empty,
                        cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    result = StoredWriteResult(reservation);
                }
            }
            else if (reservation.State != "pending" || reservation.ResultJson is not null)
            {
                result = StoredWriteResult(reservation);
            }
            else if (stopDispatch)
            {
                break;
            }
            else
            {
                InstagramCommand command;
                try
                {
                    command = InstagramCommandCodec.Deserialize(reservation.Operation, reservation.AuthorizedCommand);
                }
                catch (Exception exception) when (exception is JsonException or NotSupportedException)
                {
                    LogDeliveryException(logger, root.Id, exception.GetType().Name, exception);
                    return Terminal(message.SourceIdentity, "failed", root.Revision);
                }

                try
                {
                    result = await instagram.ExecuteBoundAsync(
                        tenantId,
                        binding.Id,
                        binding.AuthorizationGeneration,
                        reservation.CommandIdentity,
                        command,
                        cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (SocialProviderException exception) when (exception.Code == "instagram_binding_stale")
                {
                    return Terminal(message.SourceIdentity, "identity_unresolved", root.Revision);
                }
                catch (SocialProviderException exception) when (exception.Code == "command_intent_conflict")
                {
                    return Terminal(message.SourceIdentity, "conflict", root.Revision);
                }
                catch (SocialProviderException exception)
                {
                    if (IsAutomationBlocking(exception))
                    {
                        await BlockAsync(root, binding, cancellationToken);
                        LogDeliveryBlocked(logger, root.Id, exception.Code, null);
                        await ReloadAndSyncAsync(tenantId, root.Id, message.SourceIdentity, cancellationToken);
                        return Terminal(message.SourceIdentity, "blocked", root.Revision);
                    }

                    LogDeliveryFailed(logger, root.Id, exception.Code, null);
                    return await ReloadAndSyncAsync(tenantId, root.Id, message.SourceIdentity, cancellationToken);
                }
                catch (Exception exception)
                {
                    LogDeliveryException(logger, root.Id, exception.GetType().Name, exception);
                    return await ReloadAndSyncAsync(tenantId, root.Id, message.SourceIdentity, cancellationToken);
                }
            }

            var currentState = ConversationDeliveryReferences.ReadPartState(
                message.ResultReferences,
                part.PartIndex);
            if (!string.Equals(currentState, result.State, StringComparison.Ordinal))
            {
                await conversationStore.ApplyDeliveryPartResultAsync(
                    tenantId,
                    root.Id,
                    message.Id,
                    part.PartIndex,
                    reservation,
                    result,
                    reservation.ResultJson is not null || reservation.State != "pending"
                        ? reservation.UpdatedAt
                        : DateTimeOffset.UtcNow,
                    cancellationToken);
            }

            if (ConversationDeliveryStates.IsDelivered(result.State))
            {
                delivered = true;
            }
            else
            {
                stopDispatch = true;
            }
        }

        if (delivered)
        {
            await TryReconcileReceiptsAsync(tenantId, binding.Id, cancellationToken);
        }

        return await ReloadAndSyncAsync(tenantId, root.Id, message.SourceIdentity, cancellationToken);
    }

    private async Task<AdminSendResult> ReloadAndSyncAsync(
        Guid tenantId,
        Guid conversationId,
        string sourceIdentity,
        CancellationToken cancellationToken)
    {
        var replay = await conversationStore.FindDeliveryAsync(
            tenantId,
            conversationId,
            sourceIdentity,
            cancellationToken);
        if (replay is null || replay.Message is null)
        {
            return Terminal(sourceIdentity, "failed", 0);
        }

        var message = replay.Message;

        foreach (var part in replay.Parts.OrderBy(item => item.PartIndex))
        {
            var reservation = part.Reservation;
            if (reservation.State == "pending" && reservation.ResultJson is null)
            {
                continue;
            }

            var current = ConversationDeliveryReferences.ReadPartState(
                message.ResultReferences,
                part.PartIndex);
            if (string.Equals(current, reservation.State, StringComparison.Ordinal))
            {
                continue;
            }

            await conversationStore.ApplyDeliveryPartResultAsync(
                tenantId,
                replay.Conversation.Id,
                message.Id,
                part.PartIndex,
                reservation,
                StoredWriteResult(reservation),
                reservation.UpdatedAt,
                cancellationToken);
        }

        return AggregateDelivery(replay);
    }

    private static AdminSendResult AggregateDelivery(ConversationDeliveryReservation replay)
    {
        var conversation = replay.Conversation;
        var message = replay.Message!;
        var parts = replay.Parts.OrderBy(item => item.PartIndex).ToArray();
        if (parts.Length == 0)
        {
            return new(message.SourceIdentity, "already_sent", message.ProviderMessageId, conversation.Revision, Sent: true);
        }

        var delivered = parts
            .Where(item => ConversationDeliveryStates.IsDelivered(item.Reservation.State))
            .ToArray();
        if (delivered.Length == parts.Length)
        {
            var state = delivered
                            .Select(item => item.Reservation.State)
                            .Distinct(StringComparer.Ordinal)
                            .Count() == 1
                ? delivered[0].Reservation.State
                : "succeeded";
            return new(message.SourceIdentity, state, message.ProviderMessageId, conversation.Revision, Sent: true);
        }

        if (delivered.Length > 0)
        {
            return new(message.SourceIdentity, "partial", message.ProviderMessageId, conversation.Revision, Sent: false);
        }

        var stateName = parts.Any(item => item.Reservation.State == "ambiguous")
            ? "ambiguous"
            : parts.Any(item => item.Reservation.State == "failed")
                ? "failed"
                : "pending";
        return new(message.SourceIdentity, stateName, message.ProviderMessageId, conversation.Revision, Sent: false);
    }

    private static InstagramWriteResult StoredWriteResult(SocialOutboundReservation reservation) =>
        !string.IsNullOrWhiteSpace(reservation.ResultJson) &&
        JsonSerializer.Deserialize<InstagramWriteResult>(reservation.ResultJson!) is { } stored
            ? stored
            : new InstagramWriteResult(reservation.ResourceId, reservation.State, RequestId: reservation.ProviderRequestId);

    private async Task TryReconcileReceiptsAsync(
        Guid tenantId,
        Guid bindingId,
        CancellationToken cancellationToken)
    {
        if (readReceipts is null)
        {
            return;
        }

        try
        {
            await readReceipts.ReconcileAwaitingAsync(tenantId, bindingId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogReceiptReconcileFailed(logger, bindingId, exception.GetType().Name, exception);
        }
    }

    private async Task<ResolvedMessageContent> ResolveProjectionAsync(
        Conversation root,
        string providerConversationId,
        ConversationMessageProjection projection,
        Dictionary<string, InstagramProviderMessageOutput[]> providerById,
        string labelPrefix,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(projection.ProviderMessageId) &&
            providerById.TryGetValue(projection.ProviderMessageId, out var matches) &&
            matches.Length == 1)
        {
            var resolved = await media.ResolveAsync(
                root.TenantId!.Value,
                providerConversationId,
                matches[0],
                projection.Text,
                projection.Transcript,
                projection.Media,
                labelPrefix,
                cancellationToken);
            await conversationStore.UpsertMediaAsync(
                root.TenantId!.Value,
                projection.Id,
                resolved.Writes,
                resolved.Transcript,
                cancellationToken);
            return resolved;
        }

        return new ResolvedMessageContent(
            AdminInstagramMediaResolver.AppendTranscript(projection.Text, projection.Transcript),
            projection.Transcript,
            ToChannelMedia(projection.Media, labelPrefix),
            []);
    }

    private async Task<VitreumAccountBinding?> ResolveBindingAsync(
        Conversation root,
        CancellationToken cancellationToken)
    {
        if (root.BindingId is not Guid bindingId ||
            root.BindingGeneration is not long generation ||
            root.TenantId is not Guid tenantId)
        {
            return null;
        }

        var binding = await bindings.GetByBindingAsync(tenantId, bindingId, cancellationToken);
        return binding is not null &&
               binding.OwnerUserId == root.OwnerUserId &&
               binding.AuthorizationGeneration == generation &&
               string.Equals(binding.Platform, root.Platform, StringComparison.Ordinal) &&
               binding.Connected
            ? binding
            : null;
    }

    private Task<int> BlockAsync(
        Conversation root,
        VitreumAccountBinding binding,
        CancellationToken cancellationToken) =>
        conversationStore.SetAutomationBlockedForBindingAsync(
            root.TenantId!.Value,
            binding.Id,
            binding.AuthorizationGeneration,
            blocked: true,
            DateTimeOffset.UtcNow,
            cancellationToken);

    private static ChannelConversationMedia[] ToChannelMedia(
        IReadOnlyList<ConversationMediaSnapshot> media,
        string labelPrefix) =>
        media.Select(item => new ChannelConversationMedia(
                item.Id.ToString("N"),
                $"{labelPrefix}:{item.MessageId:N}:{item.Ordinal}",
                item.ContentType,
                item.Bytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(item.ContentType)
                    ? item.Bytes
                    : null))
            .ToArray();

    private static string ProjectionSpeaker(string actor) =>
        actor == ConversationActors.Customer ? "customer" : "page";

    private static bool IsHandoffTriggerReply(Conversation root, Guid? replyToMessageId) =>
        string.Equals(root.HandoffState, ConversationHandoffStates.Open, StringComparison.Ordinal) &&
        root.HandoffSourceMessageId is Guid sourceMessageId &&
        replyToMessageId == sourceMessageId;

    private static DateTimeOffset ParseProviderTimestamp(
        InstagramProviderMessageOutput message,
        DateTimeOffset fallback)
    {
        foreach (var value in new[] { message.CreatedAt, message.SentAt })
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private static string CommandIdentity(Conversation conversation, Guid sourceTurnId) =>
        conversation.InteractionType == ConversationInteractionTypes.Comment
            ? $"admin.ai.comment:{conversation.Id:N}:{sourceTurnId:N}"
            : $"admin.ai.reply:{conversation.Id:N}:{sourceTurnId:N}";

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
