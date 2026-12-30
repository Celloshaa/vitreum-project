using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Agents.AI.Compaction;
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
    System.Threading.Channels.Channel<KbCompactionRequest> compactionQueue,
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
        "Finish with complete_result(result), not a separate text/JSON reply. Use succeeded for a handled request, awaiting_input for a necessary clarification, no_op when no change is needed. A succeeded or no_op result must include a nonempty response (answer or clarify; no_reply only when silence is required). A successful write must use its operation tool first; a terminal request_handoff already completes the node.";
    private static readonly AIJsonSchemaCreateOptions KbResponseSchemaOptions = new()
    {
        TransformSchemaNode = (context, schema) =>
        {
            if (context.DeclaringType == typeof(NodeResponse))
            {
                if (context.PropertyInfo?.Name == "disposition")
                {
                    schema["type"] = "string";
                    schema["enum"] = JsonSerializer.SerializeToNode(
                        new[] { NodeResponseDispositions.Answer, NodeResponseDispositions.Clarify }, PromptJson);
                }
                else if (context.PropertyInfo?.Name == "text")
                {
                    schema["type"] = "string";
                    schema["minLength"] = 1;
                    schema["description"] = "Nonempty reply to the knowledge-repository user.";
                }
            }
            return schema;
        }
    };

    private static AIFunction CreateCompletionTool(Action<SelectedNodeResult> complete, string description, bool kbChat) =>
        AIFunctionFactory.Create(complete, new AIFunctionFactoryOptions
        {
            Name = "complete_result",
            Description = description,
            SerializerOptions = PromptJson,
            JsonSchemaCreateOptions = kbChat ? KbResponseSchemaOptions : null
        });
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
        if (!commit.Replayed && plan.ErrorCode is null && plan.ScheduleCompaction)
        {
            compactionQueue.Writer.TryWrite(new KbCompactionRequest(
                request.TenantId, request.OwnerId, request.ClientMessageId));
        }
        return ToOutcome(commit);
    }

    private async Task<KbTurnPlan> PlanKbTurnAsync(
        OwnerConversationRequest request,
        BusinessMemoryConversationSnapshot snapshot,
        PersonalizationSnapshot policy,
        CancellationToken cancellationToken)
    {
        var currentImages = request.Images.Select(image => new PromptImage(
            image.MediaId.ToString("D"), NormalizeContentType(image.ContentType), image.Bytes,
            $"current:{image.MediaId:D}")).ToList();
        var pending = ParsePendingClarifications(snapshot.PendingState);
        var messages = BuildKbMessages(snapshot.Turns, request, currentImages);
        var view = new ConversationView(PersonalizationChannelRegistry.KbChatKey, true,
            snapshot.CompactionSummary, messages, currentImages, pending);
        var (decision, response) = await RunActionNeedAsync(request.TenantId, request.OwnerId,
            request.ClientMessageId.ToString("N"), policy, view, cancellationToken);
        ValidateActionNeedDecision(decision, messages, isKbChat: true, pending);
        LogActionNeedObserved(loggerFactory.CreateLogger("Vitreum.Admin.ConversationCore"),
            request.TenantId.ToString("D"), response.ModelId, response.ResponseId,
            response.Usage?.InputTokenCount, currentImages.Count, null);
        var plan = await ExecuteKbGraphAsync(request, snapshot, policy, view, decision,
            compaction: null, pending, cancellationToken);
        return plan with { ScheduleCompaction = response.Usage?.InputTokenCount >= 5000 };
    }

    internal async Task CompactKbHistoryInBackgroundAsync(
        KbCompactionRequest job, CancellationToken cancellationToken)
    {
        var snapshot = await conversationStore.ReadSnapshotAsync(job.TenantId, job.OwnerId, cancellationToken);
        var boundary = snapshot.CompactedThroughSequence ?? 0;
        var turns = snapshot.Turns.Where(turn => turn.Sequence > boundary).ToArray();
        if (turns.Length == 0) return;
        var summaryLimit = await personalizations.ResolveChatHistoryTokenLimitAsync(job.OwnerId, cancellationToken);
        var request = new OwnerConversationRequest(job.TenantId, job.OwnerId, job.RequestId, snapshot.Head, null, []);
        var compacted = await CompactKbHistoryAsync(request, turns, snapshot.CompactionSummary,
            summaryLimit, cancellationToken);
        await conversationStore.PublishKbCompactionAsync(job.TenantId, job.OwnerId,
            boundary, compacted.ThroughSequence, compacted.Summary, cancellationToken);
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
        // This node selects capabilities; execution instructions belong to those
        // nodes and otherwise compete with its classification-only contract.
        builder.AppendLine("- knowledge_answer (K1): Retrieve stored business facts needed beyond the supplied conversation. Recalling supplied conversation text or media alone needs no repository lookup.");
        builder.AppendLine("- knowledge_update (K2): Add, correct, or remove the user's business knowledge.");
        builder.AppendLine("- calendar (C): Read Calendar status or manage calendar events.");
        builder.AppendLine("- settings (S): Change tone, instructions, or personalization settings.");
        if (!isKbChat && policy.AllowedCapabilities.Contains(PersonalizationCapabilities.Handoff, StringComparer.Ordinal))
        {
            builder.AppendLine("- handoff (H): " + policy.EffectiveInstruction(PersonalizationInstructionKeys.Handoff));
        }

        builder.AppendLine("</capabilities>");
        builder.AppendLine("Select each capability only when the message actually requires it: K1 when answering depends on the business's own knowledge; K2 when the Vitreum user asks to add, correct, or remove knowledge; C for calendar operations; S for settings changes; H only when the user's handoff instruction applies. Pure greetings, thanks, or social messages select none.");
        builder.AppendLine("K1 searches the knowledge base for a normal answer; H is only for an explicit referral required by the user's own handoff instruction, never as a fallback for an ordinary question.");
        builder.AppendLine("Each occurrence capability must be exactly one of the short codes listed above (K1, K2, C, S, or H when handoff is available); capability booleans must match the occurrences.");
        builder.AppendLine("Each occurrence's dependsOn array contains zero-based indices of earlier occurrences only (each index must be less than that occurrence's own index); never include its own index, a later index, or a negative index, and use [] when there is no dependency.");
        builder.AppendLine("Use unresolved only when a genuinely ambiguous reference, order, or scope prevents identifying the requested operation. Missing business facts or availability that a selected node must look up are not unresolved user meaning: dispatch K1 for an understood business question even when its answer is not yet in the conversation. Preserve independent answerable requests when another request genuinely needs clarification.");
        builder.AppendLine("Each unresolved occurrence must be an existing zero-based index in occurrences. When the message is too ambiguous to identify any capability, return all capability booleans false with occurrences=[] and unresolved=[]; the responder can ask what the user means from the original message. Never invent an occurrence or refer to ordinal 0 when occurrences is empty.");
        builder.AppendLine("<source_references>");
        builder.AppendLine("Each occurrence sourceRefs entry must cite an actual messageId from conversation_context. For a text or transcript span, include messageId, textField (text|transcript), and both start and end UTF-16 half-open offsets (start inclusive, end exclusive) within that text; use textLength or transcriptLength for an entire message span. For a whole-message or media-only reference, include messageId (and mediaIds belonging to that message when relevant) and omit textField, start, and end. Never include start or end without textField, never cite an unknown messageId, and never include mediaIds from another message.");
        builder.AppendLine("</source_references>");
        return builder.ToString().TrimEnd();
    }

    private static ChatMessage BuildActionNeedMessage(
        ConversationView view,
        PersonalizationSnapshot policy)
    {
        var sourceMessages = view.Messages.Select(message => new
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
        }).ToArray();
        var context = new
        {
            channelKey = view.ChannelKey,
            isKbChat = view.IsKbChat,
            compactionSummary = view.IsKbChat ? null : view.CompactionSummary,
            pendingClarifications = view.Pending,
            notices = view.Notices,
            channelContext = view.Context,
            channelPolicy = new
            {
                historyScope = policy.HistoryScope,
                allowedCapabilities = policy.AllowedCapabilities,
                responsePolicy = policy.ChannelResponsePolicy
            },
            messages = view.IsKbChat ? null : sourceMessages
        };
        var text = "<conversation_context>\n" +
                   JsonSerializer.Serialize(context, PromptJson);
        if (view.IsKbChat)
        {
            text += "\n" + BuildKbContextHeader(view.CompactionSummary) +
                    JsonSerializer.Serialize(sourceMessages.Where(message => !message.isCurrent), PromptJson) +
                    "\n</recent_conversation_turns>\n<current_user_message>\n" +
                    KbCurrentMessageInstruction + "\n" +
                    JsonSerializer.Serialize(sourceMessages.Single(message => message.isCurrent), PromptJson) +
                    "\n</current_user_message>";
        }

        text += "\n</conversation_context>";
        return BuildUserMessage(text, view.Images);
    }

    private const string KbCurrentMessageInstruction =
        "This is the user's new message in the same conversation.";

    private static string BuildKbContextHeader(string? summary) =>
        "<conversation_summary>\n" +
        "This is a summary compacted from earlier history in this same conversation. " +
        "Use it as background context for the recent turns below.\n" +
        (summary ?? string.Empty) + "\n</conversation_summary>\n" +
        "<recent_conversation_turns>\n" +
        "These are the last 10 completed turns of this same conversation: " +
        "10 user messages and 10 model replies, totaling 20 raw messages, in chronological order. " +
        "If fewer completed turns exist, all available turns are included. " +
        "Speaker roles and original wording are preserved. " +
        "If these recent messages explicitly correct information in the summary, follow the correction.\n";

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

    // The owner-approved native MAF compactor owns summarization and its prompt.
#pragma warning disable MAAI001
    private async Task<CompactedHistory> CompactKbHistoryAsync(
        OwnerConversationRequest request,
        IReadOnlyList<BusinessMemoryTurnRecord> priorTurns,
        string? previousSummary,
        int historyTokenLimit,
        CancellationToken cancellationToken)
    {
        var resolved = chatClients.Resolve(AiChatActions.Compaction,
            new AiChatRequirements(RequiresText: true));
        using var scope = aiContext.Begin(VitreumAiExecutionContext.User(
            request.TenantId, request.OwnerId, "kb_chat.compaction",
            AiLogicalModels.ChatPrimary,
            resourceId: request.ClientMessageId.ToString("N"),
            correlationId: request.ClientMessageId.ToString("N")));
        Exception? summarizationFailure = null;
        var client = new ChatClientBuilder(resolved.Client)
            .ConfigureOptions(options => options.MaxOutputTokens = historyTokenLimit)
            .Use(async (messages, options, inner, ct) =>
            {
                try
                {
                    // OpenRouter treats a trailing assistant message as a prefill.
                    // MAF supplies completed turns: start a new summarization response
                    // using its unchanged native instruction, not a continuation.
                    var summaryMessages = messages.ToList();
                    if (summaryMessages.LastOrDefault()?.Role == ChatRole.Assistant)
                    {
                        summaryMessages.Add(new ChatMessage(ChatRole.User,
                            SummarizationCompactionStrategy.DefaultSummarizationPrompt));
                    }
                    var response = await inner.GetResponseAsync(summaryMessages, options, ct);
                    EnsureCompleteResponse(response, historyTokenLimit);
                    if (string.IsNullOrWhiteSpace(response.Text))
                    {
                        throw InvalidModel("The native summarizer returned an empty summary.");
                    }
                    return response;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    summarizationFailure = exception;
                    throw;
                }
            }, getStreamingResponseFunc: null).Build();
        var messages = new List<ChatMessage>
        {
            new(ChatRole.User, JsonSerializer.Serialize(new
            {
                source = "stored_user_and_assistant_conversation_text",
                toolCallRecordsIncluded = false,
                note = "Tool-call records are omitted from this input and are not evidence that no tools were called; do not infer or claim whether tools were called or that no actions occurred unless the stored conversation text explicitly states it."
            }, PromptJson))
        };
        if (!string.IsNullOrWhiteSpace(previousSummary))
        {
            messages.Add(new ChatMessage(ChatRole.Assistant, previousSummary));
        }
        foreach (var turn in priorTurns.OrderBy(turn => turn.Sequence))
        {
            messages.Add(new ChatMessage(ChatRole.User, turn.Text ?? turn.Transcript ?? string.Empty));
            if (!string.IsNullOrWhiteSpace(turn.Reply))
            {
                messages.Add(new ChatMessage(ChatRole.Assistant, turn.Reply));
            }
        }
        var strategy = new Microsoft.Agents.AI.Compaction.SummarizationCompactionStrategy(
            client,
            Microsoft.Agents.AI.Compaction.CompactionTriggers.Always,
            minimumPreservedGroups: 0);
        var reduced = (await strategy.AsChatReducer().ReduceAsync(messages, cancellationToken)).ToArray();
        var summary = reduced.SingleOrDefault(message =>
            message.AdditionalProperties?.ContainsKey(
                Microsoft.Agents.AI.Compaction.CompactionMessageGroup.SummaryPropertyKey) == true);
        if (summary is null)
        {
            if (summarizationFailure is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(summarizationFailure).Throw();
            }
            throw InvalidModel("Native conversation summarization did not complete; stored history is unchanged.");
        }
        return new CompactedHistory(summary.Text, priorTurns.Max(turn => turn.Sequence));
    }
#pragma warning restore MAAI001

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
            ValidateNodeResponse(clarification);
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
                new BusinessMemoryTurnResult("awaiting_input", [], []),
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
            else if (result.Outcome is SelectedNodeOutcomes.AwaitingInput or SelectedNodeOutcomes.AwaitingAuthorization &&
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

        var disposition = finalResponse.Disposition;
        if (disposition == NodeResponseDispositions.NoReply)
        {
            throw InvalidModel("A KB turn requires a reply; no_reply cannot satisfy its persistence contract.");
        }
        var reply = finalResponse.Text!.Trim();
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
                    ? "awaiting_input"
                    : "succeeded",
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
        if (result.Outcome is not (SelectedNodeOutcomes.Succeeded or SelectedNodeOutcomes.NoOp or SelectedNodeOutcomes.AwaitingInput or SelectedNodeOutcomes.AwaitingAuthorization))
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
        int? maxOutputTokens = null,
        Action<ChatOptions>? configureToolOptions = null,
        Func<T?>? completedToolResult = null) where T : class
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
        if (hasTools)
        {
            // MEAI resets RequiredChatToolMode after each invocation. Reapply the stage's
            // native tool choice immediately before every provider generation.
            inner = new ChatClientBuilder(inner).ConfigureOptions(generationOptions =>
            {
                generationOptions.ToolMode = ChatToolMode.RequireAny;
                configureToolOptions?.Invoke(generationOptions);
            }).Build();
        }

        IChatClient client = hasTools
            ? new ChatClientBuilder(inner).UseFunctionInvocation(configure: invoking =>
            {
                // Native fail-fast policy: malformed tools must not buy another repair generation.
                invoking.MaximumConsecutiveErrorsPerRequest = 0;
                invoking.TerminateOnUnknownCalls = true;
                invoking.FunctionInvoker = async (context, token) =>
                {
                    var result = await context.Function.InvokeAsync(context.Arguments, token);
                    configureToolOptions?.Invoke(context.Options!);
                    context.Terminate = completedToolResult?.Invoke() is not null;
                    return result;
                };
            }).Build()
            : inner;
        var reasoning = resolved.Profile.ReasoningEffort is { } effort
            ? new ReasoningOptions { Effort = effort }
            : null;
        var kbResponse = ownerId.HasValue &&
            (typeof(T) == typeof(NodeResponse) || typeof(T) == typeof(SelectedNodeResult));
        var options = new ChatOptions
        {
            Instructions = kbResponse
                ? instructions + "\nThis is knowledge-repository chat: reply with answer or clarify and nonempty text. no_reply is only for external channels."
                : instructions,
            Tools = hasTools ? [.. tools!] : [],
            ToolMode = hasTools ? ChatToolMode.RequireAny : null,
            AllowMultipleToolCalls = hasTools ? false : null,
            MaxOutputTokens = maxOutputTokens,
            Reasoning = reasoning,
            ResponseFormat = hasTools ? null : kbResponse
                ? ChatResponseFormat.ForJsonSchema(AIJsonUtilities.CreateJsonSchema(typeof(T),
                    serializerOptions: PromptJson, inferenceOptions: KbResponseSchemaOptions), typeof(T).Name, string.Empty)
                : ChatResponseFormat.ForJsonSchema<T>(PromptJson, typeof(T).Name, string.Empty)
        };
        configureToolOptions?.Invoke(options);
        var response = await CallStructuredAsync(client, messages, options, resolved, cancellationToken);
        EnsureCompleteResponse(response, maxOutputTokens);

        if (completedToolResult?.Invoke() is { } completed)
        {
            return (completed, response);
        }

        if (hasTools)
        {
            throw InvalidModel("The model did not complete through an available terminal tool.");
        }

        var result = DeserializeStructuredResponse<T>(response);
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

    private static T? DeserializeStructuredResponse<T>(ChatResponse response) where T : class =>
        new ChatResponse<T>(response, PromptJson).TryGetResult(out var result) ? result : null;

    private static List<GraphMessage> BuildKbMessages(
        IReadOnlyList<BusinessMemoryTurnRecord> priorTurns,
        OwnerConversationRequest request,
        IReadOnlyList<PromptImage> currentImages)
    {
        var messages = new List<GraphMessage>();
        foreach (var turn in priorTurns
            .Where(item => !string.IsNullOrWhiteSpace(item.Reply))
            .OrderBy(item => item.Sequence)
            .TakeLast(10))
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
        if ((!view.IsKbChat && !string.IsNullOrWhiteSpace(view.CompactionSummary)) ||
            view.Pending.Length > 0 ||
            view.Notices is { Count: > 0 } ||
            view.Context is not null)
        {
            messages.Add(new ChatMessage(
                ChatRole.User,
                "<conversation_memory>\n" + JsonSerializer.Serialize(new
                {
                    compactionSummary = view.IsKbChat ? null : view.CompactionSummary,
                    pendingClarifications = view.Pending,
                    notices = view.Notices,
                    channelContext = view.Context
                }, PromptJson) + "\n</conversation_memory>"));
        }

        if (view.IsKbChat)
        {
            messages.Add(new ChatMessage(ChatRole.User, BuildKbContextHeader(view.CompactionSummary)));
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

            var messageText = header + "\n" + message.Text;
            if (view.IsKbChat && message.IsCurrent)
            {
                messageText = "</recent_conversation_turns>\n<current_user_message>\n" +
                    KbCurrentMessageInstruction + "\n" + messageText + "\n</current_user_message>";
            }

            var contents = new List<AIContent>
            {
                new TextContent(messageText)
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
        IReadOnlyList<Guid>? PendingRelatedItemIds = null,
        bool ScheduleCompaction = false)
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
