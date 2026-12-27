using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitreum.AI;
using Vitreum.Knowledge;

namespace Vitreum.Admin;

public sealed record OwnerConversationRequest(
    Guid TenantId,
    Guid OwnerId,
    Guid ClientMessageId,
    long ObservedHead,
    string? Text,
    IReadOnlyList<BusinessMemoryMediaInput> Images);

public sealed record OwnerConversationOutcome(
    long Head,
    BusinessMemoryTurnRecord Turn,
    bool MemoryChanged,
    bool Replayed,
    string? ErrorCode,
    int FailureStatus);

public sealed partial class ConversationCore(
    IAiChatClientFactory chatClients,
    BusinessMemoryStore store,
    PersonalizationStore personalizations,
    ConversationStore conversationStore,
    CalendarService calendar,
    [FromKeyedServices(AiEmbeddingServices.ApprovedFacts)]
    IEmbeddingGenerator<string, Embedding<float>> approvedEmbeddings,
    [FromKeyedServices(AiEmbeddingServices.TransientQuery)]
    IEmbeddingGenerator<string, Embedding<float>> queryEmbeddings,
    AiRuntimeOptions options,
    VitreumAiExecutionContextAccessor aiContext,
    ILoggerFactory loggerFactory)
{
    private BusinessMemoryStore MemoryStore => store;
    private PersonalizationStore Personalizations => personalizations;
    private IEmbeddingGenerator<string, Embedding<float>> ApprovedEmbeddings => approvedEmbeddings;
    private IEmbeddingGenerator<string, Embedding<float>> QueryEmbeddings => queryEmbeddings;
    private AiRuntimeOptions Options => options;
    private VitreumAiExecutionContextAccessor AiContext => aiContext;
    private static readonly JsonSerializerOptions PromptJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private const string SelectedNodeResultContract =
        "SelectedNodeResult JSON contract: outcome must be one of succeeded|no_op|awaiting_input|awaiting_authorization|failed|ambiguous|cancelled; response.disposition must be one of answer|clarify|no_reply; every lastPageJudgments relevance must be one of relevant|irrelevant|uncertain. Use succeeded when the requested operation was handled, awaiting_input when a clarification is the reply, and no_op when no change is needed. Return raw JSON only.";
    private static readonly Action<ILogger, string, string?, string?, long?, int?, Exception?> LogActionNeedObserved =
        LoggerMessage.Define<string, string?, string?, long?, int?>(
            LogLevel.Debug,
            new EventId(4, nameof(LogActionNeedObserved)),
            "Action Need observed for tenant {TenantId} provider {Provider} model {Model} input tokens {InputTokens} images {ImageCount}.");
    private static readonly Action<ILogger, string, string, string, string, AiFailureClassification, Exception?> LogConversationFailed =
        LoggerMessage.Define<string, string, string, string, AiFailureClassification>(
            LogLevel.Warning,
            new EventId(5, nameof(LogSafeFailure)),
            "Conversation flow {Flow} failed for tenant {TenantId} resource {ResourceId}: code {Code}, classification {Classification}.");

    public async Task<OwnerConversationOutcome> RunOwnerAsync(
        OwnerConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateOwnerRequest(request);
        var replayInput = new BusinessMemoryCommitRequest(
            request.TenantId,
            request.OwnerId,
            request.ClientMessageId,
            request.ObservedHead,
            null,
            request.Text,
            request.Images,
            "replay",
            null,
            null);
        var replay = await conversationStore.ReplayTurnAsync(replayInput, cancellationToken);
        if (replay is not null)
        {
            return ToOutcome(replay);
        }

        var snapshot = await conversationStore.ReadSnapshotAsync(
            request.TenantId,
            request.OwnerId,
            cancellationToken);
        if (snapshot.Head != request.ObservedHead)
        {
            throw new BusinessMemoryConflictException(
                "The conversation changed before this message was sent.");
        }

        KbTurnPlan plan;
        try
        {
            var policy = await personalizations.ReadPolicyAsync(
                request.TenantId,
                request.OwnerId,
                PersonalizationChannelRegistry.KbChatKey,
                cancellationToken);
            plan = await PlanKbTurnAsync(request, snapshot, policy, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (BusinessMemoryConflictException)
        {
            throw;
        }
        catch (BusinessMemoryValidationException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var code = ClassifyFailure(exception);
            LogSafeFailure("kb_chat", request.TenantId, request.ClientMessageId.ToString("D"), code, exception);
            plan = KbTurnPlan.Failed(code, snapshot.ReadStamp);
        }

        var commit = await conversationStore.CommitKbTurnAsync(
            new BusinessMemoryCommitRequest(
                request.TenantId,
                request.OwnerId,
                request.ClientMessageId,
                request.ObservedHead,
                plan.ReadStamp ?? snapshot.ReadStamp,
                request.Text,
                request.Images,
                plan.Reply,
                plan.ErrorCode,
                plan.Changes,
                plan.Compaction,
                plan.Result),
            plan.SettingsPatches,
            plan.PendingCapabilities,
            plan.PendingMissingFields,
            plan.ClearPending,
            plan.ClearPendingSourceIdentity,
            plan.ClearPendingSourceTurnId,
            plan.PendingRelatedItemIds,
            cancellationToken);
        return ToOutcome(commit);
    }

    private async Task<KbTurnPlan> PlanKbTurnAsync(
        OwnerConversationRequest request,
        BusinessMemoryConversationSnapshot snapshot,
        PersonalizationSnapshot policy,
        CancellationToken cancellationToken)
    {
        var historyTokenLimit = await personalizations.ResolveChatHistoryTokenLimitAsync(
            request.OwnerId,
            cancellationToken);
        var boundary = snapshot.CompactedThroughSequence ?? 0;
        var priorTurns = snapshot.Turns
            .Where(turn => turn.Sequence > boundary)
            .OrderBy(turn => turn.Sequence)
            .ToArray();
        var currentImages = request.Images
            .Select(image => new PromptImage(
                image.MediaId.ToString("D"),
                NormalizeContentType(image.ContentType),
                image.Bytes,
                $"current:{image.MediaId:D}"))
            .ToList();
        var pending = ParsePendingClarifications(snapshot.PendingState);
        var summary = snapshot.CompactionSummary;
        var a1Messages = BuildKbMessages(priorTurns, request, currentImages);
        var currentMessage = a1Messages.Single(message => message.IsCurrent);
        var activeA1Messages = a1Messages;
        var a1View = new ConversationView(
            PersonalizationChannelRegistry.KbChatKey,
            true,
            summary,
            a1Messages,
            currentImages,
            pending);

        ActionNeedDecision decision;
        ChatResponse a1Response;
        BusinessMemoryCompactionUpdate? compaction = null;
        try
        {
            (decision, a1Response) = await RunActionNeedAsync(
                request.TenantId,
                request.OwnerId,
                request.ClientMessageId.ToString("N"),
                policy,
                a1View,
                cancellationToken);
        }
        catch (AiInputCapacityException) when (priorTurns.Length > 0)
        {
            var compacted = await CompactKbHistoryAsync(
                request,
                policy,
                priorTurns,
                summary,
                snapshot.Head,
                snapshot.CompactedThroughSequence ?? 0,
                snapshot.CompactionProgressState,
                historyTokenLimit,
                cancellationToken);
            compaction = new BusinessMemoryCompactionUpdate(compacted.Summary, compacted.ThroughSequence);
            summary = compacted.Summary;
            priorTurns = [];
            var retryMessages = new List<GraphMessage> { currentMessage };
            activeA1Messages = retryMessages;
            (decision, a1Response) = await RunActionNeedAsync(
                request.TenantId,
                request.OwnerId,
                request.ClientMessageId.ToString("N"),
                policy,
                new ConversationView(
                    PersonalizationChannelRegistry.KbChatKey,
                    true,
                    summary,
                    retryMessages,
                    currentImages,
                    pending),
                cancellationToken);
        }

        ValidateActionNeedDecision(decision, activeA1Messages, isKbChat: true, pending);
        LogActionNeedObserved(
            loggerFactory.CreateLogger("Vitreum.Admin.ConversationCore"),
            request.TenantId.ToString("D"),
            a1Response.ModelId,
            a1Response.ResponseId,
            a1Response.Usage?.InputTokenCount,
            currentImages.Count,
            null);

        var topicChanged = string.Equals(
            decision.TopicRelation,
            ActionNeedTopicRelations.NewTopic,
            StringComparison.Ordinal);
        var usageUnknown = a1Response.Usage?.InputTokenCount is null;
        if (compaction is null && priorTurns.Length > 0 && (topicChanged || usageUnknown))
        {
            var compacted = await CompactKbHistoryAsync(
                request,
                policy,
                priorTurns,
                summary,
                snapshot.Head,
                snapshot.CompactedThroughSequence ?? 0,
                snapshot.CompactionProgressState,
                historyTokenLimit,
                cancellationToken);
            compaction = new BusinessMemoryCompactionUpdate(compacted.Summary, compacted.ThroughSequence);
            summary = compacted.Summary;
            priorTurns = [];
        }

        var nodeMessages = BuildKbMessages(priorTurns, request, currentImages);
        var nodeView = new ConversationView(
            PersonalizationChannelRegistry.KbChatKey,
            true,
            summary,
            nodeMessages,
            currentImages,
            pending);
        try
        {
            return await ExecuteKbGraphAsync(
                request,
                snapshot,
                policy,
                nodeView,
                decision,
                compaction,
                pending,
                cancellationToken);
        }
        catch (NodeCapacityException) when (priorTurns.Length > 0 && compaction is null)
        {
            var compacted = await CompactKbHistoryAsync(
                request,
                policy,
                priorTurns,
                summary,
                snapshot.Head,
                snapshot.CompactedThroughSequence ?? 0,
                snapshot.CompactionProgressState,
                historyTokenLimit,
                cancellationToken);
            compaction = new BusinessMemoryCompactionUpdate(compacted.Summary, compacted.ThroughSequence);
            summary = compacted.Summary;
            priorTurns = [];
            var retryView = new ConversationView(
                PersonalizationChannelRegistry.KbChatKey,
                true,
                summary,
                BuildKbMessages(priorTurns, request, currentImages),
                currentImages,
                pending);
            try
            {
                return await ExecuteKbGraphAsync(
                    request,
                    snapshot,
                    policy,
                    retryView,
                    decision,
                    compaction,
                    pending,
                    cancellationToken);
            }
            catch (NodeCapacityException)
            {
                return KbTurnPlan.Failed("business.input_capacity", snapshot.ReadStamp);
            }
        }
        catch (NodeCapacityException)
        {
            return KbTurnPlan.Failed("business.input_capacity", snapshot.ReadStamp);
        }
    }

    private async Task<(ActionNeedDecision Decision, ChatResponse Response)> RunActionNeedAsync(
        Guid tenantId,
        Guid? ownerId,
        string resourceId,
        PersonalizationSnapshot policy,
        ConversationView view,
        CancellationToken cancellationToken)
    {
        var requirements = new AiChatRequirements(
            RequiresText: true,
            RequiresStructuredJson: true,
            ImageCount: view.Images.Count);
        var resolved = chatClients.Resolve(AiChatActions.ActionNeed, requirements);
        var instructions = BuildActionNeedInstructions(policy, view.IsKbChat);
        var message = BuildActionNeedMessage(view, policy);
        return await RunStructuredAsync<ActionNeedDecision>(
            resolved,
            instructions,
            [message],
            null,
            null,
            null,
            "conversation.action_need",
            tenantId,
            ownerId,
            resourceId,
            cancellationToken);
    }

    private static string BuildActionNeedInstructions(
        PersonalizationSnapshot policy,
        bool isKbChat)
    {
        var builder = new StringBuilder();
        builder.AppendLine(policy.OperatorInstruction(PersonalizationInstructionKeys.Evidence));
        builder.AppendLine(policy.OperatorInstruction(PersonalizationInstructionKeys.ActionNeed));
        builder.AppendLine("<capabilities>");
        builder.AppendLine("- knowledge_answer (K1): " + policy.EffectiveInstruction(PersonalizationInstructionKeys.KnowledgeRead));
        builder.AppendLine("- knowledge_update (K2): " + policy.EffectiveInstruction(PersonalizationInstructionKeys.KnowledgeUpdate));
        builder.AppendLine("- calendar (C): " + policy.EffectiveInstruction(PersonalizationInstructionKeys.Calendar));
        builder.AppendLine("- settings (S): " + policy.EffectiveInstruction(PersonalizationInstructionKeys.Settings));
        if (!isKbChat && policy.AllowedCapabilities.Contains(PersonalizationCapabilities.Handoff, StringComparer.Ordinal))
        {
            builder.AppendLine("- handoff (H): " + policy.EffectiveInstruction(PersonalizationInstructionKeys.Handoff));
        }

        builder.AppendLine("</capabilities>");
        builder.AppendLine("Each occurrence capability must be exactly one of the short codes listed above (K1, K2, C, S, or H when handoff is available); capability booleans must match the occurrences.");
        builder.AppendLine("Each occurrence's dependsOn array contains zero-based indices of earlier occurrences only (each index must be less than that occurrence's own index); never include its own index, a later index, or a negative index, and use [] when there is no dependency.");
        builder.AppendLine("<source_references>");
        builder.AppendLine("Each occurrence sourceRefs entry must cite an actual messageId from conversation_context. For a text or transcript span, include messageId, textField (text|transcript), and both start and end UTF-16 half-open offsets (start inclusive, end exclusive) within that text; use textLength or transcriptLength for an entire message span. For a whole-message or media-only reference, include messageId (and mediaIds belonging to that message when relevant) and omit textField, start, and end. Never include start or end without textField, never cite an unknown messageId, and never include mediaIds from another message.");
        builder.AppendLine("</source_references>");
        return builder.ToString().TrimEnd();
    }

    private static ChatMessage BuildActionNeedMessage(
        ConversationView view,
        PersonalizationSnapshot policy)
    {
        var context = new
        {
            channelKey = view.ChannelKey,
            isKbChat = view.IsKbChat,
            compactionSummary = view.CompactionSummary,
            pendingClarifications = view.Pending,
            notices = view.Notices,
            channelContext = view.Context,
            channelPolicy = new
            {
                historyScope = policy.HistoryScope,
                allowedCapabilities = policy.AllowedCapabilities,
                responsePolicy = policy.ChannelResponsePolicy
            },
            messages = view.Messages.Select(message => new
            {
                messageId = message.MessageId,
                speaker = message.Speaker,
                text = message.Text,
                textLength = message.Text.Length,
                transcript = message.Transcript,
                transcriptLength = message.Transcript?.Length,
                occurredAt = message.OccurredAt,
                mediaIds = message.MediaIds,
                media = message.Media?.Select(item => new
                {
                    mediaId = item.MediaId,
                    label = item.Label,
                    contentType = item.ContentType,
                    available = item.Available
                }),
                isCurrent = message.IsCurrent
            })
        };
        var text = "<conversation_context>\n" +
                   JsonSerializer.Serialize(context, PromptJson) +
                   "\n</conversation_context>";
        return BuildUserMessage(text, view.Images);
    }

    private static void ValidateActionNeedDecision(
        ActionNeedDecision decision,
        IReadOnlyList<GraphMessage> messages,
        bool isKbChat,
        IReadOnlyList<PendingClarification> pendingClarifications)
    {
        var pendingRelation = decision.PendingRelation?.Trim().ToLowerInvariant();
        if (!ActionNeedPendingRelations.IsKnown(pendingRelation))
        {
            throw InvalidModel("Action Need returned an unknown pending relation.");
        }

        if (!string.IsNullOrWhiteSpace(decision.PendingSourceTurnId) &&
            (!Guid.TryParse(decision.PendingSourceTurnId, out var pendingTurnId) ||
             !pendingClarifications.Any(item => item.SourceTurnId == pendingTurnId)))
        {
            throw InvalidModel("Action Need referenced an unknown pending clarification.");
        }

        if (isKbChat)
        {
            if (!ActionNeedTopicRelations.IsKnown(decision.TopicRelation?.Trim().ToLowerInvariant()))
            {
                throw InvalidModel("Action Need must return continue or new_topic for knowledge-base chat.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(decision.TopicRelation))
        {
            throw InvalidModel("Non knowledge-base channels cannot set topic_relation.");
        }

        var occurrences = decision.Occurrences ?? [];
        if (isKbChat && (decision.Handoff || occurrences.Any(item =>
                string.Equals(item.Capability?.Trim(), ConversationCapabilities.Handoff, StringComparison.OrdinalIgnoreCase))))
        {
            throw InvalidModel("Knowledge-base chat cannot use handoff.");
        }

        var byMessage = messages.ToDictionary(message => message.MessageId, StringComparer.Ordinal);
        var capabilitySeen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < occurrences.Count; index++)
        {
            var occurrence = occurrences[index];
            var capability = occurrence.Capability?.Trim().ToUpperInvariant();
            if (!ConversationCapabilities.IsKnown(capability))
            {
                throw InvalidModel("Action Need returned an unknown capability: " + (capability ?? "null") + ".");
            }

            capabilitySeen.Add(capability!);
            if (occurrence.SourceRefs is not { Count: > 0 } ||
                occurrence.SourceRefs.Any(reference => !ValidateSourceReference(reference, byMessage)))
            {
                var detail = occurrence.SourceRefs is not { Count: > 0 }
                    ? "no sourceRefs"
                    : string.Join("; ", occurrence.SourceRefs.Select(reference =>
                        $"messageId={reference.MessageId ?? "null"} textField={reference.TextField ?? "null"} start={reference.Start?.ToString(CultureInfo.InvariantCulture) ?? "null"} end={reference.End?.ToString(CultureInfo.InvariantCulture) ?? "null"} mediaIds={reference.MediaIds?.Count.ToString(CultureInfo.InvariantCulture) ?? "null"}"));
                throw InvalidModel(
                    $"Action Need returned an invalid capability source reference (occurrence {index}, capability {capability}, {detail}).");
            }

            foreach (var dependency in occurrence.DependsOn ?? [])
            {
                if (dependency < 0 || dependency >= index)
                {
                    throw InvalidModel("Action Need returned an invalid or cyclic dependency ordinal.");
                }
            }
        }

        if (decision.KnowledgeAnswer != capabilitySeen.Contains(ConversationCapabilities.KnowledgeAnswer) ||
            decision.KnowledgeUpdate != capabilitySeen.Contains(ConversationCapabilities.KnowledgeUpdate) ||
            decision.Calendar != capabilitySeen.Contains(ConversationCapabilities.Calendar) ||
            decision.Settings != capabilitySeen.Contains(ConversationCapabilities.Settings) ||
            decision.Handoff != capabilitySeen.Contains(ConversationCapabilities.Handoff))
        {
            throw InvalidModel("Action Need capability booleans contradict its ordered occurrences.");
        }

        foreach (var unresolved in decision.Unresolved ?? [])
        {
            if (unresolved.Occurrence < 0 || unresolved.Occurrence >= occurrences.Count ||
                !UnresolvedNeedKinds.IsKnown(unresolved.Kind?.Trim().ToLowerInvariant()))
            {
                throw InvalidModel("Action Need returned an invalid unresolved marker.");
            }

            if (unresolved.SourceRefs is not { Count: > 0 } ||
                unresolved.SourceRefs.Any(reference => !ValidateSourceReference(reference, byMessage)))
            {
                throw InvalidModel("Action Need returned an invalid unresolved source reference.");
            }
        }
    }

    private static bool ValidateSourceReference(
        ConversationSourceReference reference,
        IReadOnlyDictionary<string, GraphMessage> messages)
    {
        if (string.IsNullOrWhiteSpace(reference.MessageId) ||
            !messages.TryGetValue(reference.MessageId, out var message))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(reference.TextField))
        {
            if (reference.Start is not int start || reference.End is not int end)
            {
                return false;
            }

            var field = reference.TextField.Trim().ToLowerInvariant();
            var content = field switch
            {
                ConversationTextFields.Text => message.Text,
                ConversationTextFields.Transcript => message.Transcript,
                _ => null
            };
            if (content is null || string.IsNullOrEmpty(content) ||
                start < 0 || end < start || end > content.Length)
            {
                return false;
            }
        }
        else if (reference.Start is not null || reference.End is not null)
        {
            return false;
        }

        var allowedMedia = message.MediaIds.ToHashSet(StringComparer.Ordinal);
        return reference.MediaIds is null ||
               reference.MediaIds.All(id => !string.IsNullOrWhiteSpace(id) && allowedMedia.Contains(id));
    }

    private async Task<CompactedHistory> CompactKbHistoryAsync(
        OwnerConversationRequest request,
        PersonalizationSnapshot policy,
        IReadOnlyList<BusinessMemoryTurnRecord> priorTurns,
        string? previousSummary,
        long observedHead,
        long boundary,
        string? compactionProgressState,
        int historyTokenLimit,
        CancellationToken cancellationToken)
    {
        var requirements = new AiChatRequirements(RequiresText: true, RequiresStructuredJson: true);
        var resolved = chatClients.Resolve(AiChatActions.Compaction, requirements);
        var instructions = BuildCompactionInstructions(policy);
        var allSources = BuildCompactionSources(priorTurns);
        var throughSequence = priorTurns.Max(turn => turn.Sequence);
        var progress = ParseCompactionProgress(compactionProgressState, boundary);
        var sources = allSources;
        if (progress is not null)
        {
            sources = ReadRemainingCompactionSources(allSources, progress, out var validCovered);
            progress.Covered = validCovered;
            if (progress.Covered.Count == 0)
            {
                progress = null;
            }
            else if (sources.Count == 0)
            {
                var complete = progress.RunningSummary?.Trim();
                if (!string.IsNullOrWhiteSpace(complete))
                {
                    return new CompactedHistory(complete, throughSequence);
                }

                progress = null;
            }
        }

        if (sources.Count == 0)
        {
            return new CompactedHistory(previousSummary ?? string.Empty, throughSequence);
        }

        var state = progress ?? new ConversationCompactionProgressState
        {
            Boundary = boundary,
            Covered = []
        };
        state.Boundary = boundary;
        var summary = await CompactCompactionSourcesAsync(
            request,
            resolved,
            instructions,
            progress?.RunningSummary ?? previousSummary,
            sources,
            persistProgress: progress is not null,
            observedHead,
            state,
            historyTokenLimit,
            cancellationToken);
        return new CompactedHistory(summary, throughSequence);
    }

    private async Task<string> CompactCompactionSourcesAsync(
        OwnerConversationRequest request,
        ResolvedAiChatClient resolved,
        string instructions,
        string? runningSummary,
        List<CompactionSource> sources,
        bool persistProgress,
        long observedHead,
        ConversationCompactionProgressState progress,
        int historyTokenLimit,
        CancellationToken cancellationToken)
    {
        try
        {
            var summary = await RunCompactionBatchAsync(
                request,
                resolved,
                instructions,
                runningSummary,
                sources,
                historyTokenLimit,
                cancellationToken);
            if (persistProgress)
            {
                progress.RunningSummary = summary;
                foreach (var source in sources)
                {
                    AddCompactionCoverage(progress, source);
                }

                await conversationStore.RecordKbCompactionProgressAsync(
                    request.TenantId,
                    request.OwnerId,
                    observedHead,
                    progress,
                    cancellationToken);
            }

            return summary;
        }
        catch (AiInputCapacityException) when (sources.Count > 1)
        {
            var split = (sources.Count + 1) / 2;
            var first = await CompactCompactionSourcesAsync(
                request,
                resolved,
                instructions,
                runningSummary,
                sources.GetRange(0, split),
                persistProgress: true,
                observedHead,
                progress,
                historyTokenLimit,
                cancellationToken);
            return await CompactCompactionSourcesAsync(
                request,
                resolved,
                instructions,
                first,
                sources.GetRange(split, sources.Count - split),
                persistProgress: true,
                observedHead,
                progress,
                historyTokenLimit,
                cancellationToken);
        }
        catch (AiInputCapacityException)
        {
            var single = sources[0];
            if (!TrySplitCompactionSource(single, out var firstSource, out var secondSource))
            {
                throw new AiInputCapacityException(
                    "The irreducible compaction source does not fit the selected model context.");
            }

            var first = await CompactCompactionSourcesAsync(
                request,
                resolved,
                instructions,
                runningSummary,
                [firstSource],
                persistProgress: true,
                observedHead,
                progress,
                historyTokenLimit,
                cancellationToken);
            return await CompactCompactionSourcesAsync(
                request,
                resolved,
                instructions,
                first,
                [secondSource],
                persistProgress: true,
                observedHead,
                progress,
                historyTokenLimit,
                cancellationToken);
        }
    }

    private async Task<string> RunCompactionBatchAsync(
        OwnerConversationRequest request,
        ResolvedAiChatClient resolved,
        string instructions,
        string? runningSummary,
        IReadOnlyList<CompactionSource> sources,
        int historyTokenLimit,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            previousSummary = runningSummary,
            sources = sources.Select(source => new
            {
                messageId = source.MessageId,
                speaker = source.Speaker,
                textField = source.TextField,
                start = source.Start,
                end = source.End,
                text = source.Text,
                transcript = source.Transcript,
                mediaIds = source.MediaIds
            })
        };
        var message = new ChatMessage(
            ChatRole.User,
            "<compaction_input>\n" + JsonSerializer.Serialize(payload, PromptJson) + "\n</compaction_input>");
        var (result, _) = await RunStructuredAsync<CompactionResult>(
            resolved,
            instructions,
            [message],
            null,
            null,
            null,
            "kb_chat.compaction",
            request.TenantId,
            request.OwnerId,
            request.ClientMessageId.ToString("N"),
            cancellationToken,
            historyTokenLimit);
        var summary = result.Summary?.Trim();
        if (string.IsNullOrWhiteSpace(summary))
        {
            throw new ConversationModelException(
                "business.output_incomplete",
                "Compaction returned an empty summary.");
        }

        return summary;
    }

    private static string BuildCompactionInstructions(PersonalizationSnapshot policy) =>
        policy.OperatorInstruction(PersonalizationInstructionKeys.Evidence) + "\n" +
        policy.OperatorInstruction(PersonalizationInstructionKeys.Compaction);

    private static List<CompactionSource> BuildCompactionSources(
        IReadOnlyList<BusinessMemoryTurnRecord> turns)
    {
        var sources = new List<CompactionSource>();
        foreach (var turn in turns.OrderBy(item => item.Sequence))
        {
            var messageId = turn.ConversationMessageId?.ToString("D") ?? turn.ClientMessageId.ToString("D");
            var mediaIds = turn.Images.Select(image => image.MediaId).ToArray();
            var hasTextSource = !string.IsNullOrEmpty(turn.Text) || mediaIds.Length > 0;
            if (hasTextSource)
            {
                sources.Add(new CompactionSource(
                    messageId,
                    "owner",
                    null,
                    null,
                    null,
                    turn.Text ?? string.Empty,
                    null,
                    mediaIds));
            }

            if (!string.IsNullOrWhiteSpace(turn.Transcript))
            {
                sources.Add(new CompactionSource(
                    messageId + (hasTextSource ? ":transcript" : string.Empty),
                    "owner",
                    ConversationTextFields.Transcript,
                    null,
                    null,
                    string.Empty,
                    turn.Transcript,
                    hasTextSource ? [] : mediaIds));
            }

            if (!string.IsNullOrWhiteSpace(turn.Reply))
            {
                sources.Add(new CompactionSource(
                    turn.ReplyMessageId?.ToString("D") ?? messageId + ":reply",
                    "assistant",
                    null,
                    null,
                    null,
                    turn.Reply,
                    null,
                    []));
            }
        }

        return sources;
    }

    private static bool TrySplitCompactionSource(
        CompactionSource source,
        out CompactionSource first,
        out CompactionSource second)
    {
        var useTranscript = source.TextField == ConversationTextFields.Transcript ||
                            string.IsNullOrEmpty(source.Text);
        var content = useTranscript
            ? source.Transcript ?? string.Empty
            : source.Text ?? string.Empty;
        if (content.Length <= 1)
        {
            first = source;
            second = source;
            return false;
        }

        var middle = content.Length / 2;
        if (char.IsLowSurrogate(content[middle]))
        {
            if (middle > 1)
            {
                middle--;
            }
            else if (middle + 1 < content.Length)
            {
                middle++;
            }
            else
            {
                first = source;
                second = source;
                return false;
            }
        }

        if (middle <= 0 || middle >= content.Length)
        {
            first = source;
            second = source;
            return false;
        }

        var baseStart = source.Start ?? 0;
        var textField = useTranscript
            ? ConversationTextFields.Transcript
            : ConversationTextFields.Text;
        first = source with
        {
            TextField = textField,
            Start = baseStart,
            End = baseStart + middle,
            Text = useTranscript ? string.Empty : content[..middle],
            Transcript = useTranscript ? content[..middle] : null
        };
        second = source with
        {
            TextField = textField,
            Start = baseStart + middle,
            End = baseStart + content.Length,
            Text = useTranscript ? string.Empty : content[middle..],
            Transcript = useTranscript ? content[middle..] : null,
            MediaIds = []
        };
        return true;
    }

    private static ConversationCompactionProgressState? ParseCompactionProgress(
        string? value,
        long boundary)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            var progress = JsonSerializer.Deserialize<ConversationCompactionProgressState>(value, PromptJson);
            if (progress is null ||
                progress.Boundary != boundary ||
                string.IsNullOrWhiteSpace(progress.RunningSummary))
            {
                return null;
            }

            progress.Covered = (progress.Covered ?? [])
                .Where(item => !string.IsNullOrWhiteSpace(item.MessageId))
                .ToList();
            return progress.Covered.Count == 0 ? null : progress;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<CompactionSource> ReadRemainingCompactionSources(
        IReadOnlyList<CompactionSource> sources,
        ConversationCompactionProgressState progress,
        out List<ConversationCompactionCoverageState> validCovered)
    {
        var remaining = new List<CompactionSource>();
        var usedCoverage = new List<ConversationCompactionCoverageState>();
        var usedKeys = new HashSet<(string, string?, int?, int?)>();
        foreach (var source in sources)
        {
            var exact = (progress.Covered ?? []).FirstOrDefault(item =>
                MatchesFullCoverage(item, source));
            if (exact is not null)
            {
                MarkCoverageUsed(exact, usedCoverage, usedKeys);
                continue;
            }

            var useTranscript = UsesTranscript(source);
            var content = useTranscript ? source.Transcript ?? string.Empty : source.Text ?? string.Empty;
            if (content.Length == 0)
            {
                remaining.Add(source);
                continue;
            }

            var field = useTranscript
                ? ConversationTextFields.Transcript
                : ConversationTextFields.Text;
            var baseStart = source.Start ?? 0;
            var baseEnd = baseStart + content.Length;
            var overlaps = (progress.Covered ?? [])
                .Where(item =>
                    string.Equals(item.MessageId, source.MessageId, StringComparison.Ordinal) &&
                    string.Equals(NormalizeCompactionTextField(item.TextField), field, StringComparison.Ordinal) &&
                    item.Start is int && item.End is int && item.End > item.Start)
                .Select(item => new
                {
                    Start = Math.Max(baseStart, item.Start!.Value),
                    End = Math.Min(baseEnd, item.End!.Value),
                    Coverage = item
                })
                .Where(item => item.End > item.Start)
                .OrderBy(item => item.Start)
                .ThenBy(item => item.End)
                .ToArray();
            if (overlaps.Length == 0)
            {
                remaining.Add(source);
                continue;
            }

            var cursor = baseStart;
            foreach (var overlap in overlaps)
            {
                if (overlap.Start > cursor)
                {
                    remaining.Add(CreateCompactionSpan(
                        source,
                        content,
                        useTranscript,
                        cursor,
                        overlap.Start,
                        includeMedia: cursor == baseStart));
                }

                cursor = Math.Max(cursor, overlap.End);
                MarkCoverageUsed(overlap.Coverage, usedCoverage, usedKeys);
            }

            if (cursor < baseEnd)
            {
                remaining.Add(CreateCompactionSpan(
                    source,
                    content,
                    useTranscript,
                    cursor,
                    baseEnd,
                    includeMedia: cursor == baseStart));
            }
        }

        validCovered = usedCoverage;
        return remaining;
    }

    private static CompactionSource CreateCompactionSpan(
        CompactionSource source,
        string content,
        bool useTranscript,
        int start,
        int end,
        bool includeMedia)
    {
        var baseStart = source.Start ?? 0;
        var segment = content[(start - baseStart)..(end - baseStart)];
        return source with
        {
            TextField = useTranscript
                ? ConversationTextFields.Transcript
                : ConversationTextFields.Text,
            Start = start,
            End = end,
            Text = useTranscript ? string.Empty : segment,
            Transcript = useTranscript ? segment : null,
            MediaIds = includeMedia ? source.MediaIds : []
        };
    }

    private static bool UsesTranscript(CompactionSource source) =>
        source.TextField == ConversationTextFields.Transcript ||
        (source.TextField is null && string.IsNullOrEmpty(source.Text));

    private static bool MatchesFullCoverage(
        ConversationCompactionCoverageState coverage,
        CompactionSource source) =>
        string.Equals(coverage.MessageId, source.MessageId, StringComparison.Ordinal) &&
        string.Equals(
            NormalizeCompactionTextField(coverage.TextField),
            NormalizeCompactionTextField(source.TextField),
            StringComparison.Ordinal) &&
        coverage.Start == source.Start &&
        coverage.End == source.End;

    private static string? NormalizeCompactionTextField(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    private static void AddCompactionCoverage(
        ConversationCompactionProgressState progress,
        CompactionSource source)
    {
        if (progress.Covered.Any(item => MatchesFullCoverage(item, source)))
        {
            return;
        }

        progress.Covered.Add(new ConversationCompactionCoverageState
        {
            MessageId = source.MessageId,
            TextField = source.TextField,
            Start = source.Start,
            End = source.End
        });
    }

    private static void MarkCoverageUsed(
        ConversationCompactionCoverageState coverage,
        List<ConversationCompactionCoverageState> used,
        HashSet<(string, string?, int?, int?)> usedKeys)
    {
        var field = NormalizeCompactionTextField(coverage.TextField);
        if (usedKeys.Add((coverage.MessageId, field, coverage.Start, coverage.End)))
        {
            used.Add(coverage);
        }
    }

    private async Task<KbTurnPlan> ExecuteKbGraphAsync(
        OwnerConversationRequest request,
        BusinessMemoryConversationSnapshot snapshot,
        PersonalizationSnapshot policy,
        ConversationView view,
        ActionNeedDecision decision,
        BusinessMemoryCompactionUpdate? compaction,
        IReadOnlyList<PendingClarification> pending,
        CancellationToken cancellationToken)
    {
        var pendingRelation = decision.PendingRelation?.Trim().ToLowerInvariant();
        var pendingAnswer = pendingRelation is ActionNeedPendingRelations.Answer
            or ActionNeedPendingRelations.AnswerAndNewRequest;
        PendingClarification? answeredPending = null;
        var ambiguousPending = false;
        if (pendingAnswer)
        {
            if (!string.IsNullOrWhiteSpace(decision.PendingSourceTurnId) &&
                Guid.TryParse(decision.PendingSourceTurnId, out var pendingTurnId))
            {
                answeredPending = pending.FirstOrDefault(item => item.SourceTurnId == pendingTurnId);
            }
            else if (pending.Count == 1)
            {
                answeredPending = pending[0];
            }
            else if (pending.Count > 1)
            {
                ambiguousPending = true;
            }
        }

        if (ambiguousPending)
        {
            var clarification = await RunResponseNodeAsync(
                request.TenantId,
                request.OwnerId,
                request.ClientMessageId.ToString("N"),
                view,
                policy,
                [],
                [UnresolvedNeedKinds.Reference],
                decision,
                cancellationToken,
                pendingClarificationAmbiguous: true);
            ValidateNodeResponse(clarification, NodeResponseDispositions.NoReply);
            var clarificationText = clarification.Text?.Trim();
            if (clarification.Disposition != NodeResponseDispositions.Clarify ||
                string.IsNullOrWhiteSpace(clarificationText))
            {
                throw InvalidModel("An ambiguous clarification response must ask which question is meant.");
            }

            return new KbTurnPlan(
                clarificationText,
                null,
                snapshot.ReadStamp,
                null,
                compaction,
                null,
                new BusinessMemoryTurnResult(SelectedNodeOutcomes.AwaitingInput, [], []),
                null,
                null,
                false,
                null,
                null);
        }

        var occurrences = decision.Occurrences ?? [];
        var unresolvedOrdinals = (decision.Unresolved ?? [])
            .Select(item => item.Occurrence)
            .ToHashSet();
        var authorizedMedia = snapshot.Turns.SelectMany(turn => turn.Images.Select(image => image.MediaId))
            .Concat(request.Images.Select(image => image.MediaId))
            .ToHashSet();
        var executed = new List<ExecutedCapability>();
        var succeededOrdinals = new HashSet<int>();
        var changes = new List<IBusinessMemoryChange>();
        var settingsPatches = new List<PersonalizationPatch>();
        var evidenceIds = new HashSet<Guid>();
        var resultReferences = new List<string>();
        var pendingCapabilities = new List<string>();
        var pendingMissingFields = new List<string>();
        var pendingRelatedItemIds = new HashSet<Guid>(answeredPending?.RelatedItemIds ?? []);
        var effectivePolicy = policy;
        var nodeView = answeredPending is null
            ? view
            : view with
            {
                Pending = view.Pending
                    .Where(item => item.SourceTurnId != answeredPending.SourceTurnId)
                    .ToArray()
            };

        for (var index = 0; index < occurrences.Count; index++)
        {
            var occurrence = occurrences[index];
            var capability = occurrence.Capability!.Trim().ToUpperInvariant();
            var blockedDependency = (occurrence.DependsOn ?? []).Any(dependency => !succeededOrdinals.Contains(dependency));
            if (unresolvedOrdinals.Contains(index))
            {
                var unresolved = decision.Unresolved!.First(item => item.Occurrence == index);
                executed.Add(new ExecutedCapability(
                    index,
                    capability,
                    new SelectedNodeResult
                    {
                        Outcome = SelectedNodeOutcomes.AwaitingInput,
                        Response = new NodeResponse { Disposition = NodeResponseDispositions.Clarify },
                        MissingFields = [unresolved.Kind ?? UnresolvedNeedKinds.Reference]
                    },
                    []));
                pendingCapabilities.Add(capability);
                pendingMissingFields.Add(unresolved.Kind ?? UnresolvedNeedKinds.Reference);
                continue;
            }

            if (blockedDependency || !IsCapabilityAllowed(capability, effectivePolicy))
            {
                executed.Add(new ExecutedCapability(
                    index,
                    capability,
                    new SelectedNodeResult
                    {
                        Outcome = SelectedNodeOutcomes.AwaitingInput,
                        Response = new NodeResponse { Disposition = NodeResponseDispositions.Clarify },
                        MissingFields = [blockedDependency ? "dependency" : "scope"]
                    },
                    []));
                pendingCapabilities.Add(capability);
                pendingMissingFields.Add(blockedDependency ? "order" : "scope");
                continue;
            }

            SelectedNodeResult result;
            List<string> occurrenceReferences;
            switch (capability)
            {
                case ConversationCapabilities.KnowledgeAnswer:
                case ConversationCapabilities.KnowledgeUpdate:
                    var knowledge = await RunKnowledgeNodeAsync(
                        request.TenantId,
                        request.OwnerId,
                        request.ClientMessageId.ToString("N"),
                        capability,
                        nodeView,
                        effectivePolicy,
                        authorizedMedia,
                        cancellationToken,
                        answeredPending?.RelatedItemIds);
                    result = knowledge.Result;
                    occurrenceReferences = knowledge.ResultReferences.ToList();
                    pendingRelatedItemIds.UnionWith(knowledge.RelatedItemIds);
                    if (knowledge.Changes.Count > 0)
                    {
                        changes.AddRange(knowledge.Changes);
                        resultReferences.AddRange(knowledge.ChangeReferences);
                    }

                    evidenceIds.UnionWith(knowledge.AcceptedEvidenceIds);
                    break;
                case ConversationCapabilities.Calendar:
                    var calendarOutput = await RunCalendarNodeAsync(
                        new CalendarActor(
                            request.TenantId,
                            request.OwnerId,
                            IsOwner: true,
                            SourceTurnId: request.ClientMessageId,
                            StepIndex: index),
                        request.ClientMessageId.ToString("N"),
                        nodeView,
                        effectivePolicy,
                        cancellationToken);
                    result = calendarOutput.Result;
                    occurrenceReferences = calendarOutput.ResultReferences.ToList();
                    resultReferences.AddRange(calendarOutput.ResultReferences);
                    break;
                case ConversationCapabilities.Settings:
                    var settings = await RunSettingsNodeAsync(
                        request.TenantId,
                        request.OwnerId,
                        request.ClientMessageId.ToString("N"),
                        nodeView,
                        effectivePolicy,
                        cancellationToken);
                    result = settings.Result;
                    if (settings.Patch is not null)
                    {
                        settingsPatches.Add(settings.Patch);
                        effectivePolicy = effectivePolicy.ApplyPatch(settings.Patch);
                        resultReferences.AddRange(settings.ResultReferences);
                    }

                    occurrenceReferences = settings.ResultReferences.ToList();
                    break;
                default:
                    result = new SelectedNodeResult
                    {
                        Outcome = SelectedNodeOutcomes.Failed,
                        Failure = new NodeFailure { Category = "invalid_input", Recovery = "internal" }
                    };
                    occurrenceReferences = [];
                    break;
            }

            executed.Add(new ExecutedCapability(index, capability, result, occurrenceReferences));
            if (result.Outcome is SelectedNodeOutcomes.Succeeded or SelectedNodeOutcomes.NoOp)
            {
                succeededOrdinals.Add(index);
            }
            else if (result.Outcome == SelectedNodeOutcomes.AwaitingInput &&
                     result.MissingFields is { Count: > 0 })
            {
                pendingCapabilities.Add(capability);
                pendingMissingFields.AddRange(result.MissingFields);
            }
            else if (result.Outcome is SelectedNodeOutcomes.Failed or SelectedNodeOutcomes.Ambiguous or SelectedNodeOutcomes.Cancelled)
            {
                return KbTurnPlan.Failed(MapNodeFailure(result.Failure), snapshot.ReadStamp);
            }
        }

        var hasUnresolved = pendingMissingFields.Count > 0;
        var finishedSingle = occurrences.Count == 1 &&
                             executed.Count == 1 &&
                             IsFinishedResult(executed[0].Result);
        NodeResponse finalResponse;
        if (finishedSingle)
        {
            finalResponse = executed[0].Result.Response!;
        }
        else
        {
            finalResponse = await RunResponseNodeAsync(
                request.TenantId,
                request.OwnerId,
                request.ClientMessageId.ToString("N"),
                nodeView,
                effectivePolicy,
                executed,
                hasUnresolved ? pendingMissingFields : [],
                decision,
                cancellationToken);
        }

        var disposition = finalResponse.Disposition!.Trim().ToLowerInvariant();
        var reply = disposition == NodeResponseDispositions.NoReply
            ? null
            : finalResponse.Text!.Trim();
        if (disposition == NodeResponseDispositions.Clarify && pendingMissingFields.Count == 0)
        {
            pendingMissingFields.Add("meaning");
            pendingCapabilities.AddRange(occurrences.Select(item => item.Capability!.ToUpperInvariant()));
        }

        var clearPending = answeredPending is not null;
        evidenceIds.UnionWith((finalResponse.EvidenceIds ?? []).Where(evidenceIds.Contains));
        var references = resultReferences
            .Concat(finalResponse.ResultReferences ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new KbTurnPlan(
            reply,
            null,
            snapshot.ReadStamp,
            changes.Count > 0 ? changes : null,
            compaction,
            settingsPatches.Count > 0 ? settingsPatches : null,
            new BusinessMemoryTurnResult(
                disposition == NodeResponseDispositions.Clarify
                    ? SelectedNodeOutcomes.AwaitingInput
                    : SelectedNodeOutcomes.Succeeded,
                evidenceIds.ToArray(),
                references),
            pendingCapabilities.Distinct(StringComparer.Ordinal).ToArray(),
            pendingMissingFields.Distinct(StringComparer.Ordinal).ToArray(),
            clearPending,
            clearPending ? answeredPending!.SourceIdentity : null,
            clearPending ? answeredPending!.SourceTurnId : null,
            pendingRelatedItemIds.Count > 0 ? pendingRelatedItemIds.ToArray() : null);
    }

    private static bool IsFinishedResult(SelectedNodeResult result)
    {
        if (result.Outcome is not (SelectedNodeOutcomes.Succeeded or SelectedNodeOutcomes.NoOp or SelectedNodeOutcomes.AwaitingInput))
        {
            return false;
        }

        if (result.Response is null || !NodeResponseDispositions.IsKnown(result.Response.Disposition))
        {
            return false;
        }

        return result.Response.Disposition == NodeResponseDispositions.NoReply ||
               !string.IsNullOrWhiteSpace(result.Response.Text);
    }

    private async Task<(T Result, ChatResponse Response)> RunStructuredAsync<T>(
        ResolvedAiChatClient resolved,
        string instructions,
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<AITool>? tools,
        KnowledgeMediaInjector? mediaInjector,
        string? mediaInstruction,
        string flow,
        Guid tenantId,
        Guid? ownerId,
        string resourceId,
        CancellationToken cancellationToken,
        int? maxOutputTokens = null) where T : class
    {
        using var execution = ownerId is Guid owner
            ? aiContext.Begin(VitreumAiExecutionContext.User(
                tenantId,
                owner,
                flow,
                AiLogicalModels.ChatPrimary,
                resourceId: resourceId,
                correlationId: resourceId))
            : aiContext.Begin(VitreumAiExecutionContext.System(
                tenantId,
                flow,
                AiLogicalModels.ChatPrimary,
                resourceId: resourceId,
                correlationId: resourceId));
        IChatClient inner = mediaInjector is null
            ? resolved.Client
            : new MediaInjectingChatClient(
                resolved.Client,
                mediaInjector,
                mediaInstruction ?? throw new ArgumentNullException(nameof(mediaInstruction)));
        var hasTools = tools is { Count: > 0 };
        IChatClient client = hasTools
            ? new ChatClientBuilder(inner).UseFunctionInvocation().Build()
            : inner;
        var options = new ChatOptions
        {
            Instructions = instructions,
            Tools = hasTools ? [.. tools!] : [],
            MaxOutputTokens = maxOutputTokens,
            ResponseFormat = hasTools
                ? null
                : ChatResponseFormat.ForJsonSchema<T>(PromptJson, typeof(T).Name, string.Empty)
        };
        var response = await CallStructuredAsync(client, messages, options, resolved, cancellationToken);
        EnsureCompleteResponse(response, maxOutputTokens);

        var result = DeserializeStructuredResponse<T>(response);
        if (hasTools && result is null)
        {
            var followUpMessages = new List<ChatMessage>(messages);
            followUpMessages.AddRange(response.Messages);
            followUpMessages.Add(new ChatMessage(
                ChatRole.User,
                "Return the final " + typeof(T).Name + " result now as raw JSON only, using the tool results above."));
            var finalOptions = new ChatOptions
            {
                Instructions = instructions,
                Tools = [],
                MaxOutputTokens = maxOutputTokens,
                ResponseFormat = ChatResponseFormat.ForJsonSchema<T>(PromptJson, typeof(T).Name, string.Empty)
            };
            response = await CallStructuredAsync(inner, followUpMessages, finalOptions, resolved, cancellationToken);
            EnsureCompleteResponse(response, maxOutputTokens);
            result = DeserializeStructuredResponse<T>(response);
        }

        if (result is null)
        {
            if (string.IsNullOrWhiteSpace(response.Text))
            {
                throw InvalidModel("The model did not return a structured response.");
            }

            throw new ConversationModelException(
                "business.output_incomplete",
                "The model returned invalid structured output.");
        }

        return (result, response);
    }

    private static async Task<ChatResponse> CallStructuredAsync(
        IChatClient client,
        IReadOnlyList<ChatMessage> messages,
        ChatOptions options,
        ResolvedAiChatClient resolved,
        CancellationToken cancellationToken)
    {
        try
        {
            return await client.GetResponseAsync(messages, options, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var classification = AiFailureClassifier.Classify(exception, resolved.Profile.Provider);
            if (classification.IsInputCapacity)
            {
                throw new AiInputCapacityException("The selected model rejected the input capacity.", exception);
            }

            if (classification.Category == AiFailureCategory.OutputIncomplete)
            {
                throw new ConversationModelException(
                    "business.output_incomplete",
                    "The model returned incomplete output.",
                    exception);
            }

            throw;
        }
    }

    private static void EnsureCompleteResponse(ChatResponse response, int? maxOutputTokens)
    {
        if (response.FinishReason == ChatFinishReason.Length ||
            response.FinishReason == ChatFinishReason.ContentFilter)
        {
            throw new ConversationModelException(
                "business.output_incomplete",
                "The model returned incomplete output.");
        }

        if (maxOutputTokens is int outputLimit &&
            response.Usage?.OutputTokenCount is long outputTokens &&
            outputTokens > outputLimit)
        {
            throw new ConversationModelException(
                "business.output_incomplete",
                "The model exceeded the configured output allowance.");
        }
    }

    private static T? DeserializeStructuredResponse<T>(ChatResponse response) where T : class
    {
        for (var index = response.Messages.Count - 1; index >= 0; index--)
        {
            var message = response.Messages[index];
            if (message.Role != ChatRole.Assistant)
            {
                continue;
            }

            var text = message.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(text) && DeserializeStructured<T>(text) is { } parsed)
            {
                return parsed;
            }
        }

        var combined = response.Text?.Trim();
        return string.IsNullOrWhiteSpace(combined) ? null : DeserializeStructured<T>(combined);
    }

    private static T? DeserializeStructured<T>(string text) where T : class
    {
        if (TryDeserializeStructured<T>(text, out var result))
        {
            return result;
        }

        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLineEnd = trimmed.IndexOf('\n');
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstLineEnd >= 0 && lastFence > firstLineEnd)
            {
                var fenced = trimmed[(firstLineEnd + 1)..lastFence].Trim();
                if (TryDeserializeStructured<T>(fenced, out result))
                {
                    return result;
                }
            }
        }

        var firstBrace = trimmed.IndexOf('{');
        var lastBrace = trimmed.LastIndexOf('}');
        if (firstBrace >= 0 && lastBrace > firstBrace)
        {
            var candidate = trimmed[firstBrace..(lastBrace + 1)];
            if (TryDeserializeStructured<T>(candidate, out result))
            {
                return result;
            }
        }

        var firstBracket = trimmed.IndexOf('[');
        var lastBracket = trimmed.LastIndexOf(']');
        if (firstBracket >= 0 && lastBracket > firstBracket)
        {
            var candidate = trimmed[firstBracket..(lastBracket + 1)];
            if (TryDeserializeStructured<T>(candidate, out result))
            {
                return result;
            }
        }

        return null;
    }

    private static bool TryDeserializeStructured<T>(string text, out T result) where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.String)
            {
                var inner = document.RootElement.GetString();
                if (!string.IsNullOrWhiteSpace(inner))
                {
                    var unwrapped = JsonSerializer.Deserialize<T>(inner, PromptJson);
                    if (unwrapped is not null)
                    {
                        result = unwrapped;
                        return true;
                    }
                }
            }
            else
            {
                var parsed = JsonSerializer.Deserialize<T>(text, PromptJson);
                if (parsed is not null)
                {
                    result = parsed;
                    return true;
                }
            }
        }
        catch (JsonException)
        {
        }

        result = null!;
        return false;
    }

    private static List<GraphMessage> BuildKbMessages(
        IReadOnlyList<BusinessMemoryTurnRecord> priorTurns,
        OwnerConversationRequest request,
        IReadOnlyList<PromptImage> currentImages)
    {
        var messages = new List<GraphMessage>();
        foreach (var turn in priorTurns.OrderBy(item => item.Sequence))
        {
            var messageId = turn.ConversationMessageId?.ToString("D") ?? turn.ClientMessageId.ToString("D");
            messages.Add(new GraphMessage(
                messageId,
                "owner",
                turn.Text ?? string.Empty,
                turn.Transcript,
                turn.CreatedAt,
                turn.Images.Select(image => image.MediaId.ToString("D")).ToArray(),
                null,
                [],
                false));
            if (!string.IsNullOrWhiteSpace(turn.Reply))
            {
                messages.Add(new GraphMessage(
                    turn.ReplyMessageId?.ToString("D") ?? messageId + ":reply",
                    "assistant",
                    turn.Reply,
                    null,
                    turn.CreatedAt,
                    [],
                    null,
                    [],
                    false));
            }
        }

        messages.Add(new GraphMessage(
            request.ClientMessageId.ToString("D"),
            "owner",
            request.Text ?? string.Empty,
            null,
            DateTimeOffset.UtcNow,
            request.Images.Select(image => image.MediaId.ToString("D")).ToArray(),
            null,
            currentImages,
            true));
        return messages;
    }

    private static List<ChatMessage> BuildNodeMessages(ConversationView view)
    {
        var messages = new List<ChatMessage>(view.Messages.Count + 1);
        if (!string.IsNullOrWhiteSpace(view.CompactionSummary) ||
            view.Pending.Length > 0 ||
            view.Notices is { Count: > 0 } ||
            view.Context is not null)
        {
            messages.Add(new ChatMessage(
                ChatRole.User,
                "<conversation_memory>\n" + JsonSerializer.Serialize(new
                {
                    compactionSummary = view.CompactionSummary,
                    pendingClarifications = view.Pending,
                    notices = view.Notices,
                    channelContext = view.Context
                }, PromptJson) + "\n</conversation_memory>"));
        }

        foreach (var message in view.Messages)
        {
            var header = new StringBuilder();
            header.Append("[messageId=").Append(message.MessageId).Append(']');
            if (message.MediaIds.Count > 0)
            {
                header.Append("[mediaIds=")
                    .Append(string.Join(',', message.MediaIds))
                    .Append(']');
            }

            if (message.Transcript is not null)
            {
                header.Append("[transcript=").Append(message.Transcript.Length).Append(" chars]");
            }

            var contents = new List<AIContent>
            {
                new TextContent(header + "\n" + message.Text)
            };
            foreach (var image in message.Images)
            {
                contents.Add(new DataContent(image.Bytes, image.ContentType) { Name = image.Label });
            }

            var role = message.Speaker == "assistant" || message.Speaker == "page"
                ? ChatRole.Assistant
                : ChatRole.User;
            messages.Add(new ChatMessage(role, contents));
        }

        return messages;
    }

    private static ChatMessage BuildUserMessage(string text, IReadOnlyList<PromptImage> images)
    {
        var contents = new List<AIContent> { new TextContent(text) };
        foreach (var image in images)
        {
            contents.Add(new DataContent(image.Bytes, image.ContentType) { Name = image.Label });
        }

        return new ChatMessage(ChatRole.User, contents);
    }

    private static PendingClarification[] ParsePendingClarifications(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var clarifications = new List<PendingClarification>();
            foreach (var root in document.RootElement.EnumerateArray())
            {
                if (!root.TryGetProperty("sourceTurnId", out var turn) ||
                    !Guid.TryParse(turn.GetString(), out var sourceTurnId))
                {
                    continue;
                }

                var sourceIdentity = root.TryGetProperty("sourceIdentity", out var source)
                    ? source.GetString()
                    : null;
                var questionText = root.TryGetProperty("questionText", out var question)
                    ? question.GetString()
                    : null;
                var capabilities = root.TryGetProperty("capabilities", out var caps) && caps.ValueKind == JsonValueKind.Array
                    ? caps.EnumerateArray().Select(item => item.GetString() ?? string.Empty).Where(item => item.Length > 0).ToArray()
                    : [];
                var missingFields = root.TryGetProperty("missingFields", out var missing) && missing.ValueKind == JsonValueKind.Array
                    ? missing.EnumerateArray().Select(item => item.GetString() ?? string.Empty).Where(item => item.Length > 0).ToArray()
                    : [];
                var relatedItemIds = root.TryGetProperty("relatedItemIds", out var related) &&
                                     related.ValueKind == JsonValueKind.Array
                    ? related.EnumerateArray()
                        .Select(item => Guid.TryParse(item.GetString(), out var itemId) ? itemId : Guid.Empty)
                        .Where(itemId => itemId != Guid.Empty)
                        .Distinct()
                        .ToArray()
                    : [];
                clarifications.Add(new PendingClarification(
                    sourceTurnId,
                    sourceIdentity,
                    questionText,
                    capabilities,
                    missingFields,
                    relatedItemIds));
            }

            return clarifications.ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string ClassifyFailure(Exception exception)
    {
        if (exception is ConversationModelException modelException)
        {
            return modelException.Code;
        }

        if (exception is AiInputCapacityException or NodeCapacityException)
        {
            return "business.input_capacity";
        }

        if (exception is BusinessMemoryConflictException)
        {
            return "business.conversation_conflict";
        }

        if (exception is PersonalizationConfigurationException or PersonalizationValidationException)
        {
            return "business.configuration_missing";
        }

        var classification = AiFailureClassifier.Classify(exception);
        return classification.Category switch
        {
            AiFailureCategory.AllocationExhausted => "business.quota_exhausted",
            AiFailureCategory.RateLimited => "business.rate_limited",
            AiFailureCategory.InputCapacity => "business.input_capacity",
            AiFailureCategory.OutputIncomplete => "business.output_incomplete",
            AiFailureCategory.InvalidInput => "business.capability_unavailable",
            AiFailureCategory.Conflict => "business.conversation_conflict",
            _ => "business.provider_unavailable"
        };
    }

    private static string MapNodeFailure(NodeFailure? failure)
    {
        var category = failure?.Category?.Trim().ToLowerInvariant();
        return category switch
        {
            "allocation_exhausted" => "business.quota_exhausted",
            "rate_limited" => "business.rate_limited",
            "input_capacity" => "business.input_capacity",
            "output_incomplete" => "business.output_incomplete",
            "invalid_input" => "business.capability_unavailable",
            "conflict" => "business.conversation_conflict",
            _ => "business.provider_unavailable"
        };
    }

    private static ConversationModelException InvalidModel(string message) =>
        new("business.invalid_model_response", message);

    private void LogSafeFailure(
        string flow,
        Guid tenantId,
        string resourceId,
        string code,
        Exception exception)
    {
        var classification = AiFailureClassifier.Classify(exception);
        LogConversationFailed(
            loggerFactory.CreateLogger("Vitreum.Admin.ConversationCore"),
            flow,
            tenantId.ToString("D"),
            resourceId,
            code,
            classification,
            exception);
    }

    private static OwnerConversationOutcome ToOutcome(BusinessMemoryCommitResult result) =>
        new(
            result.Head,
            result.Turn,
            result.Turn.MemoryChanged,
            result.Replayed,
            result.Turn.ErrorCode,
            result.Turn.ErrorCode is null ? 0 : FailureStatus(result.Turn.ErrorCode));

    private static int FailureStatus(string code) => code switch
    {
        "business.rate_limited" => 429,
        "business.invalid_model_response" => 502,
        "business.output_incomplete" => 502,
        "business.input_capacity" => 400,
        "business.conversation_conflict" => 409,
        "business.validation_error" => 400,
        _ => 503
    };

    private static void ValidateOwnerRequest(OwnerConversationRequest request)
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

        if (string.IsNullOrWhiteSpace(request.Text) && request.Images.Count == 0)
        {
            throw new BusinessMemoryValidationException("A message requires text or an image.");
        }

        if (request.Images.Any(image =>
                image.MediaId == Guid.Empty ||
                image.Bytes.Length == 0 ||
                !NormalizeContentType(image.ContentType).StartsWith("image/", StringComparison.Ordinal)))
        {
            throw new BusinessMemoryValidationException(
                "Every image requires an identifier, supported image type and bytes.");
        }
    }

    private static string NormalizeContentType(string contentType)
    {
        var separator = contentType.IndexOf(';');
        return (separator < 0 ? contentType : contentType[..separator]).Trim().ToLowerInvariant();
    }

    private sealed record KbTurnPlan(
        string? Reply,
        string? ErrorCode,
        string? ReadStamp,
        IReadOnlyList<IBusinessMemoryChange>? Changes,
        BusinessMemoryCompactionUpdate? Compaction,
        IReadOnlyList<PersonalizationPatch>? SettingsPatches,
        BusinessMemoryTurnResult? Result,
        IReadOnlyList<string>? PendingCapabilities,
        IReadOnlyList<string>? PendingMissingFields,
        bool ClearPending,
        string? ClearPendingSourceIdentity = null,
        Guid? ClearPendingSourceTurnId = null,
        IReadOnlyList<Guid>? PendingRelatedItemIds = null)
    {
        public static KbTurnPlan Failed(string code, string? readStamp) =>
            new(null, code, readStamp, null, null, null, null, null, null, false, null, null);
    }

    private sealed record PromptImage(
        string MediaId,
        string ContentType,
        byte[] Bytes,
        string Label);

    private sealed record GraphMessage(
        string MessageId,
        string Speaker,
        string Text,
        string? Transcript,
        DateTimeOffset? OccurredAt,
        IReadOnlyList<string> MediaIds,
        IReadOnlyList<ChannelConversationMedia>? Media,
        IReadOnlyList<PromptImage> Images,
        bool IsCurrent);

    private sealed record ConversationView(
        string ChannelKey,
        bool IsKbChat,
        string? CompactionSummary,
        IReadOnlyList<GraphMessage> Messages,
        IReadOnlyList<PromptImage> Images,
        PendingClarification[] Pending,
        IReadOnlyList<string>? Notices = null,
        ChannelGraphContext? Context = null);

    private sealed record PendingClarification(
        Guid SourceTurnId,
        string? SourceIdentity,
        string? QuestionText,
        IReadOnlyList<string> Capabilities,
        IReadOnlyList<string> MissingFields,
        IReadOnlyList<Guid> RelatedItemIds);

    private sealed record ExecutedCapability(
        int Ordinal,
        string Capability,
        SelectedNodeResult Result,
        IReadOnlyList<string> ResultReferences);

    private sealed record CompactedHistory(string Summary, long ThroughSequence);

    private sealed record CompactionSource(
        string MessageId,
        string Speaker,
        string? TextField,
        int? Start,
        int? End,
        string Text,
        string? Transcript,
        IReadOnlyList<Guid> MediaIds);

    private sealed class ConversationModelException(
        string code,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        internal string Code { get; } = code;
    }

    private sealed class NodeCapacityException : Exception
    {
    }
}
