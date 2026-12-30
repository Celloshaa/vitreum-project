using System.Text.Json;
using Microsoft.Extensions.AI;
using Vitreum.AI;

namespace Vitreum.Admin;

public enum ConversationChannel
{
    DirectMessage,
    PublicComment
}

public sealed record ChannelConversationMedia(
    string MediaId,
    string Label,
    string? ContentType,
    byte[]? Bytes)
{
    public bool Available => Bytes is { Length: > 0 };
}

public sealed record ChannelConversationMessage(
    string MessageId,
    string Speaker,
    string Text,
    DateTimeOffset OccurredAt,
    IReadOnlyList<ChannelConversationMedia> Media,
    string? AuthorId = null);

public sealed record ChannelConversationRequest(
    Guid TenantId,
    Guid OwnerUserId,
    Guid AccountBindingId,
    ConversationChannel Channel,
    string ConversationId,
    string CustomerId,
    string MessageId,
    string? ReplyToMessageId,
    string Text,
    string? Referent,
    string? SourcePostText,
    IReadOnlyList<ChannelConversationMessage> History,
    IReadOnlyList<ChannelConversationMedia> CurrentMedia,
    IReadOnlyList<ChannelConversationMedia> SourceMedia,
    DateTimeOffset? SourcePostObservedAt = null,
    bool DryRun = false);

public sealed record ChannelDraftOutcome(string? Text, string? ErrorCode, string? HandoffReason = null);

public sealed record ChannelReplyOutcome(
    string? Text,
    bool NoReply,
    string? ErrorCode,
    string? HandoffReason = null);

public sealed partial class ConversationCore
{
    public Task<ChannelReplyOutcome> RunChannelGraphAsync(
        ChannelConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateChannelRequest(request, request.Channel);
        return RunChannelGraphCoreAsync(request, cancellationToken);
    }

    public async Task<ChannelDraftOutcome> RunDmDraftAsync(
        ChannelConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateChannelRequest(request, ConversationChannel.DirectMessage);
        var outcome = await RunChannelGraphCoreAsync(request, cancellationToken);
        if (outcome.ErrorCode is not null)
        {
            return new ChannelDraftOutcome(null, outcome.ErrorCode, outcome.HandoffReason);
        }

        if (outcome.NoReply || string.IsNullOrWhiteSpace(outcome.Text))
        {
            return new ChannelDraftOutcome(null, "business.no_reply", outcome.HandoffReason);
        }

        return new ChannelDraftOutcome(outcome.Text.Trim(), null, outcome.HandoffReason);
    }

    public async Task<ChannelReplyOutcome> RunCommentDecisionAsync(
        ChannelConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateChannelRequest(request, ConversationChannel.PublicComment);
        return await RunChannelGraphCoreAsync(request, cancellationToken);
    }

    private async Task<ChannelReplyOutcome> RunChannelGraphCoreAsync(
        ChannelConversationRequest request,
        CancellationToken cancellationToken)
    {
        var channelKey = request.Channel == ConversationChannel.DirectMessage
            ? PersonalizationChannelRegistry.InstagramDmKey
            : PersonalizationChannelRegistry.InstagramCommentKey;
        string? handoffReason = null;
        try
        {
            var policy = await personalizations.ReadPolicyAsync(
                request.TenantId,
                request.OwnerUserId,
                channelKey,
                cancellationToken);
            var view = BuildChannelView(request, policy);
            var (decision, a1Response) = await RunActionNeedAsync(
                request.TenantId,
                ownerId: null,
                request.MessageId,
                policy,
                view,
                cancellationToken);
            ValidateActionNeedDecision(decision, view.Messages, isKbChat: false, []);
            LogActionNeedObserved(
                loggerFactory.CreateLogger("Vitreum.Admin.ConversationCore"),
                request.TenantId.ToString("D"),
                a1Response.ModelId,
                a1Response.ResponseId,
                a1Response.Usage?.InputTokenCount,
                view.Images.Count,
                null);

            var occurrences = decision.Occurrences ?? [];
            var unresolved = (decision.Unresolved ?? [])
                .Select(item => item.Occurrence)
                .ToHashSet();
            var executed = new List<ExecutedCapability>();
            var pendingMissingFields = new List<string>();
            for (var index = 0; index < occurrences.Count; index++)
            {
                var occurrence = occurrences[index];
                var capability = occurrence.Capability!.Trim().ToUpperInvariant();
                if (unresolved.Contains(index))
                {
                    var marker = decision.Unresolved!.First(item => item.Occurrence == index);
                    executed.Add(new ExecutedCapability(
                        index,
                        capability,
                        new SelectedNodeResult
                        {
                            Outcome = SelectedNodeOutcomes.AwaitingInput,
                            Response = new NodeResponse { Disposition = NodeResponseDispositions.Clarify },
                            MissingFields = [marker.Kind ?? UnresolvedNeedKinds.Reference]
                        },
                        []));
                    pendingMissingFields.Add(marker.Kind ?? UnresolvedNeedKinds.Reference);
                    continue;
                }

                if ((occurrence.DependsOn ?? []).Any(dependency => !executed.Any(item =>
                        item.Ordinal == dependency && item.Result.Outcome is
                            SelectedNodeOutcomes.Succeeded or SelectedNodeOutcomes.NoOp)))
                {
                    executed.Add(new ExecutedCapability(index, capability,
                        new SelectedNodeResult
                        {
                            Outcome = SelectedNodeOutcomes.AwaitingInput,
                            Response = new NodeResponse { Disposition = NodeResponseDispositions.Clarify },
                            MissingFields = ["dependency"]
                        }, []));
                    pendingMissingFields.Add("order");
                    continue;
                }

                var externalAllowed = (capability is ConversationCapabilities.KnowledgeAnswer
                                      or ConversationCapabilities.Calendar
                                      or ConversationCapabilities.Handoff) &&
                                      IsCapabilityAllowed(capability, policy);
                if (!externalAllowed)
                {
                    executed.Add(new ExecutedCapability(
                        index,
                        capability,
                        new SelectedNodeResult
                        {
                            Outcome = SelectedNodeOutcomes.NoOp,
                            Failure = new NodeFailure
                            {
                                Category = "not_authorized",
                                Certainty = "known",
                                Recovery = "scope"
                            }
                        },
                        []));
                    continue;
                }

                if (capability == ConversationCapabilities.Calendar)
                {
                    if (request.DryRun)
                    {
                        executed.Add(new ExecutedCapability(
                            index,
                            capability,
                            new SelectedNodeResult
                            {
                                Outcome = SelectedNodeOutcomes.NoOp,
                                Response = new NodeResponse { Disposition = NodeResponseDispositions.Clarify },
                                Failure = new NodeFailure
                                {
                                    Category = "dry_run",
                                    Certainty = "known",
                                    Recovery = CalendarRecoveryActions.None
                                }
                            },
                            ["calendar:dry_run"]));
                        pendingMissingFields.Add("dry_run");
                        continue;
                    }

                    var calendarOutput = await RunCalendarNodeAsync(
                        new CalendarActor(
                            request.TenantId,
                            request.OwnerUserId,
                            IsOwner: false,
                            StepIndex: index,
                            Platform: "instagram",
                            BindingId: request.AccountBindingId,
                            CounterpartyNativeId: request.CustomerId,
                            InteractionType: request.Channel == ConversationChannel.DirectMessage ? "dm" : "comment",
                            ProviderMessageId: request.MessageId),
                        request.MessageId,
                        view,
                        policy,
                        cancellationToken);
                    if (calendarOutput.Result.Outcome is SelectedNodeOutcomes.Failed
                        or SelectedNodeOutcomes.Ambiguous
                        or SelectedNodeOutcomes.Cancelled)
                    {
                        return new ChannelReplyOutcome(
                            null,
                            false,
                            MapNodeFailure(calendarOutput.Result.Failure));
                    }

                    if (calendarOutput.Result.Outcome == SelectedNodeOutcomes.AwaitingInput &&
                        calendarOutput.Result.MissingFields is { Count: > 0 })
                    {
                        pendingMissingFields.AddRange(calendarOutput.Result.MissingFields);
                    }

                    executed.Add(new ExecutedCapability(
                        index,
                        capability,
                        calendarOutput.Result,
                        calendarOutput.ResultReferences));
                    continue;
                }

                var knowledge = await RunKnowledgeNodeAsync(
                    request.TenantId,
                    ownerId: null,
                    request.MessageId,
                    capability,
                    view,
                    policy,
                    new HashSet<Guid>(),
                    cancellationToken);
                if (knowledge.Result.Outcome is SelectedNodeOutcomes.Failed
                    or SelectedNodeOutcomes.Ambiguous
                    or SelectedNodeOutcomes.Cancelled)
                {
                    return new ChannelReplyOutcome(
                        null,
                        false,
                        MapNodeFailure(knowledge.Result.Failure));
                }

                if (knowledge.Result.Outcome == SelectedNodeOutcomes.AwaitingInput &&
                    knowledge.Result.MissingFields is { Count: > 0 })
                {
                    pendingMissingFields.AddRange(knowledge.Result.MissingFields);
                }

                if (knowledge.HandoffReason is not null)
                {
                    handoffReason = knowledge.HandoffReason;
                }

                executed.Add(new ExecutedCapability(
                    index,
                    capability,
                    knowledge.Result,
                    knowledge.ResultReferences));
            }

            NodeResponse finalResponse;
            var finishedSingle = occurrences.Count == 1 &&
                                 executed.Count == 1 &&
                                 IsFinishedResult(executed[0].Result);
            if (finishedSingle)
            {
                finalResponse = executed[0].Result.Response!;
            }
            else
            {
                finalResponse = await RunResponseNodeAsync(
                    request.TenantId,
                    ownerId: null,
                    request.MessageId,
                    view,
                    policy,
                    executed,
                    pendingMissingFields.Distinct(StringComparer.Ordinal).ToArray(),
                    decision,
                    cancellationToken);
            }

            ValidateNodeResponse(finalResponse);
            var disposition = finalResponse.Disposition;
            if (disposition == NodeResponseDispositions.NoReply)
            {
                return new ChannelReplyOutcome(null, true, null, handoffReason);
            }

            var text = finalResponse.Text?.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                throw InvalidModel("A channel response did not contain reply text.");
            }

            return new ChannelReplyOutcome(text, false, null, handoffReason);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var code = ClassifyFailure(exception);
            LogSafeFailure(
                request.Channel == ConversationChannel.DirectMessage
                    ? "instagram.dm.graph"
                    : "instagram.comment.graph",
                request.TenantId,
                request.MessageId,
                code,
                exception);
            return new ChannelReplyOutcome(null, false, code, handoffReason);
        }
    }

    private ConversationView BuildChannelView(
        ChannelConversationRequest request,
        PersonalizationSnapshot policy)
    {
        var channelKey = request.Channel == ConversationChannel.DirectMessage
            ? PersonalizationChannelRegistry.InstagramDmKey
            : PersonalizationChannelRegistry.InstagramCommentKey;
        var expectedScope = request.Channel == ConversationChannel.DirectMessage
            ? PersonalizationHistoryScopes.DmPrivateWithPublic
            : PersonalizationHistoryScopes.CommentPublic;
        if (!string.Equals(policy.HistoryScope, expectedScope, StringComparison.Ordinal))
        {
            throw new PersonalizationConfigurationException(
                $"Channel '{channelKey}' has an incompatible history scope.");
        }

        var imageLimit = ResolveChannelImageLimit();
        var flattened = new List<PromptImage>();
        var currentImages = new List<PromptImage>();
        foreach (var media in request.CurrentMedia)
        {
            var image = CreatePromptImage(media, $"current:{media.MediaId}");
            if (image is not null)
            {
                currentImages.Add(image);
                flattened.Add(image);
            }
        }

        var sourceImages = new List<PromptImage>();
        foreach (var media in request.SourceMedia)
        {
            var image = CreatePromptImage(media, $"source:{media.MediaId}");
            if (image is not null)
            {
                sourceImages.Add(image);
                flattened.Add(image);
            }
        }

        var requiredCount = currentImages.Count + sourceImages.Count;
        if (imageLimit is int limit && requiredCount > limit)
        {
            throw new AiInputCapacityException(
                "Required current or post media does not fit the selected model's image allowance.");
        }

        var remaining = imageLimit ?? int.MaxValue;
        if (remaining != int.MaxValue)
        {
            remaining = Math.Max(0, remaining - requiredCount);
        }

        var historyImages = new List<PromptImage>[request.History.Count];
        var historyOmitted = false;
        // Only media required by the current turn/post makes the turn unavailable.
        // Historical attachments remain part of raw history without disabling current media.
        var mediaUnavailable = request.CurrentMedia.Concat(request.SourceMedia)
            .Any(media => !media.Available);
        for (var index = request.History.Count - 1; index >= 0; index--)
        {
            var selected = new List<PromptImage>();
            foreach (var media in request.History[index].Media.Where(media => media.Available))
            {
                if (remaining > 0)
                {
                    var image = CreatePromptImage(media, $"history:{request.History[index].MessageId}:{media.MediaId}");
                    if (image is not null)
                    {
                        selected.Add(image);
                        flattened.Add(image);
                        if (remaining != int.MaxValue)
                        {
                            remaining--;
                        }
                    }
                }
                else
                {
                    historyOmitted = true;
                }
            }

            historyImages[index] = selected;
        }

        var notices = new List<string>();
        if (historyOmitted)
        {
            notices.Add(policy.OperatorInstruction(PersonalizationInstructionKeys.MediaOverflow));
        }

        if (mediaUnavailable)
        {
            notices.Add(policy.OperatorInstruction(PersonalizationInstructionKeys.MediaUnavailable));
        }

        notices = notices
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var messages = new List<GraphMessage>();
        for (var index = 0; index < request.History.Count; index++)
        {
            var message = request.History[index];
            var selectedIds = historyImages[index].Select(image => image.MediaId).ToHashSet(StringComparer.Ordinal);
            var media = message.Media.Select(item => new ChannelConversationMedia(
                item.MediaId,
                item.Label,
                item.ContentType,
                selectedIds.Contains(item.MediaId) ? item.Bytes : null)).ToArray();
            messages.Add(new GraphMessage(
                message.MessageId,
                message.Speaker,
                message.Text,
                null,
                message.OccurredAt,
                message.Media.Select(item => item.MediaId).ToArray(),
                media,
                historyImages[index],
                false));
        }

        if (!string.IsNullOrWhiteSpace(request.SourcePostText) || request.SourceMedia.Count > 0)
        {
            messages.Add(new GraphMessage(
                "post:" + request.ConversationId,
                "context",
                request.SourcePostText ?? string.Empty,
                null,
                null,
                request.SourceMedia.Select(item => item.MediaId).ToArray(),
                request.SourceMedia,
                sourceImages,
                false));
        }

        messages.Add(new GraphMessage(
            request.MessageId,
            "customer",
            request.Text,
            null,
            null,
            request.CurrentMedia.Select(item => item.MediaId).ToArray(),
            request.CurrentMedia,
            currentImages,
            true));

        var context = new ChannelGraphContext(
            request.Channel == ConversationChannel.DirectMessage ? "direct_message" : "public_comment",
            request.ConversationId,
            request.CustomerId,
            request.ReplyToMessageId,
            request.Referent,
            request.SourcePostText,
            request.SourcePostObservedAt,
            request.CurrentMedia.Select(ToMetadata).ToArray(),
            request.SourceMedia.Select(ToMetadata).ToArray(),
            historyOmitted,
            mediaUnavailable);
        return new ConversationView(
            channelKey,
            false,
            null,
            messages,
            flattened,
            [],
            notices.Count > 0 ? notices : null,
            context);
    }

    private int? ResolveChannelImageLimit()
    {
        int? limit = null;
        foreach (var action in new[]
                 {
                     AiChatActions.ActionNeed,
                     AiChatActions.KnowledgeRead,
                     AiChatActions.Response
                 })
        {
            var resolved = chatClients.Resolve(
                action,
                new AiChatRequirements(RequiresText: true, RequiresStructuredJson: true, ImageCount: 0));
            if (!resolved.Profile.Input.Images)
            {
                return 0;
            }

            if (resolved.Profile.Input.MaxImages is int maximum)
            {
                limit = limit is int current ? Math.Min(current, maximum) : maximum;
            }
        }

        return limit;
    }

    private static PromptImage? CreatePromptImage(
        ChannelConversationMedia media,
        string label) =>
        media.Available && !string.IsNullOrWhiteSpace(media.ContentType)
            ? new PromptImage(
                media.MediaId,
                NormalizeContentType(media.ContentType!),
                media.Bytes!,
                label)
            : null;

    private static ChannelConversationMedia ToMetadata(ChannelConversationMedia media) =>
        new(media.MediaId, media.Label, media.ContentType, null);

    private static void ValidateChannelRequest(
        ChannelConversationRequest request,
        ConversationChannel expectedChannel)
    {
        if (request.Channel != expectedChannel)
        {
            throw new ArgumentException("The conversation channel does not match this operation.", nameof(request));
        }

        if (request.TenantId == Guid.Empty || request.AccountBindingId == Guid.Empty)
        {
            throw new ArgumentException("Tenant and account binding identifiers are required.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.ConversationId) ||
            string.IsNullOrWhiteSpace(request.CustomerId) ||
            string.IsNullOrWhiteSpace(request.MessageId))
        {
            throw new ArgumentException("Conversation, customer and message identifiers are required.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.Text) && request.CurrentMedia.Count == 0)
        {
            throw new ArgumentException("A current message requires text or an attachment.", nameof(request));
        }

        if (request.CurrentMedia.Concat(request.SourceMedia)
                .Concat(request.History.SelectMany(message => message.Media))
                .Any(media => media.Available && string.IsNullOrWhiteSpace(media.ContentType)))
        {
            throw new ArgumentException("Every available image requires a content type.", nameof(request));
        }
    }

    private sealed record ChannelGraphContext(
        string Channel,
        string ConversationId,
        string CustomerId,
        string? ReplyToMessageId,
        string? ReplyTargetText,
        string? SourcePostText,
        DateTimeOffset? SourcePostObservedAt,
        IReadOnlyList<ChannelConversationMedia> CurrentMedia,
        IReadOnlyList<ChannelConversationMedia> SourceMedia,
        bool HistoryMediaOmitted,
        bool MediaUnavailable);
}
