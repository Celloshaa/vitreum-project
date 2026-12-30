using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Vitreum.AI;
using Vitreum.Identity;
using Vitreum.Knowledge;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record SimulationMediaInput(
    string Kind,
    string? ContentType,
    string? Base64,
    string? UnavailableReason);

public sealed record SimulationInboundMessage(
    string ProviderMessageId,
    string Text,
    SimulationMediaInput[]? Media = null,
    string? ParentProviderMessageId = null,
    DateTimeOffset? OccurredAt = null);

public sealed record SimulationTurnRequest(
    string Mode,
    string? Channel,
    string? ProviderConversationId,
    string? ContactId,
    SimulationInboundMessage[]? Messages,
    string? PostId,
    string? SourcePostText,
    Guid? DbConversationId,
    string? RequestId,
    string? Text,
    string? FailSendWith,
    string? FailSendDetail,
    string[]? KnowledgeStatements = null);

public sealed record SimulationOutboundDto(
    string CommandIdentity,
    string Command,
    string State,
    string? ResourceId,
    string Text,
    string? ConversationId,
    string? CommentId);

public sealed record SimulationMessageDto(
    long Sequence,
    string Actor,
    string? ProviderMessageId,
    string Text,
    string ContentState,
    string[] MediaKinds,
    string[] UnavailableReasons);

public sealed record SimulationUsageDto(
    string Flow,
    string? Provider,
    string? ProviderModel,
    string Status,
    long? ProviderInputTokens,
    long? ProviderOutputTokens,
    long? ProviderReasoningTokens,
    long? VstInputUnits,
    long? VstOutputUnits,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? FailureCode);

public sealed record SimulationTurnResponse(
    string Mode,
    Guid DbConversationId,
    string ProviderConversationId,
    string Channel,
    string ContactId,
    long Revision,
    string State,
    bool Sent,
    string? CommandIdentity,
    string? ProviderResourceId,
    string? ReplyText,
    string? HandoffReason,
    string HandoffState,
    string AutomationMode,
    bool AutomationBlocked,
    SimulationOutboundDto[] Outbound,
    SimulationMessageDto[] Messages,
    SimulationUsageDto[] AiUsage,
    long DurationMs);

public sealed record SimulationErrorDto(string Code, string Message);

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/internal/simulation")]
public sealed class InternalConversationSimulationController(
    VitreumRequestSession sessions,
    IHostEnvironment environment,
    ICurrentTenant currentTenant,
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ConversationStore conversationStore,
    ConversationCore conversations,
    IAiTranscriptionService transcription,
    VitreumAiExecutionContextAccessor aiContext,
    BusinessMemoryStore memoryStore,
    [FromKeyedServices(AiEmbeddingServices.ApprovedFacts)]
    IEmbeddingGenerator<string, Embedding<float>> approvedEmbeddings,
    AiRuntimeOptions aiOptions,
    IHttpClientFactory httpClients,
    ILoggerFactory loggerFactory,
    IUnitOfWorkManager units) : AbpControllerBase
{
    private const string SimulatedAccountId = "sim-vitreum_1";

    [HttpPost("turn")]
    public async Task<ActionResult<SimulationTurnResponse>> Turn(
        [FromBody] SimulationTurnRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
        {
            return StatusCode(403);
        }

        var tenantId = principal.Value.TenantId;
        var ownerId = principal.Value.UserId;
        var mode = string.IsNullOrWhiteSpace(request.Mode) ? "inbound" : request.Mode.Trim().ToLowerInvariant();
        if (mode == "seed_knowledge")
        {
            // Fixture preparation only: same authenticated Development endpoint, store validation and embeddings.
            if (request.KnowledgeStatements is not { Length: > 0 } statements ||
                statements.Any(string.IsNullOrWhiteSpace))
            {
                return Error(400, "simulation.knowledge_required", "Nonempty knowledge statements are required.");
            }
            using var tenant = currentTenant.Change(tenantId);
            var existing = await memoryStore.ReadActiveItemsAsync(tenantId, cancellationToken);
            var known = existing.Select(item => item.Statement).ToHashSet(StringComparer.Ordinal);
            var missing = statements.Select(statement => statement.Trim()).Distinct(StringComparer.Ordinal)
                .Where(statement => !known.Contains(statement)).ToArray();
            if (missing.Length == 0)
            {
                return Ok(new { created = 0, ready = statements.Distinct(StringComparer.Ordinal).Count() });
            }
            var state = await memoryStore.ReadStateAsync(tenantId, cancellationToken);
            using var execution = aiContext.Begin(VitreumAiExecutionContext.User(
                tenantId, ownerId, "simulation.fixture", AiLogicalModels.EmbeddingPrimary,
                cachePolicy: AiCachePolicy.Exact));
            var vectors = await approvedEmbeddings.GenerateAsync(missing, cancellationToken: cancellationToken);
            if (vectors.Count != missing.Length)
            {
                return Error(502, "simulation.embedding_incomplete", "Embedding batch was incomplete.");
            }
            var profile = BusinessMemoryStore.EmbeddingProfile(aiOptions);
            IBusinessMemoryChange[] changes = missing.Select((statement, index) =>
                (IBusinessMemoryChange)new BusinessMemoryCreate(statement, vectors[index].Vector.ToArray(), profile, []))
                .ToArray();
            memoryStore.ValidateChanges(changes);
            using var unit = units.Begin(requiresNew: true, isTransactional: true);
            await memoryStore.ApplyChangesInCurrentUnitAsync(tenantId, ownerId, Guid.NewGuid(),
                state.ReadStamp, changes, [], DateTimeOffset.UtcNow, cancellationToken);
            await unit.CompleteAsync(cancellationToken);
            return Ok(new { created = missing.Length, ready = known.Union(missing).Count() });
        }
        var bindingId = SimulatedBindingId(tenantId, ownerId);
        var counterpartyNamespace = $"instagram:{SimulatedAccountId}";
        await EnsureSimulatedBindingAsync(
            bindingId,
            tenantId,
            ownerId,
            counterpartyNamespace,
            cancellationToken);
        var binding = new VitreumAccountBinding(
            bindingId,
            tenantId,
            ownerId,
            "zernio",
            "instagram",
            Guid.Empty,
            "sim-profile",
            SimulatedAccountId,
            counterpartyNamespace,
            SimulatedAccountId,
            1,
            Connected: true);
        var started = DateTimeOffset.UtcNow;

        try
        {
            if (mode == "inbound")
            {
                var channel = string.IsNullOrWhiteSpace(request.Channel)
                    ? "dm"
                    : request.Channel.Trim().ToLowerInvariant();
                if (channel is not ("dm" or "comment"))
                {
                    return Error(400, "simulation.invalid_channel", "Channel must be dm or comment.");
                }

                if (string.IsNullOrWhiteSpace(request.ContactId))
                {
                    return Error(400, "simulation.contact_required", "A contact id is required.");
                }

                if (channel == "dm" && string.IsNullOrWhiteSpace(request.ProviderConversationId))
                {
                    return Error(400, "simulation.conversation_required", "A provider conversation id is required for DM.");
                }

                if (channel == "comment" && string.IsNullOrWhiteSpace(request.PostId))
                {
                    return Error(400, "simulation.post_required", "A post id is required for a comment.");
                }

                if (request.Messages is not { Length: > 0 })
                {
                    return Error(400, "simulation.messages_required", "At least one inbound message is required.");
                }

                var interactionType = channel == "comment"
                    ? ConversationInteractionTypes.Comment
                    : ConversationInteractionTypes.Dm;
                var providerConversationId = channel == "dm" ? request.ProviderConversationId!.Trim() : string.Empty;
                var contactId = request.ContactId.Trim();
                var now = DateTimeOffset.UtcNow;
                ConversationAppendResult? lastAppend = null;
                var mediaErrors = new List<string>();
                for (var index = 0; index < request.Messages.Length; index++)
                {
                    var message = request.Messages[index];
                    if (string.IsNullOrWhiteSpace(message.ProviderMessageId))
                    {
                        return Error(400, "simulation.message_id_required", "Every inbound message needs a provider message id.");
                    }

                    var mediaWrites = new List<ConversationMediaWrite>();
                    if (message.Media is not null)
                    {
                        for (var ordinal = 0; ordinal < message.Media.Length; ordinal++)
                        {
                            var media = message.Media[ordinal];
                            var kind = string.IsNullOrWhiteSpace(media.Kind) ? "image" : media.Kind.Trim().ToLowerInvariant();
                            byte[]? bytes = null;
                            if (!string.IsNullOrWhiteSpace(media.Base64))
                            {
                                try
                                {
                                    bytes = Convert.FromBase64String(media.Base64);
                                }
                                catch (FormatException)
                                {
                                    return Error(400, "simulation.invalid_media", "Media base64 is invalid.");
                                }
                            }

                            if (bytes is null && string.IsNullOrWhiteSpace(media.UnavailableReason))
                            {
                                return Error(400, "simulation.invalid_media", "Media requires bytes or an unavailable reason.");
                            }

                            mediaWrites.Add(new ConversationMediaWrite(
                                Guid.NewGuid(),
                                ordinal,
                                kind,
                                media.ContentType,
                                bytes,
                                $"{message.ProviderMessageId}:att:{ordinal}",
                                null,
                                media.UnavailableReason));
                        }
                    }

                    var append = await conversationStore.AppendNativeMessageAsync(
                        new ConversationAppendRequest(
                            tenantId,
                            ownerId,
                            binding.Id,
                            binding.AuthorizationGeneration,
                            binding.Platform,
                            counterpartyNamespace,
                            contactId,
                            interactionType,
                            Guid.NewGuid(),
                            $"provider-message:{message.ProviderMessageId}",
                            ConversationActors.Customer,
                            counterpartyNamespace,
                            contactId,
                            message.Text ?? string.Empty,
                            null,
                            message.OccurredAt ?? now.AddMilliseconds(index),
                            DateTimeOffset.UtcNow,
                            channel == "dm" ? providerConversationId : null,
                            message.ProviderMessageId.Trim(),
                            channel == "comment" ? request.PostId!.Trim() : null,
                            channel == "comment" ? message.ParentProviderMessageId : null,
                            ReplyToMessageId: null,
                            ContentState: ConversationContentStates.Observed,
                            Visibility: ConversationVisibilities.Visible,
                            SourceUpdatedAt: null,
                            ResultReferences: null,
                            Media: mediaWrites,
                            ScheduleWork: false,
                            CompareMedia: false),
                        cancellationToken);
                    lastAppend = append;
                }

                var root = lastAppend!.Conversation;
                var source = lastAppend.Message;
                var plane = new SimulatedInstagramPlane(
                    (read, _, ct) => SimulateReadAsync(
                        tenantId,
                        root.Id,
                        binding,
                        contactId,
                        request.PostId?.Trim(),
                        request.SourcePostText,
                        read,
                        ct),
                    request.FailSendWith,
                    request.FailSendDetail);
                var coordinator = BuildCoordinator(binding, plane);
                var sendResult = await coordinator.DraftAndSendAsync(
                    tenantId,
                    root.Id,
                    root.Revision,
                    source.Id,
                    cancellationToken);
                return await BuildResponseAsync(
                    binding,
                    root.Id,
                    mode,
                    channel,
                    providerConversationId,
                    contactId,
                    sendResult,
                    plane.Outbound,
                    request.Messages[^1].ProviderMessageId.Trim(),
                    started,
                    cancellationToken);
            }

            if (request.DbConversationId is not Guid conversationId || conversationId == Guid.Empty)
            {
                return Error(400, "simulation.conversation_db_id_required", "DbConversationId is required for this mode.");
            }

            var existing = await conversationStore.GetConversationAsync(tenantId, conversationId, cancellationToken);
            if (existing is null || existing.OwnerUserId != ownerId)
            {
                return Error(404, "simulation.conversation_not_found", "Conversation was not found.");
            }

            var existingChannel = existing.InteractionType == ConversationInteractionTypes.Comment ? "comment" : "dm";
            var existingPlane = new SimulatedInstagramPlane(
                (read, _, ct) => SimulateReadAsync(
                    tenantId,
                    existing.Id,
                    binding,
                    existing.CounterpartyNativeId,
                    request.PostId?.Trim(),
                    request.SourcePostText,
                    read,
                    ct),
                request.FailSendWith,
                request.FailSendDetail);
            var existingCoordinator = BuildCoordinator(binding, existingPlane);
            if (mode == "handoff_reply")
            {
                if (!string.Equals(existing.HandoffState, ConversationHandoffStates.Open, StringComparison.Ordinal))
                {
                    return Error(409, "handoffs.not_open", "This handoff is no longer open.");
                }

                if (string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.Text))
                {
                    return Error(400, "simulation.invalid_input", "A reply id and text are required.");
                }

                var sendResult = await existingCoordinator.DirectHumanSendAsync(
                    tenantId,
                    existing.Id,
                    request.RequestId.Trim(),
                    request.Text,
                    cancellationToken);
                return await BuildResponseAsync(
                    binding,
                    existing.Id,
                    mode,
                    existingChannel,
                    string.Empty,
                    existing.CounterpartyNativeId,
                    sendResult,
                    existingPlane.Outbound,
                    null,
                    started,
                    cancellationToken);
            }

            if (mode == "resume")
            {
                await existingCoordinator.SetAiOwnershipAsync(tenantId, existing.Id, cancellationToken);
                return await BuildResponseAsync(
                    binding,
                    existing.Id,
                    mode,
                    existingChannel,
                    string.Empty,
                    existing.CounterpartyNativeId,
                    null,
                    existingPlane.Outbound,
                    null,
                    started,
                    cancellationToken);
            }

            if (mode == "unblock")
            {
                await conversationStore.SetAutomationBlockedForBindingAsync(
                    tenantId,
                    binding.Id,
                    binding.AuthorizationGeneration,
                    blocked: false,
                    DateTimeOffset.UtcNow,
                    cancellationToken);
                return await BuildResponseAsync(
                    binding,
                    existing.Id,
                    mode,
                    existingChannel,
                    string.Empty,
                    existing.CounterpartyNativeId,
                    null,
                    existingPlane.Outbound,
                    null,
                    started,
                    cancellationToken);
            }

            return Error(400, "simulation.invalid_mode", "Unsupported simulation mode.");
        }
        catch (BusinessException exception)
        {
            return Error(409, exception.Code ?? "simulation.conflict", exception.Message);
        }
        catch (SocialProviderException exception)
        {
            return Error(502, exception.Code, exception.Message);
        }
    }

    private AdminConversationCoordinator BuildCoordinator(
        VitreumAccountBinding binding,
        SimulatedInstagramPlane plane)
    {
        var operations = new AdminInstagramOperations(currentTenant, plane);
        var resolver = new AdminInstagramMediaResolver(
            operations,
            transcription,
            aiContext,
            httpClients,
            loggerFactory.CreateLogger<AdminInstagramMediaResolver>());
        var evidence = new InstagramChannelEvidenceReader(operations);
        return new AdminConversationCoordinator(
            contexts,
            currentTenant,
            conversations,
            operations,
            new SimulatedBindingReader(binding),
            conversationStore,
            evidence,
            resolver,
            loggerFactory.CreateLogger<AdminConversationCoordinator>());
    }

    private async Task<InstagramProviderResult> SimulateReadAsync(
        Guid tenantId,
        Guid conversationId,
        VitreumAccountBinding binding,
        string contactId,
        string? postId,
        string? sourcePostText,
        InstagramRead read,
        CancellationToken cancellationToken)
    {
        var projections = await conversationStore.ReadProjectedMessagesAsync(
            tenantId,
            conversationId,
            cancellationToken: cancellationToken);
        switch (read)
        {
            case Messages messages:
            {
                var rows = projections
                    .Where(item => !string.IsNullOrWhiteSpace(item.ProviderMessageId) &&
                                   item.ContentState != ConversationContentStates.Deleted)
                    .OrderBy(item => item.Sequence)
                    .Select(item => new
                    {
                        id = item.ProviderMessageId!,
                        conversationId = messages.ConversationId,
                        accountId = binding.ProviderAccountId,
                        platform = "instagram",
                        direction = item.Actor == ConversationActors.Customer ? "incoming" : "outgoing",
                        message = item.Text ?? string.Empty,
                        senderId = item.Actor == ConversationActors.Customer
                            ? contactId
                            : binding.ProviderAccountId,
                        createdAt = (item.OccurredAt ?? item.RecordedAt).ToString("O", CultureInfo.InvariantCulture),
                        sentVia = (string?)null,
                        attachments = item.Media.Count == 0
                            ? null
                            : item.Media
                                .OrderBy(media => media.Ordinal)
                                .Select(media => new
                                {
                                    id = media.ProviderAttachmentId ?? media.Id.ToString("N"),
                                    type = media.Kind,
                                    mimeType = media.ContentType
                                })
                                .ToArray()
                    })
                    .ToArray();
                var json = JsonSerializer.Serialize(new
                {
                    data = rows,
                    pagination = new { nextCursor = (string?)null, hasMore = false },
                    sortApplied = "sent-asc"
                });
                return new InstagramProviderResult(
                    "simulation.messages",
                    JsonSerializer.Deserialize<InstagramProviderListConversationMessagesResponse>(json)!);
            }
            case Comments comments:
            {
                var targetPostId = postId ?? comments.PostId;
                var nodes = projections
                    .Where(item => string.Equals(item.PostId, targetPostId, StringComparison.Ordinal) &&
                                   !string.IsNullOrWhiteSpace(item.ProviderMessageId) &&
                                   item.ContentState != ConversationContentStates.Deleted)
                    .OrderBy(item => item.Sequence)
                    .Select(item => new
                    {
                        id = item.ProviderMessageId!,
                        platformCommentId = item.ProviderMessageId!,
                        message = item.Text ?? string.Empty,
                        createdTime = (item.OccurredAt ?? item.RecordedAt).ToString("O", CultureInfo.InvariantCulture),
                        from = item.Actor == ConversationActors.Customer
                            ? new
                            {
                                id = contactId,
                                username = contactId,
                                name = contactId,
                                isOwner = false
                            }
                            : new
                            {
                                id = binding.ProviderAccountId,
                                username = binding.ProviderAccountId,
                                name = binding.ProviderAccountId,
                                isOwner = true
                            },
                        likeCount = 0,
                        replyCount = 0,
                        parentId = item.ParentProviderMessageId,
                        platform = "instagram",
                        isHidden = false,
                        canReply = true
                    })
                    .ToArray();
                var json = JsonSerializer.Serialize(new
                {
                    data = nodes,
                    pagination = new { nextCursor = (string?)null, hasMore = false },
                    meta = new { platform = "instagram", postId = targetPostId }
                });
                return new InstagramProviderResult(
                    "simulation.comments",
                    JsonSerializer.Deserialize<InstagramProviderListPostCommentsResponse>(json)!);
            }
            case CommentedPosts:
            {
                var targetPostId = postId ?? string.Empty;
                var json = JsonSerializer.Serialize(new
                {
                    data = new[]
                    {
                        new
                        {
                            id = targetPostId,
                            accountId = binding.ProviderAccountId,
                            accountUsername = binding.ProviderAccountId,
                            platform = "instagram",
                            content = sourcePostText ?? string.Empty,
                            createdTime = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                            permalink = (string?)null,
                            picture = (string?)null,
                            commentCount = 1,
                            likeCount = 0
                        }
                    },
                    pagination = new { nextCursor = (string?)null, hasMore = false },
                    meta = new
                    {
                        accountsQueried = 1,
                        accountsFailed = 0,
                        failedAccounts = Array.Empty<object>()
                    }
                });
                return new InstagramProviderResult(
                    "simulation.commented_posts",
                    JsonSerializer.Deserialize<InstagramProviderListCommentedPostsResponse>(json)!);
            }
            default:
                throw new NotSupportedException($"Simulation does not implement {read.GetType().Name} reads.");
        }
    }

    private async Task<SimulationTurnResponse> BuildResponseAsync(
        VitreumAccountBinding binding,
        Guid conversationId,
        string mode,
        string channel,
        string providerConversationId,
        string contactId,
        AdminSendResult? result,
        IReadOnlyList<SimulationOutboundDto> outbound,
        string? resourceId,
        DateTimeOffset started,
        CancellationToken cancellationToken)
    {
        var root = await conversationStore.GetConversationAsync(binding.TenantId, conversationId, cancellationToken);
        var projections = await conversationStore.ReadProjectedMessagesAsync(
            binding.TenantId,
            conversationId,
            cancellationToken: cancellationToken);
        var resolvedProviderConversation = string.IsNullOrWhiteSpace(providerConversationId)
            ? projections
                .Where(item => !string.IsNullOrWhiteSpace(item.ProviderThreadId))
                .OrderByDescending(item => item.Sequence)
                .Select(item => item.ProviderThreadId!)
                .FirstOrDefault() ?? string.Empty
            : providerConversationId;
        var messages = projections
            .TakeLast(16)
            .Select(item => new SimulationMessageDto(
                item.Sequence,
                item.Actor,
                item.ProviderMessageId,
                item.Text,
                item.ContentState,
                item.Media.Select(media => media.Kind).ToArray(),
                item.Media.Where(media => !string.IsNullOrWhiteSpace(media.UnavailableReason))
                    .Select(media => media.UnavailableReason!)
                    .ToArray()))
            .ToArray();
        var replyText = outbound.Count > 0 ? outbound[^1].Text : null;
        SimulationUsageDto[] usage = [];
        if (!string.IsNullOrWhiteSpace(resourceId))
        {
            var db = await contexts.GetDbContextAsync();
            usage = (await db.Database.SqlQueryRaw<SimulationUsageDto>(
                """
                SELECT "Flow" AS "Flow", "Provider" AS "Provider", "ProviderModel" AS "ProviderModel",
                       "Status" AS "Status", "ProviderInputTokens" AS "ProviderInputTokens",
                       "ProviderOutputTokens" AS "ProviderOutputTokens",
                       "ProviderReasoningTokens" AS "ProviderReasoningTokens",
                       "VstInputUnits" AS "VstInputUnits", "VstOutputUnits" AS "VstOutputUnits",
                       "StartedAt" AS "StartedAt", "CompletedAt" AS "CompletedAt",
                       "FailureCode" AS "FailureCode"
                FROM "VitreumAiUsageLedger"
                WHERE "ResourceId" = {0}
                ORDER BY "StartedAt"
                """,
                resourceId).ToListAsync(cancellationToken)).ToArray();
        }

        return new SimulationTurnResponse(
            mode,
            conversationId,
            resolvedProviderConversation,
            channel,
            contactId,
            root?.Revision ?? 0,
            result?.State ?? "ok",
            result?.Sent ?? false,
            result?.CommandIdentity,
            result?.ProviderResourceId,
            replyText,
            root?.HandoffReason,
            root?.HandoffState ?? string.Empty,
            root?.AutomationMode ?? string.Empty,
            root?.AutomationBlockedAt is not null,
            outbound.ToArray(),
            messages,
            usage,
            (long)(DateTimeOffset.UtcNow - started).TotalMilliseconds);
    }

    private static Guid SimulatedBindingId(Guid tenantId, Guid ownerId) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"sim-binding:{tenantId:N}:{ownerId:N}"))[..16]);

    private async Task EnsureSimulatedBindingAsync(
        Guid bindingId,
        Guid tenantId,
        Guid ownerId,
        string nativeIdentityNamespace,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "VitreumInstagramAccounts" (
                "Id",
                "TenantId",
                "ProviderProfileId",
                "ProviderAccountId",
                "PlatformUserId",
                "Connected",
                "OwnerUserId",
                "UserProviderConnectionId",
                "NativeIdentityNamespace",
                "VerifiedNativeAccountId",
                "AuthorizationGeneration",
                "Username")
            VALUES (
                {bindingId},
                {tenantId},
                'sim-profile',
                {SimulatedAccountId},
                {SimulatedAccountId},
                TRUE,
                {ownerId},
                NULL,
                {nativeIdentityNamespace},
                {SimulatedAccountId},
                1,
                {SimulatedAccountId})
            ON CONFLICT ("Id") DO NOTHING
            """, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private static ObjectResult Error(int status, string code, string message) =>
        new(new SimulationErrorDto(code, message)) { StatusCode = status };

    private sealed class SimulatedBindingReader(VitreumAccountBinding binding) : IAccountBindingReader
    {
        public Task<VitreumAccountBinding?> GetByBindingAsync(
            Guid tenantId,
            Guid bindingId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(binding.TenantId == tenantId && binding.Id == bindingId ? binding : null);

        public Task<VitreumAccountBinding?> GetAsync(
            Guid tenantId,
            Guid ownerUserId,
            Guid bindingId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(binding.TenantId == tenantId && binding.OwnerUserId == ownerUserId && binding.Id == bindingId
                ? binding
                : null);

        public Task<IReadOnlyList<VitreumAccountBinding>> ListAsync(
            Guid tenantId,
            Guid ownerUserId,
            string? platform = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VitreumAccountBinding>>(
                binding.TenantId == tenantId && binding.OwnerUserId == ownerUserId &&
                (string.IsNullOrWhiteSpace(platform) || string.Equals(platform, binding.Platform, StringComparison.Ordinal))
                    ? [binding]
                    : []);

        public Task<VitreumAccountBinding?> GetConnectedAsync(
            Guid tenantId,
            Guid ownerUserId,
            string? platform = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(binding.Connected &&
                            binding.TenantId == tenantId &&
                            binding.OwnerUserId == ownerUserId &&
                            (string.IsNullOrWhiteSpace(platform) || string.Equals(platform, binding.Platform, StringComparison.Ordinal))
                ? binding
                : null);
    }

    private sealed class SimulatedInstagramPlane(
        Func<InstagramRead, SocialPageRequest?, CancellationToken, Task<InstagramProviderResult>> readAsync,
        string? failSendWith,
        string? failSendDetail) : IInstagramOperatingPlane
    {
        private readonly List<SimulationOutboundDto> _outbound = [];
        private readonly Dictionary<string, string> _resources = new(StringComparer.Ordinal);
        private int _sequence;

        public IReadOnlyList<SimulationOutboundDto> Outbound => _outbound;

        public Task<InstagramProviderResult> ReadAsync(
            InstagramRead request,
            SocialPageRequest? page = null,
            CancellationToken cancellationToken = default) =>
            readAsync(request, page, cancellationToken);

        public Task<InstagramProviderResult> ReadBoundAsync(
            Guid bindingId,
            long bindingGeneration,
            InstagramRead request,
            SocialPageRequest? page = null,
            CancellationToken cancellationToken = default) =>
            readAsync(request, page, cancellationToken);

        public Task<InstagramWriteResult> ExecuteBoundAsync(
            Guid bindingId,
            long bindingGeneration,
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default)
        {
            if (!string.IsNullOrWhiteSpace(failSendWith))
            {
                throw new SocialProviderException(
                    failSendWith,
                    new ProviderErrorDetails(failSendWith, ProviderMessage: failSendDetail));
            }

            var resourceId = $"sim-out-{Interlocked.Increment(ref _sequence)}-{Guid.NewGuid():N}";
            _resources[commandIdentity] = resourceId;
            var text = command switch
            {
                SendMessage send => send.Text,
                ReplyComment reply => reply.Text,
                _ => command.GetType().Name
            };
            var conversationId = command is SendMessage sendMessage
                ? sendMessage.ConversationId
                : command is ReplyComment replyComment
                    ? replyComment.PostId
                    : null;
            var commentId = command is ReplyComment targetComment ? targetComment.CommentId : null;
            _outbound.Add(new SimulationOutboundDto(
                commandIdentity,
                command.GetType().Name,
                "succeeded",
                resourceId,
                text,
                conversationId,
                commentId));
            return Task.FromResult(new InstagramWriteResult(resourceId, "succeeded"));
        }

        public Task<InstagramWriteResult> ResolveBoundCommandAsync(
            Guid bindingId,
            long bindingGeneration,
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_resources.TryGetValue(commandIdentity, out var known)
                ? new InstagramWriteResult(known, "succeeded")
                : new InstagramWriteResult(resourceId, "succeeded"));

        public Task<InstagramWriteResult> ExecuteAsync(
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Simulation requires a bound Instagram operation.");

        public Task<InstagramWriteResult> ResolveCommandAsync(
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Simulation requires a bound Instagram operation.");

        public Task<SocialPage<InstagramResource>> ListPostsAsync(
            Posts request,
            SocialPageRequest page,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Simulation does not implement post listing.");

        public Task<InstagramWriteResult> PublishAsync(
            string commandIdentity,
            InstagramPost post,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Simulation does not implement publishing.");
    }
}
