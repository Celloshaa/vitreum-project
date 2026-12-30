using System.Text;
using System.Text.Json;
using System.Reflection;
using Microsoft.Extensions.AI;
using Vitreum.AI;
using Vitreum.Knowledge;

namespace Vitreum.Admin;

public sealed partial class ConversationCore
{
    private async Task<KnowledgeNodeOutput> RunKnowledgeNodeAsync(
        Guid tenantId,
        Guid? ownerId,
        string resourceId,
        string capability,
        ConversationView view,
        PersonalizationSnapshot policy,
        IReadOnlySet<Guid>? authorizedMedia,
        CancellationToken cancellationToken,
        IReadOnlyCollection<Guid>? forcedPendingItemIds = null)
    {
        var allowUpdate = string.Equals(capability, ConversationCapabilities.KnowledgeUpdate, StringComparison.Ordinal);
        var allowHandoff = ownerId is null &&
                           (capability is ConversationCapabilities.KnowledgeAnswer or ConversationCapabilities.Handoff) &&
                           policy.AllowedCapabilities.Contains(PersonalizationCapabilities.Handoff, StringComparer.Ordinal);
        var requirements = new AiChatRequirements(
            RequiresText: true,
            RequiresStructuredJson: true,
            ImageCount: view.Images.Count);
        var resolved = chatClients.Resolve(
            allowUpdate ? AiChatActions.KnowledgeUpdate : AiChatActions.KnowledgeRead,
            requirements);
        var state = new KnowledgeNodeState(
            this,
            tenantId,
            ownerId,
            resourceId,
            view,
            resolved,
            allowUpdate,
            allowHandoff,
            requireHandoff: string.Equals(capability, ConversationCapabilities.Handoff, StringComparison.Ordinal),
            authorizedMedia,
            forcedPendingItemIds,
            cancellationToken);
        var searchTool = AIFunctionFactory.Create(
            typeof(KnowledgeNodeState).GetMethod(
                nameof(KnowledgeNodeState.StartSearchAsync),
                BindingFlags.Instance | BindingFlags.Public)!,
            state,
            "search_memory",
            policy.OperatorInstruction(PersonalizationInstructionKeys.ToolPrefix + "search_memory"),
            PromptJson);
        var continuationTool = AIFunctionFactory.Create(
            typeof(KnowledgeNodeState).GetMethod(
                nameof(KnowledgeNodeState.ContinueSearchAsync),
                BindingFlags.Instance | BindingFlags.Public)!,
            state,
            "continue_memory_search",
            "Read the next candidate page only when a material request facet still lacks evidence. Submit exactly one judgment for every candidate of the preceding page.",
            PromptJson);
        var tools = new List<AITool> { searchTool, continuationTool };
        var completionTool = CreateCompletionTool(state.Complete,
            "Finish with the grounded result and exact last-page judgments after addressing every request facet.", view.IsKbChat);
        if (capability != ConversationCapabilities.Handoff)
        {
            tools.Add(completionTool);
        }
        if (allowUpdate)
        {
            tools.Add(AIFunctionFactory.Create(
                typeof(KnowledgeNodeState).GetMethod(
                    nameof(KnowledgeNodeState.ApplyMemoryChangeAsync),
                    BindingFlags.Instance | BindingFlags.Public)!,
                state,
                "apply_memory_change",
                policy.OperatorInstruction(PersonalizationInstructionKeys.ToolPrefix + "apply_memory_change"),
                PromptJson));
        }

        if (allowHandoff)
        {
            tools.Add(AIFunctionFactory.Create(
                typeof(KnowledgeNodeState).GetMethod(
                    nameof(KnowledgeNodeState.RequestHandoff),
                    BindingFlags.Instance | BindingFlags.Public)!,
                state,
                "request_handoff",
                "Terminal operation: submit reason, grounded contact responseText, evidenceIds and every last-page judgment. No further model turn follows.\n" +
                policy.OperatorInstruction(PersonalizationInstructionKeys.ToolPrefix + "request_handoff") + "\n" +
                (capability == ConversationCapabilities.Handoff
                    ? string.Empty
                    : policy.EffectiveInstruction(PersonalizationInstructionKeys.Handoff)),
                PromptJson));
        }

        var instructions = string.Equals(capability, ConversationCapabilities.Handoff, StringComparison.Ordinal)
            ? BuildHandoffInstructions(policy)
            : BuildKnowledgeInstructions(policy, allowUpdate);
        var flow = string.Equals(capability, ConversationCapabilities.Handoff, StringComparison.Ordinal)
            ? "conversation.handoff"
            : allowUpdate
                ? "conversation.knowledge_update"
                : "conversation.knowledge_read";
        try
        {
            var (result, _) = await RunStructuredAsync<SelectedNodeResult>(
                resolved,
                instructions,
                BuildNodeMessages(view),
                tools,
                state.MediaInjector,
                policy.OperatorInstruction(PersonalizationInstructionKeys.CandidateMedia),
                flow,
                tenantId,
                ownerId,
                resourceId,
                cancellationToken,
                configureToolOptions: options =>
                {
                    // The native invocation loop receives only legal transitions, not every tool at every turn.
                    options.Tools = !state.HasSearched
                        ? [searchTool]
                        : state.HasCompletedAction
                            ? [completionTool]
                            : tools.Where(tool => tool != searchTool &&
                                (tool != continuationTool || state.HasMoreCandidates)).ToList();
                    options.ToolMode = !state.HasSearched
                        ? ChatToolMode.RequireSpecific("search_memory")
                        : ChatToolMode.RequireAny;
                    options.AllowMultipleToolCalls = false;
                },
                completedToolResult: () => state.CompletedResult);
            return new KnowledgeNodeOutput(
                result,
                state.StagedChanges,
                state.ChangeReferences,
                state.AcceptedRelevantIds(),
                state.RelatedItemIds(),
                state.HandoffReason);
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
        catch (ConversationModelException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var classification = AiFailureClassifier.Classify(exception, resolved.Profile.Provider);
            if (classification.IsInputCapacity)
            {
                throw new NodeCapacityException();
            }

            LogSafeFailure(
                flow,
                tenantId,
                resourceId,
                "node_failed",
                exception);
            return KnowledgeNodeOutput.Failed(ToNodeFailure(classification), MapNodeFailure(ToNodeFailure(classification)));
        }
    }

    private async Task<SettingsNodeOutput> RunSettingsNodeAsync(
        Guid tenantId,
        Guid ownerId,
        string resourceId,
        ConversationView view,
        PersonalizationSnapshot policy,
        CancellationToken cancellationToken)
    {
        var current = await personalizations.ReadAsync(tenantId, ownerId, cancellationToken);
        var requirements = new AiChatRequirements(
            RequiresText: true,
            RequiresStructuredJson: true,
            ImageCount: view.Images.Count);
        var resolved = chatClients.Resolve(AiChatActions.Settings, requirements);
        var state = new SettingsNodeState(current, policy);
        var tool = AIFunctionFactory.Create(
            typeof(SettingsNodeState).GetMethod(
                nameof(SettingsNodeState.ApplySettingsAsync),
                BindingFlags.Instance | BindingFlags.Public)!,
            state,
            new AIFunctionFactoryOptions
            {
                Name = "apply_settings",
                Description = policy.OperatorInstruction(PersonalizationInstructionKeys.ToolPrefix + "apply_settings"),
                SerializerOptions = PromptJson,
                JsonSchemaCreateOptions = new AIJsonSchemaCreateOptions
                {
                    TransformSchemaNode = (context, schema) =>
                    {
                        if (context.DeclaringType == typeof(SettingsChangeInput) && context.PropertyInfo?.Name == "field")
                        {
                            schema["enum"] = JsonSerializer.SerializeToNode(SettingsNodeState.AllowedFields, PromptJson);
                        }
                        return schema;
                    }
                }
            });
        var completionTool = CreateCompletionTool(state.Complete,
            "Finish with the actual settings result or necessary clarification.", view.IsKbChat);
        var instructions = policy.ComposeReplyInstructions(PersonalizationInstructionKeys.Settings) + "\n" + SelectedNodeResultContract;
        var context = JsonSerializer.Serialize(new
        {
            responseInstruction = current.ResponseInstruction,
            toneKey = current.ToneKey,
            toneText = current.ToneText,
            warmth = current.Warmth,
            enthusiasm = current.Enthusiasm,
            headersAndLists = current.HeadersAndLists,
            emoji = current.Emoji,
            tones = current.Tones.Select(tone => new { key = tone.Key, text = tone.Text }),
            channels = current.Channels.Select(channel => new
            {
                channelKey = channel.ChannelKey,
                responsePolicy = channel.ResponsePolicy,
                toneKey = channel.ToneKey,
                effectiveToneKey = channel.EffectiveToneKey
            }),
            nodeInstructions = current.NodeInstructions.Select(node => new
            {
                nodeKey = node.NodeKey,
                overrideText = node.OverrideText
            })
        }, PromptJson);
        var messages = BuildNodeMessages(view)
            .Concat([new ChatMessage(ChatRole.User, "<current_settings>\n" + context + "\n</current_settings>")])
            .ToArray();
        try
        {
            var (result, _) = await RunStructuredAsync<SelectedNodeResult>(
                resolved,
                instructions,
                messages,
                [tool, completionTool],
                null,
                null,
                "conversation.settings",
                tenantId,
                ownerId,
                resourceId,
                cancellationToken,
                configureToolOptions: options =>
                {
                    options.Tools = state.Patch is null ? [tool, completionTool] : [completionTool];
                },
                completedToolResult: () => state.CompletedResult);
            return new SettingsNodeOutput(
                result,
                state.Patch,
                state.ResultReferences);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (BusinessMemoryConflictException)
        {
            throw;
        }
        catch (ConversationModelException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var classification = AiFailureClassifier.Classify(exception, resolved.Profile.Provider);
            LogSafeFailure("conversation.settings", tenantId, resourceId, "node_failed", exception);
            var failure = ToNodeFailure(classification);
            return SettingsNodeOutput.Failed(
                new SelectedNodeResult { Outcome = SelectedNodeOutcomes.Failed, Failure = failure },
                MapNodeFailure(failure));
        }
    }

    private async Task<NodeResponse> RunResponseNodeAsync(
        Guid tenantId,
        Guid? ownerId,
        string resourceId,
        ConversationView view,
        PersonalizationSnapshot policy,
        IReadOnlyList<ExecutedCapability> executed,
        IReadOnlyList<string> unresolvedFields,
        ActionNeedDecision? decision,
        CancellationToken cancellationToken,
        bool pendingClarificationAmbiguous = false)
    {
        var requirements = new AiChatRequirements(
            RequiresText: true,
            RequiresStructuredJson: true,
            ImageCount: view.Images.Count);
        var resolved = chatClients.Resolve(AiChatActions.Response, requirements);
        var instructions = policy.ComposeReplyInstructions(PersonalizationInstructionKeys.Response);
        var results = executed.Select(item => new
        {
            ordinal = item.Ordinal,
            capability = item.Capability,
            outcome = item.Result.Outcome,
            response = item.Result.Response,
            missingFields = item.Result.MissingFields,
            failure = item.Result.Failure,
            resultReferences = item.ResultReferences
        }).ToArray();
        var resultsPayload = new
        {
            pendingRelation = decision?.PendingRelation,
            pendingClarificationAmbiguous,
            results,
            unresolvedFields
        };
        var messages = BuildNodeMessages(view)
            .Concat([new ChatMessage(
                ChatRole.User,
                "<node_results>\n" + JsonSerializer.Serialize(resultsPayload, PromptJson) + "\n</node_results>")])
            .ToArray();
        var (response, _) = await RunStructuredAsync<NodeResponse>(
            resolved,
            instructions,
            messages,
            null,
            null,
            null,
            "conversation.response",
            tenantId,
            ownerId,
            resourceId,
            cancellationToken);
        ValidateNodeResponse(response);
        return response;
    }

    private static string BuildKnowledgeInstructions(
        PersonalizationSnapshot policy,
        bool allowUpdate)
    {
        var builder = new StringBuilder();
        AppendKnowledgeWorkflowInstructions(builder);
        builder.AppendLine(SelectedNodeResultContract);
        builder.Append(policy.ComposeReplyInstructions(
            allowUpdate
                ? PersonalizationInstructionKeys.KnowledgeUpdate
                : PersonalizationInstructionKeys.KnowledgeRead));
        return builder.ToString().TrimEnd();
    }

    private static string BuildHandoffInstructions(PersonalizationSnapshot policy)
    {
        var builder = new StringBuilder();
        AppendKnowledgeWorkflowInstructions(builder);
        builder.AppendLine(
            "Complete this node with request_handoff: supply one concise reason, a non-empty grounded responseText for the contact, evidenceIds and lastPageJudgments for the most recent candidate page. The backend validates and returns that response after accepting the handoff; do not generate a separate final result.");
        builder.Append(policy.ComposeReplyInstructions(PersonalizationInstructionKeys.Handoff));
        return builder.ToString().TrimEnd();
    }

    private static void AppendKnowledgeWorkflowInstructions(StringBuilder builder)
    {
        builder.AppendLine(
            "Start with search_memory(query). Use continue_memory_search only while a material request facet lacks evidence: hasMore is availability, not an obligation. Only offered tools are legal.");
        builder.AppendLine(
            "Each continuation submits previousJudgments for exactly the preceding page. Complete with lastPageJudgments for exactly the most recent page: one {itemId, relevance: relevant|irrelevant|uncertain} per candidate, copying IDs verbatim. Use [] for an empty page; judgments already accepted by apply_memory_change may be omitted. Completion tools return the validated result directly; do not generate a separate final reply.");
    }

    private static void ValidateNodeResponse(NodeResponse? response)
    {
        if (response is null)
        {
            return;
        }

        var disposition = response.Disposition;
        if (!NodeResponseDispositions.IsKnown(disposition))
        {
            throw InvalidModel("A node response used an unknown disposition.");
        }

        response.Disposition = disposition;
        if (disposition == NodeResponseDispositions.NoReply)
        {
            if (!string.IsNullOrWhiteSpace(response.Text))
            {
                throw InvalidModel("A no_reply response cannot carry reply text.");
            }

            response.Text = null;
            return;
        }

        if (string.IsNullOrWhiteSpace(response.Text))
        {
            throw InvalidModel("An answer or clarification response requires reply text.");
        }

        response.Text = response.Text.Trim();
    }

    private static NodeFailure ToNodeFailure(AiFailureClassification classification) =>
        new()
        {
            Category = classification.Category.ToString().ToLowerSnakeCase(),
            Certainty = classification.EffectCertainty == AiEffectCertainty.UnknownEffect ? "unknown" : "known",
            Recovery = classification.Recovery
        };

    private static NodeFailure ToNodeFailure(ConversationModelException exception) =>
        new()
        {
            Category = exception.Code == "business.output_incomplete" ? "output_incomplete" : "invalid_input",
            Certainty = "known",
            Recovery = exception.Code == "business.output_incomplete" ? "retry_incomplete_output" : "none"
        };

    private sealed class KnowledgeNodeState(
        ConversationCore core,
        Guid tenantId,
        Guid? ownerId,
        string resourceId,
        ConversationView view,
        ResolvedAiChatClient resolved,
        bool allowUpdate,
        bool allowHandoff,
        bool requireHandoff,
        IReadOnlySet<Guid>? authorizedMedia,
        IReadOnlyCollection<Guid>? forcedPendingItemIds,
        CancellationToken cancellationToken)
    {
        private readonly Guid[] _forcedPendingItemIds = (forcedPendingItemIds ?? [])
            .Where(itemId => itemId != Guid.Empty)
            .Distinct()
            .ToArray();
        private readonly List<BusinessMemoryActiveItem> _delivered = [];
        private readonly Dictionary<Guid, BusinessMemoryActiveItem> _deliveredById = new();
        private readonly Dictionary<Guid, string> _judged = new();
        private List<BusinessMemoryActiveItem> _lastPageItems = [];
        private float[]? _queryVector;
        private BusinessMemoryCandidateCursor? _cursor;
        private bool _searched;
        private bool _hasMore;
        private bool _stale;
        private bool _conflict;
        private int _pageNumber;
        private string? _readStamp;
        private Exception? _fatal;
        private List<string> _changeReferences = [];
        private string? _appliedSignature;
        private string? _handoffReason;
        private readonly List<IBusinessMemoryChange> _changes = [];

        public KnowledgeMediaInjector MediaInjector { get; } = new(view.Images.Count, resolved.Profile.Input.MaxImages);
        public IReadOnlyList<IBusinessMemoryChange> StagedChanges => _changes;
        public IReadOnlyList<string> ChangeReferences => _changeReferences;
        public string? HandoffReason => _handoffReason;
        public SelectedNodeResult? CompletedResult { get; private set; }
        public bool HasSearched => _searched;
        public bool HasMoreCandidates => _hasMore;
        public bool HasCompletedAction => _appliedSignature is not null || _handoffReason is not null;

        public Guid[] AcceptedRelevantIds() =>
            _judged.Where(pair => pair.Value == SearchRelevance.Relevant)
                .Select(pair => pair.Key)
                .ToArray();

        public Guid[] RelatedItemIds() =>
            _judged.Where(pair => pair.Value is SearchRelevance.Relevant or SearchRelevance.Uncertain)
                .Select(pair => pair.Key)
                .ToArray();

        public async Task<string> StartSearchAsync(string query)
        {
            if (_fatal is not null)
            {
                return RejectTool("search_failed");
            }

            try
            {
                if (_searched)
                {
                    return RejectTool("search_already_started");
                }

                if (string.IsNullOrWhiteSpace(query))
                {
                    return RejectTool("query_required");
                }

                using var scope = core.AiContext.Begin(ownerId is Guid owner
                    ? VitreumAiExecutionContext.User(tenantId, owner, "conversation.search_memory",
                        AiLogicalModels.EmbeddingPrimary, resourceId: resourceId, correlationId: resourceId,
                        cachePolicy: AiCachePolicy.None)
                    : VitreumAiExecutionContext.System(tenantId, "conversation.search_memory",
                        AiLogicalModels.EmbeddingPrimary, resourceId: resourceId, correlationId: resourceId,
                        cachePolicy: AiCachePolicy.None));
                _queryVector = await EmbedQueryAsync(query.Trim());
                var page = await core.MemoryStore.ReadCandidatePageAsync(
                        tenantId,
                        _queryVector,
                        BusinessMemoryStore.EmbeddingProfile(core.Options),
                        _forcedPendingItemIds,
                        null,
                        1,
                        cancellationToken);
                _searched = true;
                _readStamp = page.ReadStamp;
                _cursor = page.LastCursor;
                _hasMore = page.HasMore;
                _pageNumber = 1;
                return await PageResultAsync(page.Items);
            }
            catch (Exception exception) when (exception is not ConversationModelException && !cancellationToken.IsCancellationRequested)
            {
                _fatal = exception;
                core.LogSafeFailure("conversation.search_memory", tenantId, resourceId, "search_failed", exception);
                return RejectTool("search_failed");
            }
        }

        public async Task<string> ContinueSearchAsync(SearchMemoryJudgment[] previousJudgments)
        {
            if (_fatal is not null)
            {
                return RejectTool("search_failed");
            }

            try
            {
                if (!_searched)
                {
                    return RejectTool("search_required");
                }

                if (!ValidateAndRecordJudgments(previousJudgments, _lastPageItems))
                {
                    return RejectPageJudgments();
                }

                if (!_hasMore || _cursor is null || _queryVector is null)
                {
                    _lastPageItems = [];
                    _pageNumber++;
                    return Json(new SearchMemoryPageResult
                    {
                        Page = _pageNumber,
                        Candidates = [],
                        HasMore = false
                    });
                }

                var requestedCount = Math.Max(1, _delivered.Count);
                var next = await core.MemoryStore.ReadCandidatePageAsync(
                    tenantId,
                    _queryVector,
                    BusinessMemoryStore.EmbeddingProfile(core.Options),
                    [],
                    _cursor,
                    requestedCount,
                    cancellationToken);
                if (!string.Equals(next.ReadStamp, _readStamp, StringComparison.Ordinal))
                {
                    _stale = true;
                    return RejectTool("stale_read_stamp");
                }

                _cursor = next.LastCursor;
                _hasMore = next.HasMore;
                _pageNumber++;
                return await PageResultAsync(next.Items);
            }
            catch (Exception exception) when (exception is not ConversationModelException && !cancellationToken.IsCancellationRequested)
            {
                _fatal = exception;
                core.LogSafeFailure("conversation.search_memory", tenantId, resourceId, "search_failed", exception);
                return RejectTool("search_failed");
            }
        }

        public async Task<string> ApplyMemoryChangeAsync(
            SearchMemoryJudgment[]? lastPageJudgments,
            MemoryChangeInput[]? changes)
        {
            if (!allowUpdate)
            {
                return RejectTool("not_authorized");
            }

            if (_fatal is not null)
            {
                return RejectTool("search_failed");
            }

            if (_conflict)
            {
                return RejectTool("changed_after_completed_step");
            }

            if (!_searched)
            {
                return RejectTool("search_required");
            }

            if (lastPageJudgments is not null)
            {
                if (!ValidateAndRecordJudgments(lastPageJudgments, _lastPageItems))
                {
                    return RejectPageJudgments();
                }
            }
            else if (_lastPageItems.Any(item => !_judged.ContainsKey(item.ItemId)))
            {
                return RejectTool("judgments_required");
            }

            if (changes is not { Length: > 0 })
            {
                return RejectTool("changes_required");
            }

            var signature = JsonSerializer.Serialize(changes, PromptJson);
            if (_appliedSignature is not null)
            {
                if (string.Equals(_appliedSignature, signature, StringComparison.Ordinal))
                {
                    return AckJson();
                }

                _conflict = true;
                return RejectTool("changed_after_completed_step");
            }

            try
            {
                var validation = ValidateChanges(changes, out var normalized);
                if (validation is not null)
                {
                    return RejectTool(validation);
                }

                var statements = normalized
                    .Where(item => item.Operation != MemoryChangeOperations.Remove &&
                                   !(item.Operation == MemoryChangeOperations.Update &&
                                     _deliveredById.TryGetValue(item.ItemId, out var delivered) &&
                                     string.Equals(delivered.Statement, item.Statement, StringComparison.Ordinal)))
                    .Select(item => item.Statement!)
                    .ToArray();
                var embeddings = new Dictionary<int, float[]>();
                if (statements.Length > 0)
                {
                    if (ownerId is null)
                    {
                        using var system = core.AiContext.Begin(VitreumAiExecutionContext.System(
                            tenantId,
                            "conversation.apply_memory_change",
                            AiLogicalModels.EmbeddingPrimary,
                            resourceId: resourceId,
                            correlationId: resourceId,
                            cachePolicy: AiCachePolicy.Exact));
                        embeddings = await EmbedStatementsAsync(statements);
                    }
                    else
                    {
                        using var user = core.AiContext.Begin(VitreumAiExecutionContext.User(
                            tenantId,
                            ownerId.Value,
                            "conversation.apply_memory_change",
                            AiLogicalModels.EmbeddingPrimary,
                            resourceId: resourceId,
                            correlationId: resourceId,
                            cachePolicy: AiCachePolicy.Exact));
                        embeddings = await EmbedStatementsAsync(statements);
                    }
                }

                var profile = BusinessMemoryStore.EmbeddingProfile(core.Options);
                var pending = new List<IBusinessMemoryChange>();
                var references = new List<string>();
                var statementIndex = 0;
                foreach (var item in normalized)
                {
                    switch (item.Operation)
                    {
                        case MemoryChangeOperations.Create:
                            pending.Add(new BusinessMemoryCreate(
                                item.Statement!,
                                embeddings[statementIndex++],
                                profile,
                                item.MediaIds));
                            references.Add("knowledge:create");
                            break;
                        case MemoryChangeOperations.Update:
                            var unchanged = _deliveredById.TryGetValue(item.ItemId, out var delivered) &&
                                            string.Equals(
                                                delivered.Statement,
                                                item.Statement,
                                                StringComparison.Ordinal);
                            pending.Add(new BusinessMemoryUpdate(
                                item.ItemId,
                                item.Statement!,
                                unchanged ? null : embeddings[statementIndex++],
                                profile,
                                item.MediaIds));
                            references.Add("knowledge:update:" + item.ItemId.ToString("N"));
                            break;
                        case MemoryChangeOperations.Remove:
                            pending.Add(new BusinessMemoryRemove(item.ItemId));
                            references.Add("knowledge:remove:" + item.ItemId.ToString("N"));
                            break;
                    }
                }

                _changes.Clear();
                _changes.AddRange(pending);
                _changeReferences = references;
                _appliedSignature = signature;
                return AckJson();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (ConversationModelException)
            {
                throw;
            }
            catch (Exception exception)
            {
                _fatal = exception;
                core.LogSafeFailure("conversation.apply_memory_change", tenantId, resourceId, "apply_failed", exception);
                return RejectTool("apply_failed");
            }
        }

        public string RequestHandoff(
            string reason,
            string responseText,
            Guid[] evidenceIds,
            SearchMemoryJudgment[] lastPageJudgments)
        {
            ArgumentNullException.ThrowIfNull(evidenceIds);
            ArgumentNullException.ThrowIfNull(lastPageJudgments);
            if (!allowHandoff)
            {
                return RejectTool("not_authorized");
            }

            if (_fatal is not null)
            {
                return RejectTool("handoff_failed");
            }

            if (!_searched)
            {
                return RejectTool("search_required");
            }

            var normalized = reason?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return RejectTool("reason_required");
            }

            if (string.IsNullOrWhiteSpace(responseText))
            {
                return RejectTool("response_required");
            }

            if (_handoffReason is not null)
            {
                return string.Equals(_handoffReason, normalized, StringComparison.Ordinal)
                    ? AckJson()
                    : RejectTool("changed_after_completed_step");
            }

            _handoffReason = normalized;
            var completed = new SelectedNodeResult
            {
                Outcome = SelectedNodeOutcomes.Succeeded,
                Response = new NodeResponse
                {
                    Disposition = NodeResponseDispositions.Answer,
                    Text = responseText.Trim(),
                    EvidenceIds = evidenceIds.ToList(),
                    ResultReferences = []
                },
                LastPageJudgments = lastPageJudgments.ToList()
            };
            Complete(completed);
            return AckJson();
        }

        public void Complete(SelectedNodeResult result)
        {
            CompleteResult(result);
            CompletedResult = result;
        }

        public void CompleteResult(SelectedNodeResult result)
        {
            if (_fatal is not null)
            {
                throw _fatal;
            }

            if (_stale)
            {
                throw new BusinessMemoryConflictException(
                    "Business knowledge changed while this request was reading candidates.");
            }

            if (_conflict)
            {
                throw InvalidModel("Knowledge node attempted conflicting changes under a completed step.");
            }

            if (!_searched)
            {
                throw InvalidModel("A knowledge node must call search_memory before returning a result.");
            }

            if (requireHandoff && _handoffReason is null)
            {
                throw InvalidModel("A handoff node must call request_handoff before returning a result.");
            }

            var outcome = result.Outcome;
            if (!SelectedNodeOutcomes.IsKnown(outcome))
            {
                throw InvalidModel("A knowledge node returned an unknown outcome.");
            }

            result.Outcome = outcome;
            if (result.LastPageJudgments is { Count: > 0 } finalJudgments)
            {
                if (!ValidateAndRecordJudgments(finalJudgments.ToArray(), _lastPageItems))
                {
                    throw InvalidModel("Knowledge node returned last-page judgments that do not match the last candidate page.");
                }
            }

            if (_lastPageItems.Any(item => !_judged.ContainsKey(item.ItemId)))
            {
                throw InvalidModel("Knowledge node did not judge every item of the last candidate page.");
            }

            result.LastPageJudgments = _lastPageItems
                .Select(item => new SearchMemoryJudgment
                {
                    ItemId = item.ItemId,
                    Relevance = _judged[item.ItemId]
                })
                .ToList();

            ValidateNodeResponse(result.Response);
            var accepted = AcceptedRelevantIds().ToHashSet();
            if (result.Response?.EvidenceIds is { Count: > 0 } citedEvidence)
            {
                result.Response.EvidenceIds = citedEvidence
                    .Where(accepted.Contains)
                    .Distinct()
                    .ToList();
            }

            if (_changes.Count > 0 &&
                (outcome != SelectedNodeOutcomes.Succeeded ||
                 result.Response is null ||
                 result.Response.Disposition == NodeResponseDispositions.Clarify ||
                 result.Response.Disposition == NodeResponseDispositions.NoReply))
            {
                throw InvalidModel("Applied knowledge changes require a succeeded answer response.");
            }

            if (allowUpdate &&
                outcome == SelectedNodeOutcomes.Succeeded &&
                _changes.Count == 0)
            {
                throw InvalidModel("A successful knowledge update must apply at least one typed change or return no_op.");
            }

            if (outcome is SelectedNodeOutcomes.Succeeded or SelectedNodeOutcomes.NoOp && result.Response is null)
            {
                throw InvalidModel("A succeeded or no_op knowledge result requires a response.");
            }
        }

        private async Task<float[]> EmbedQueryAsync(string query)
        {
            var embedding = await core.QueryEmbeddings.GenerateVectorAsync(
                query,
                cancellationToken: cancellationToken);
            return embedding.ToArray();
        }

        private async Task<Dictionary<int, float[]>> EmbedStatementsAsync(string[] statements)
        {
            var generated = await core.ApprovedEmbeddings.GenerateAsync(
                statements,
                cancellationToken: cancellationToken);
            var vectors = generated.ToArray();
            if (vectors.Length != statements.Length)
            {
                throw new ConversationModelException(
                    "business.embedding_failed",
                    "The embedding provider returned an incomplete batch.");
            }

            var result = new Dictionary<int, float[]>();
            for (var index = 0; index < vectors.Length; index++)
            {
                var vector = vectors[index].Vector.ToArray();
                if (vector.Length != core.Options.EmbeddingDimensions)
                {
                    throw new ConversationModelException(
                        "business.embedding_failed",
                        "The embedding provider returned an incompatible vector dimension.");
                }

                result[index] = vector;
            }

            return result;
        }

        private async Task<string> PageResultAsync(IReadOnlyList<BusinessMemoryActiveItem> items)
        {
            _lastPageItems = items.ToList();
            foreach (var item in items)
            {
                if (!_deliveredById.ContainsKey(item.ItemId))
                {
                    _deliveredById[item.ItemId] = item;
                    _delivered.Add(item);
                }
            }

            var attached = await QueueCandidateMediaAsync(items);
            return Json(new SearchMemoryPageResult
            {
                Page = _pageNumber,
                Candidates = items.Select(item => new SearchMemoryCandidateResult
                {
                    ItemId = item.ItemId,
                    Statement = item.Statement,
                    UpdatedAt = item.UpdatedAt,
                    OriginOwnerId = item.OriginOwnerId,
                    OriginClientMessageId = item.OriginClientMessageId,
                    LegacyKind = item.LegacyKind,
                    LegacyKey = item.LegacyKey,
                    LegacyEffectiveFrom = item.LegacyEffectiveFrom,
                    LegacyEffectiveUntil = item.LegacyEffectiveUntil,
                    LegacyStatus = item.LegacyStatus,
                    LegacySourceName = item.LegacySourceName,
                    LegacySourceUri = item.LegacySourceUri,
                    MediaIds = item.Images.Select(image => image.MediaId).ToList()
                }).ToList(),
                HasMore = _hasMore,
                ImagesAttached = attached,
                ImageOverflow = MediaInjector.LastOverflow
            });
        }

        private async Task<List<Guid>> QueueCandidateMediaAsync(IReadOnlyList<BusinessMemoryActiveItem> items)
        {
            var mediaIds = items
                .SelectMany(item => item.Images.Select(image => image.MediaId))
                .Distinct()
                .ToArray();
            var attached = new List<Guid>();
            if (mediaIds.Length == 0)
            {
                MediaInjector.Queue([], false);
                return attached;
            }

            var media = await core.MemoryStore.ReadActiveReferenceMediaBatchAsync(
                tenantId,
                mediaIds,
                cancellationToken);
            var images = new List<PromptImage>();
            foreach (var item in items)
            {
                foreach (var reference in item.Images)
                {
                    if (!media.TryGetValue(reference.MediaId, out var content))
                    {
                        continue;
                    }

                    var label = $"knowledge:{item.ItemId:D}:{reference.MediaId:D}";
                    if (!MediaInjector.TryAttach(label))
                    {
                        continue;
                    }

                    images.Add(new PromptImage(
                        reference.MediaId.ToString("D"),
                        NormalizeContentType(content.ContentType),
                        content.Bytes,
                        label));
                    attached.Add(reference.MediaId);
                }
            }

            MediaInjector.Queue(images, images.Count < mediaIds.Length);
            return attached;
        }

        private bool ValidateAndRecordJudgments(
            SearchMemoryJudgment[]? judgments,
            List<BusinessMemoryActiveItem> page)
        {
            var provided = judgments ?? [];
            if (provided.Length != page.Count)
            {
                return false;
            }

            var expected = page.Select(item => item.ItemId).ToHashSet();
            var seen = new HashSet<Guid>();
            foreach (var judgment in provided)
            {
                if (judgment is null || !expected.Contains(judgment.ItemId) || !seen.Add(judgment.ItemId))
                {
                    return false;
                }

                if (!SearchRelevance.IsKnown(judgment.Relevance?.Trim().ToLowerInvariant()))
                {
                    return false;
                }
            }

            foreach (var judgment in provided)
            {
                _judged[judgment.ItemId] = judgment.Relevance!.Trim().ToLowerInvariant();
            }

            return true;
        }

        private string? ValidateChanges(
            MemoryChangeInput[] changes,
            out List<ValidatedChange> normalized)
        {
            normalized = [];
            var referencedItems = new HashSet<Guid>();
            var authorized = new HashSet<Guid>(authorizedMedia ?? new HashSet<Guid>());
            foreach (var item in _deliveredById.Values)
            {
                foreach (var image in item.Images)
                {
                    authorized.Add(image.MediaId);
                }
            }

            foreach (var change in changes)
            {
                if (change is null)
                {
                    return "invalid_change";
                }

                var operation = change.Operation?.Trim().ToLowerInvariant();
                if (!MemoryChangeOperations.IsKnown(operation))
                {
                    return "invalid_operation";
                }

                if (!ValidateMedia(change.MediaIds, authorized))
                {
                    return "invalid_media";
                }

                switch (operation)
                {
                    case MemoryChangeOperations.Create:
                        if (change.ItemId is not null || string.IsNullOrWhiteSpace(change.Statement))
                        {
                            return "invalid_create";
                        }

                        normalized.Add(new ValidatedChange(
                            MemoryChangeOperations.Create,
                            Guid.Empty,
                            change.Statement.Trim(),
                            (change.MediaIds ?? []).Distinct().ToArray()));
                        break;
                    case MemoryChangeOperations.Update:
                        if (change.ItemId is not Guid updateId ||
                            updateId == Guid.Empty ||
                            !referencedItems.Add(updateId) ||
                            !_deliveredById.TryGetValue(updateId, out var updateItem) ||
                            _judged.GetValueOrDefault(updateId) != SearchRelevance.Relevant ||
                            string.IsNullOrWhiteSpace(change.Statement))
                        {
                            return "invalid_update";
                        }

                        normalized.Add(new ValidatedChange(
                            MemoryChangeOperations.Update,
                            updateId,
                            change.Statement.Trim(),
                            change.MediaIds is null
                                ? updateItem.Images.Select(image => image.MediaId).Distinct().ToArray()
                                : change.MediaIds.Distinct().ToArray()));
                        break;
                    case MemoryChangeOperations.Remove:
                        if (change.ItemId is not Guid removeId ||
                            removeId == Guid.Empty ||
                            !referencedItems.Add(removeId) ||
                            !_deliveredById.ContainsKey(removeId) ||
                            _judged.GetValueOrDefault(removeId) != SearchRelevance.Relevant ||
                            !string.IsNullOrWhiteSpace(change.Statement) ||
                            change.MediaIds is { Count: > 0 })
                        {
                            return "invalid_remove";
                        }

                        normalized.Add(new ValidatedChange(
                            MemoryChangeOperations.Remove,
                            removeId,
                            null,
                            []));
                        break;
                }
            }

            return normalized.Count > 0 ? null : "changes_required";
        }

        private static bool ValidateMedia(List<Guid>? mediaIds, HashSet<Guid> authorized)
        {
            if (mediaIds is null)
            {
                return true;
            }

            var distinct = mediaIds.Distinct().ToArray();
            return distinct.Length == mediaIds.Count &&
                   distinct.All(id => id != Guid.Empty && authorized.Contains(id));
        }

        private static string AckJson()
        {
            return Json(new { applied = true });
        }

        private static string RejectTool(string code) =>
            throw InvalidModel("Knowledge tool rejected the operation: " + code);

        private static string RejectPageJudgments() => RejectTool("invalid_page_judgments");

        private static string Json(object value) =>
            JsonSerializer.Serialize(value, PromptJson);

        private sealed record ValidatedChange(
            string Operation,
            Guid ItemId,
            string? Statement,
            IReadOnlyList<Guid> MediaIds);
    }

    private sealed class SettingsNodeState(
        PersonalizationView current,
        PersonalizationSnapshot policy)
    {
        public static IReadOnlyList<string> AllowedFields { get; } =
        [
            "responseInstruction", "toneKey", "toneText", "warmth", "enthusiasm", "headersAndLists", "emoji",
            .. PersonalizationNodeRegistry.UserEditableKeys.Select(key => "node." + key),
            .. PersonalizationChannelRegistry.All.SelectMany(channel => new[]
            {
                "channel." + channel.ChannelKey + ".responsePolicy",
                "channel." + channel.ChannelKey + ".toneKey",
                "channel." + channel.ChannelKey + ".allowedCapabilities"
            })
        ];
        private PersonalizationPatch? _patch;
        private string? _signature;
        private List<string> _fields = [];

        public PersonalizationPatch? Patch => _patch;
        public SelectedNodeResult? CompletedResult { get; private set; }
        public IReadOnlyList<string> ResultReferences => _fields.Select(name => "settings:" + name).ToArray();

        public void Complete(SelectedNodeResult result)
        {
            CompleteResult(result);
            CompletedResult = result;
        }

        public Task<string> ApplySettingsAsync(SettingsChangeInput[]? changes)
        {
            if (changes is not { Length: > 0 })
            {
                return Task.FromResult(RejectTool("changes_required"));
            }

            var signature = JsonSerializer.Serialize(changes, PromptJson);
            if (_patch is not null)
            {
                return Task.FromResult(string.Equals(signature, _signature, StringComparison.Ordinal)
                    ? Json(new { applied = true, fields = _fields })
                    : RejectTool("changed_after_completed_step"));
            }

            var error = BuildPatch(changes, out var patch, out var fields);
            if (error is not null)
            {
                return Task.FromResult(RejectTool(error));
            }

            _patch = patch;
            _fields = fields;
            _signature = signature;
            var updated = policy.ApplyPatch(patch);
            return Task.FromResult(Json(new
            {
                applied = true,
                fields,
                responsePolicy = updated.ChannelResponsePolicy,
                tone = updated.ChannelToneText ?? updated.ToneText,
                responseInstruction = updated.ResponseInstruction,
                warmth = updated.Warmth,
                enthusiasm = updated.Enthusiasm,
                headersAndLists = updated.HeadersAndLists,
                emoji = updated.Emoji
            }));
        }

        public void CompleteResult(SelectedNodeResult result)
        {
            var outcome = result.Outcome;
            if (!SelectedNodeOutcomes.IsKnown(outcome))
            {
                throw new ConversationModelException(
                    "business.invalid_model_response",
                    "Settings node returned an unknown outcome.");
            }

            result.Outcome = outcome;
            ValidateNodeResponse(result.Response);
            if (_patch is not null &&
                (outcome != SelectedNodeOutcomes.Succeeded ||
                 result.Response is null ||
                 result.Response.Disposition != NodeResponseDispositions.Answer))
            {
                throw new ConversationModelException(
                    "business.invalid_model_response",
                    "Applied settings require a succeeded answer response.");
            }

            if (outcome == SelectedNodeOutcomes.Succeeded && _patch is null)
            {
                throw new ConversationModelException(
                    "business.invalid_model_response",
                    "A successful settings result must call apply_settings or return no_op.");
            }
        }

        private string? BuildPatch(
            SettingsChangeInput[] changes,
            out PersonalizationPatch patch,
            out List<string> fields)
        {
            fields = [];
            var seenFields = new HashSet<string>(StringComparer.Ordinal);
            var responseInstructionSpecified = false;
            string? responseInstruction = null;
            var toneKeySpecified = false;
            string? toneKey = null;
            var toneTextSpecified = false;
            string? toneText = null;
            var warmthSpecified = false;
            string? warmth = null;
            var enthusiasmSpecified = false;
            string? enthusiasm = null;
            var headersSpecified = false;
            string? headers = null;
            var emojiSpecified = false;
            string? emoji = null;
            var nodeInstructions = new Dictionary<string, string?>(StringComparer.Ordinal);
            var channelPatches = new Dictionary<string, ChannelDraft>(StringComparer.Ordinal);
            foreach (var change in changes)
            {
                var field = change?.Field?.Trim();
                if (string.IsNullOrWhiteSpace(field) || !seenFields.Add(field))
                {
                    patch = new PersonalizationPatch();
                    return "invalid_field";
                }

                var value = change!.Value?.Trim();

                switch (field)
                {
                    case "responseInstruction":
                        responseInstructionSpecified = true;
                        responseInstruction = value;
                        break;
                    case "toneKey":
                        if (!ValidateTone(value))
                        {
                            patch = new PersonalizationPatch();
                            return "invalid_tone";
                        }

                        toneKeySpecified = true;
                        toneKey = value;
                        break;
                    case "toneText":
                        var targetTone = toneKeySpecified && toneKey is not null
                            ? toneKey
                            : current.ToneKey;
                        if (!ValidateTone(targetTone))
                        {
                            patch = new PersonalizationPatch();
                            return "invalid_tone";
                        }

                        toneTextSpecified = true;
                        toneText = value;
                        break;
                    case "warmth":
                        warmthSpecified = true;
                        warmth = value;
                        break;
                    case "enthusiasm":
                        enthusiasmSpecified = true;
                        enthusiasm = value;
                        break;
                    case "headersAndLists":
                        headersSpecified = true;
                        headers = value;
                        break;
                    case "emoji":
                        emojiSpecified = true;
                        emoji = value;
                        break;
                    default:
                        if (field.StartsWith("node.", StringComparison.Ordinal))
                        {
                            var nodeKey = field["node.".Length..];
                            if (!PersonalizationNodeRegistry.IsUserEditable(nodeKey))
                            {
                                patch = new PersonalizationPatch();
                                return "node_not_editable";
                            }

                            nodeInstructions[nodeKey] = value;
                            break;
                        }

                        if (field.StartsWith("channel.", StringComparison.Ordinal) &&
                            (field.EndsWith(".responsePolicy", StringComparison.Ordinal) ||
                             field.EndsWith(".toneKey", StringComparison.Ordinal) ||
                             field.EndsWith(".allowedCapabilities", StringComparison.Ordinal)))
                        {
                            var isPolicy = field.EndsWith(".responsePolicy", StringComparison.Ordinal);
                            var isTone = field.EndsWith(".toneKey", StringComparison.Ordinal);
                            var isAllowed = field.EndsWith(".allowedCapabilities", StringComparison.Ordinal);
                            var suffixLength = isPolicy
                                ? ".responsePolicy".Length
                                : isTone
                                    ? ".toneKey".Length
                                    : ".allowedCapabilities".Length;
                            var channelKey = field["channel.".Length..^suffixLength];
                            var registration = PersonalizationChannelRegistry.Find(channelKey);
                            if (registration is null)
                            {
                                patch = new PersonalizationPatch();
                                return "invalid_channel";
                            }

                            if (isTone && !ValidateTone(value))
                            {
                                patch = new PersonalizationPatch();
                                return "invalid_tone";
                            }

                            if (!channelPatches.TryGetValue(channelKey, out var draft))
                            {
                                draft = new ChannelDraft(channelKey);
                                channelPatches[channelKey] = draft;
                            }

                            if (isPolicy)
                            {
                                draft.ResponsePolicySpecified = true;
                                draft.ResponsePolicy = value;
                            }
                            else if (isTone)
                            {
                                draft.ToneKeySpecified = true;
                                draft.ToneKey = value;
                            }
                            else if (isAllowed)
                            {
                                if (change.Values is null)
                                {
                                    patch = new PersonalizationPatch();
                                    return "invalid_capability";
                                }

                                var capabilities = new List<string>();
                                foreach (var requestedCapability in change.Values)
                                {
                                    var normalizedCapability = requestedCapability?.Trim();
                                    if (string.IsNullOrWhiteSpace(normalizedCapability) ||
                                        !PersonalizationCapabilities.IsKnown(normalizedCapability) ||
                                        !registration.ServerCapabilities.Contains(normalizedCapability, StringComparer.Ordinal))
                                    {
                                        patch = new PersonalizationPatch();
                                        return "invalid_capability";
                                    }

                                    if (!capabilities.Contains(normalizedCapability, StringComparer.Ordinal))
                                    {
                                        capabilities.Add(normalizedCapability);
                                    }
                                }

                                draft.AllowedCapabilitiesSpecified = true;
                                draft.AllowedCapabilities = capabilities;
                            }

                            break;
                        }

                        patch = new PersonalizationPatch();
                        return "invalid_field";
                }

                fields.Add(field);
            }

            if (fields.Count == 0)
            {
                patch = new PersonalizationPatch();
                return "changes_required";
            }

            patch = new PersonalizationPatch
            {
                ResponseInstructionSpecified = responseInstructionSpecified,
                ResponseInstruction = responseInstruction,
                ToneKeySpecified = toneKeySpecified,
                ToneKey = toneKey,
                ToneTextSpecified = toneTextSpecified,
                ToneText = toneText,
                WarmthSpecified = warmthSpecified,
                Warmth = warmth,
                EnthusiasmSpecified = enthusiasmSpecified,
                Enthusiasm = enthusiasm,
                HeadersAndListsSpecified = headersSpecified,
                HeadersAndLists = headers,
                EmojiSpecified = emojiSpecified,
                Emoji = emoji,
                Channels = channelPatches.Values.Select(item => new PersonalizationChannelPatch
                {
                    ChannelKey = item.ChannelKey,
                    ResponsePolicySpecified = item.ResponsePolicySpecified,
                    ResponsePolicy = item.ResponsePolicy,
                    ToneKeySpecified = item.ToneKeySpecified,
                    ToneKey = item.ToneKey,
                    AllowedCapabilitiesSpecified = item.AllowedCapabilitiesSpecified,
                    AllowedCapabilities = item.AllowedCapabilities
                }).ToArray(),
                NodeInstructions = nodeInstructions.Count > 0 ? nodeInstructions : null
            };
            return null;
        }

        private bool ValidateTone(string? toneKey) =>
            toneKey is null || current.Tones.Any(tone => string.Equals(tone.Key, toneKey, StringComparison.Ordinal));

        private static string RejectTool(string code) =>
            throw InvalidModel("Settings tool rejected the operation: " + code);

        private static string Json(object value) =>
            JsonSerializer.Serialize(value, PromptJson);

        private sealed class ChannelDraft(string channelKey)
        {
            public string ChannelKey { get; } = channelKey;
            public bool ResponsePolicySpecified { get; set; }
            public string? ResponsePolicy { get; set; }
            public bool ToneKeySpecified { get; set; }
            public string? ToneKey { get; set; }
            public bool AllowedCapabilitiesSpecified { get; set; }
            public IReadOnlyList<string>? AllowedCapabilities { get; set; }
        }
    }

    private sealed record KnowledgeNodeOutput(
        SelectedNodeResult Result,
        IReadOnlyList<IBusinessMemoryChange> Changes,
        IReadOnlyList<string> ChangeReferences,
        IReadOnlyList<Guid> AcceptedEvidenceIds,
        IReadOnlyList<Guid> RelatedItemIds,
        string? HandoffReason)
    {
        public IReadOnlyList<string> ResultReferences => Result.Response?.ResultReferences ?? [];

        public static KnowledgeNodeOutput Failed(NodeFailure failure, string mappedCode) =>
            new(
                new SelectedNodeResult
                {
                    Outcome = SelectedNodeOutcomes.Failed,
                    Failure = failure
                },
                [],
                [],
                [],
                [],
                null);
    }

    private sealed record SettingsNodeOutput(
        SelectedNodeResult Result,
        PersonalizationPatch? Patch,
        IReadOnlyList<string> ResultReferences)
    {
        public static SettingsNodeOutput Failed(SelectedNodeResult result, string mappedCode) =>
            new(result, null, []);
    }

    private sealed class KnowledgeMediaInjector(int alreadyAttachedImages, int? maxImages)
    {
        private readonly object _gate = new();
        private readonly HashSet<string> _attached = new(StringComparer.Ordinal);
        private List<PromptImage> _pending = [];
        private bool _overflow;

        public bool LastOverflow
        {
            get { lock (_gate) { return _overflow; } }
        }

        public bool TryAttach(string label)
        {
            lock (_gate)
            {
                if (_attached.Contains(label))
                {
                    return false;
                }

                if (maxImages is int max && alreadyAttachedImages + _attached.Count >= max)
                {
                    _overflow = true;
                    return false;
                }

                _attached.Add(label);
                return true;
            }
        }

        public void Queue(IReadOnlyList<PromptImage> images, bool overflow)
        {
            lock (_gate)
            {
                _pending = images.ToList();
                _overflow |= overflow;
            }
        }

        public List<PromptImage> Peek()
        {
            lock (_gate)
            {
                return _pending.ToList();
            }
        }
    }

    private sealed class MediaInjectingChatClient(
        IChatClient inner,
        KnowledgeMediaInjector injector,
        string instruction) : DelegatingChatClient(inner)
    {
        public override async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            var pending = injector.Peek();
            if (pending.Count > 0)
            {
                var contents = new List<AIContent>
                {
                    new TextContent("<knowledge_candidate_images>\n" + instruction + "\n</knowledge_candidate_images>")
                };
                foreach (var image in pending)
                {
                    contents.Add(new DataContent(image.Bytes, image.ContentType) { Name = image.Label });
                }

                list.Add(new ChatMessage(ChatRole.User, contents));
            }

            return await base.GetResponseAsync(list, options, cancellationToken).ConfigureAwait(false);
        }
    }
}

internal static class ConversationFailureExtensions
{
    public static string ToLowerSnakeCase(this string value)
    {
        var builder = new StringBuilder(value.Length + 4);
        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];
            if (char.IsUpper(current))
            {
                if (index > 0)
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(current));
            }
            else
            {
                builder.Append(current);
            }
        }

        return builder.ToString();
    }
}
