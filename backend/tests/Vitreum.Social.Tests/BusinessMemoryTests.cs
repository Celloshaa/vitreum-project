using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Threading;
using Volo.Abp.Uow;
using Vitreum.AI;
using Vitreum.Admin;
using Vitreum.Identity;
using Vitreum.Knowledge;
using Vitreum.Social;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(SocialTestModule), typeof(VitreumAdminModule))]
public sealed class BusinessMemoryTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var state = new TestAiState();
        context.Services.AddSingleton(state);
        context.Services.AddSingleton(state.Options);
        context.Services.AddSingleton<IAiChatClientFactory>(state.Chats);
        context.Services.AddKeyedSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
            AiEmbeddingServices.ApprovedFacts,
            state.Embeddings);
        context.Services.AddKeyedSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
            AiEmbeddingServices.TransientQuery,
            state.QueryEmbeddings);
        context.Services.AddSingleton<IAiTranscriptionService, StubTranscriptionService>();
        var workerPlane = new WorkerOperatingPlaneState();
        context.Services.AddSingleton(workerPlane);
        context.Services.Replace(ServiceDescriptor.Transient<IInstagramOperatingPlane>(services =>
            new WorkerOperatingPlane(
                services.GetRequiredService<ICurrentTenant>(),
                workerPlane)));
    }
}

[Collection("Social integration")]
public sealed class BusinessMemoryTests : AbpIntegratedTest<BusinessMemoryTestModule>
{
    private static readonly string[] KnowledgeReadCapability = ["knowledge.read"];
    private static readonly string[] KbReplyDispositions = ["answer", "clarify"];

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Theory]
    [InlineData("settings", "complete")]
    [InlineData("settings", "contract_error")]
    [InlineData("settings", "bad_arguments")]
    [InlineData("settings", "bad_final")]
    [InlineData("settings", "bare_result")]
    [InlineData("settings", "clarify")]
    [InlineData("calendar", "bad_arguments")]
    [InlineData("calendar", "bad_final")]
    [InlineData("calendar", "bare_result")]
    [InlineData("calendar", "clarify")]
    public async Task SettingsAndCalendarUseNativeFailFastWithoutRepair(string node, string mode)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var core = GetRequiredService<ConversationCore>();
        var id = Guid.NewGuid();
        var capability = node == "settings" ? ConversationCapabilities.Settings : ConversationCapabilities.Calendar;
        var action = node == "settings" ? AiChatActions.Settings : AiChatActions.Calendar;
        const string message = "Handle this request.";
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, ActionNeedFor(id.ToString("D"), message, capability));
        if (mode == "clarify")
        {
            state.Chats.EnqueueResult(action, new SelectedNodeResult
            {
                Outcome = SelectedNodeOutcomes.AwaitingInput,
                MissingFields = ["request_detail"],
                Response = new NodeResponse { Disposition = NodeResponseDispositions.Clarify, Text = "Which detail?" }
            });
        }
        else if (mode is "bad_final" or "bare_result")
        {
            state.Chats.EnqueueText(action, mode == "bad_final" ? "not JSON"
                : JsonSerializer.Serialize(new SelectedNodeResult
                {
                    Outcome = SelectedNodeOutcomes.Succeeded,
                    Response = new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Claimed success." }
                }));
        }
        else
        {
            var arguments = node == "calendar"
                ? new Dictionary<string, object?> { ["eventId"] = Array.Empty<string>() }
                : new Dictionary<string, object?>
                {
                    ["changes"] = mode == "bad_arguments" ? "not an array"
                        : mode == "contract_error" ? Array.Empty<SettingsChangeInput>()
                        : new[]
                        {
                            new SettingsChangeInput { Field = "responseInstruction", Value = "Be concise." },
                            new SettingsChangeInput { Field = "toneText", Value = "Warm and natural." }
                        }
                };
            state.Chats.EnqueueFunctionCall(action, "operation",
                node == "calendar" ? "calendar_get_event" : "apply_settings", arguments);
            if (mode == "complete")
            {
                state.Chats.EnqueueResult(action, new SelectedNodeResult
                {
                    Outcome = SelectedNodeOutcomes.Succeeded,
                    Response = new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Saved." }
                });
            }
        }

        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var outcome = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, id, 0, message, []), ct);
        var calls = state.Chats.Calls.Where(call => call.Action == action).ToArray();
        Assert.Equal(mode == "complete" ? 2 : 1, calls.Length);
        Assert.All(calls, call => Assert.False(call.Options!.AllowMultipleToolCalls));
        Assert.All(calls, call => Assert.Null(call.Options!.ResponseFormat));
        Assert.All(calls, call => Assert.IsType<RequiredChatToolMode>(call.Options!.ToolMode));
        var initial = PromptText(calls[0]);
        if (node == "settings")
        {
            Assert.DoesNotContain("\"defaultText\"", initial, StringComparison.Ordinal);
            var schema = calls[0].Options!.Tools!.OfType<AIFunctionDeclaration>().Single(tool => tool.Name == "apply_settings").JsonSchema;
            var allowed = schema.GetProperty("properties").GetProperty("changes").GetProperty("items")
                .GetProperty("properties").GetProperty("field").GetProperty("enum").EnumerateArray()
                .Select(value => value.GetString()).ToArray();
            Assert.Contains("toneText", allowed);
            Assert.Contains("responseInstruction", allowed);
            Assert.Contains("node." + PersonalizationInstructionKeys.KnowledgeRead, allowed);
            Assert.Contains("channel." + PersonalizationChannelRegistry.InstagramDmKey + ".allowedCapabilities", allowed);
            Assert.DoesNotContain("tone", allowed);
        }
        if (mode == "clarify")
        {
            Assert.Null(outcome.ErrorCode);
            Assert.Equal("Which detail?", outcome.Turn.Reply);
        }
        else if (mode == "complete")
        {
            Assert.Null(outcome.ErrorCode);
            Assert.Equal("complete_result", Assert.Single(calls[1].Options!.Tools!).Name);
            var policy = await GetRequiredService<PersonalizationStore>().ReadPolicyAsync(
                owner.TenantId, owner.UserId, PersonalizationChannelRegistry.KbChatKey, ct);
            Assert.Equal("Be concise.", policy.ResponseInstruction);
            Assert.Equal("Warm and natural.", policy.ToneText);
        }
        else
        {
            Assert.NotNull(outcome.ErrorCode);
        }
    }

    [Theory]
    [InlineData("complete")]
    [InlineData("restart")]
    [InlineData("past_end")]
    [InlineData("bad_arguments")]
    [InlineData("bad_final")]
    [InlineData("invalid_judgments")]
    [InlineData("continue")]
    [InlineData("invalid_disposition")]
    [InlineData("invalid_outcome")]
    public async Task KnowledgeToolWorkflowExposesOnlyLegalTransitionsWithoutRepair(string mode)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var state = GetRequiredService<TestAiState>();
        var sourceId = Guid.NewGuid();
        const string query = "What are the hours?";
        SearchMemoryJudgment[] firstJudgments = [];
        SearchMemoryJudgment[] finalJudgments = [];
        Guid[] evidence = [];
        var hasCandidates = mode is "continue" or "invalid_judgments";
        if (hasCandidates)
        {
            await CommitMemoryAsync(owner, "The salon opens at 9.", 0, ct);
            await CommitMemoryAsync(owner, "The salon closes at 5.", 1, ct);
            var vector = (await state.QueryEmbeddings.GenerateAsync([query], cancellationToken: ct))[0].Vector.ToArray();
            var profile = BusinessMemoryStore.EmbeddingProfile(state.Options);
            var first = await store.ReadCandidatePageAsync(owner.TenantId, vector, profile, [], null, 1, ct);
            var second = await store.ReadCandidatePageAsync(owner.TenantId, vector, profile, [], first.LastCursor, 1, ct);
            firstJudgments = Relevant(Assert.Single(first.Items).ItemId);
            finalJudgments = Relevant(Assert.Single(second.Items).ItemId);
            evidence = [firstJudgments[0].ItemId, finalJudgments[0].ItemId];
        }

        state.Chats.EnqueueResult(AiChatActions.ActionNeed,
            ActionNeedFor(sourceId.ToString("D"), query, ConversationCapabilities.KnowledgeAnswer));
        if (mode == "bad_arguments")
        {
            state.Chats.EnqueueFunctionCall(AiChatActions.KnowledgeRead, "invalid", "search_memory",
                new Dictionary<string, object?> { ["query"] = Array.Empty<string>() });
        }
        else
        {
            EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, query);
            if (hasCandidates)
            {
                state.Chats.EnqueueFunctionCall(AiChatActions.KnowledgeRead, "next", "continue_memory_search",
                    new Dictionary<string, object?> { ["previousJudgments"] = mode == "invalid_judgments" ? Array.Empty<SearchMemoryJudgment>() : firstJudgments });
            }
            if (mode is "invalid_disposition" or "invalid_outcome")
            {
                state.Chats.EnqueueResult(AiChatActions.KnowledgeRead, new SelectedNodeResult
                {
                    Outcome = mode == "invalid_outcome" ? (SelectedNodeOutcome)999 : SelectedNodeOutcomes.Succeeded,
                    Response = new NodeResponse
                    {
                        Disposition = mode == "invalid_disposition" ? (NodeResponseDisposition)999 : NodeResponseDispositions.Answer,
                        Text = "Invalid reply"
                    },
                    LastPageJudgments = []
                });
            }
            else if (mode is "complete" or "continue")
            {
                state.Chats.EnqueueResult(AiChatActions.KnowledgeRead,
                    KnowledgeResult("The available facts are above.", evidence, finalJudgments));
            }
            else if (mode == "bad_final")
            {
                state.Chats.EnqueueText(AiChatActions.KnowledgeRead, "not JSON");
            }
            else if (mode != "invalid_judgments")
            {
                state.Chats.EnqueueFunctionCall(AiChatActions.KnowledgeRead, "illegal",
                    mode == "restart" ? "search_memory" : "continue_memory_search",
                    new Dictionary<string, object?> { ["query"] = query, ["previousJudgments"] = Array.Empty<SearchMemoryJudgment>() });
            }
        }

        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var outcome = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, sourceId, hasCandidates ? 2 : 0, query, []), ct);
        var calls = state.Chats.Calls.Where(call => call.Action == AiChatActions.KnowledgeRead).ToArray();
        Assert.Equal(mode == "bad_arguments" ? 1 : mode == "continue" ? 3 : 2, calls.Length);
        Assert.All(calls, call => Assert.Null(call.Options!.ResponseFormat));
        Assert.Equal("search_memory", Assert.Single(calls[0].Options!.Tools!).Name);
        Assert.IsType<RequiredChatToolMode>(calls[0].Options!.ToolMode);
        Assert.False(calls[0].Options!.AllowMultipleToolCalls);
        if (hasCandidates)
        {
            Assert.Contains(calls[1].Options!.Tools!, tool => tool.Name == "continue_memory_search");
            Assert.DoesNotContain(calls[1].Options!.Tools!, tool => tool.Name == "search_memory");
        }
        if (mode is not ("bad_arguments" or "invalid_judgments"))
        {
            var completion = Assert.IsAssignableFrom<AIFunction>(Assert.Single(calls[^1].Options!.Tools!));
            Assert.Equal("complete_result", completion.Name);
            var schema = completion.JsonSchema.GetRawText();
            Assert.Contains("\"enum\"", schema);
            Assert.Contains("\"answer\"", schema);
            Assert.Contains("\"clarify\"", schema);
            Assert.DoesNotContain("\"no_reply\"", schema);
            Assert.Contains("\"succeeded\"", schema);
            Assert.Contains("\"no_op\"", schema);
        }
        if (mode is "complete" or "continue")
        {
            Assert.Null(outcome.ErrorCode);
            Assert.Equal("The available facts are above.", outcome.Turn.Reply);
        }
        else
        {
            Assert.NotNull(outcome.ErrorCode);
            if (mode is "invalid_disposition" or "invalid_outcome")
                Assert.Equal("business.invalid_model_response", outcome.ErrorCode);
            Assert.Null(outcome.Turn.Reply);
        }
        Assert.False(outcome.MemoryChanged);
    }

    [Fact]
    public async Task OwnerTeachesRevisesReplaysAndKeepsPrivateMediaScoped()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        var mediaId = Guid.NewGuid();
        var mediaBytes = new byte[] { 1, 2, 3, 4 };
        var clientMessageId = Guid.NewGuid();

        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                clientMessageId.ToString("D"),
                "A short haircut is 50 dollars; use this photo as the example.",
                ConversationCapabilities.KnowledgeUpdate));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            "A short haircut is 50 dollars; use this photo as the example.");
        EnqueueApplyMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            [],
            [new MemoryChangeInput
            {
                Operation = MemoryChangeOperations.Create,
                Statement = "A short haircut costs 50 dollars.",
                MediaIds = [mediaId]
            }]);
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeUpdate,
            KnowledgeResult(
                "I saved the short haircut price and its reference image."));
        var firstRequest = new OwnerConversationRequest(
            owner.TenantId,
            owner.UserId,
            clientMessageId,
            0,
            "A short haircut is 50 dollars; use this photo as the example.",
            [new BusinessMemoryMediaInput(mediaId, "image/png", mediaBytes)]);
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var first = await core.RunOwnerAsync(firstRequest, ct);

        Assert.Null(first.ErrorCode);
        Assert.Equal(1, state.QueryEmbeddings.CallCount);
        Assert.True(first.MemoryChanged);
        Assert.False(first.Replayed);
        Assert.Equal(1, first.Head);
        var prompt = string.Join("\n", state.Chats.Calls
            .SelectMany(call => call.Messages)
            .SelectMany(message => message.Contents)
            .OfType<TextContent>()
            .Select(content => content.Text));
        Assert.Contains(mediaId.ToString("D"), prompt);
        Assert.DoesNotContain(mediaId.ToString("N"), prompt);
        var item = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        Assert.Equal("A short haircut costs 50 dollars.", item.Statement);
        Assert.Equal(mediaId, Assert.Single(item.Images).MediaId);
        Assert.Equal(mediaBytes, (await conversationStore.ReadMediaBatchAsync(
            owner.TenantId,
            owner.UserId,
            [mediaId],
            ct))[mediaId].Bytes);
        Assert.Equal(mediaBytes, (await store.ReadActiveReferenceMediaBatchAsync(
            owner.TenantId,
            [mediaId],
            ct))[mediaId].Bytes);
        Assert.Empty(await conversationStore.ReadMediaBatchAsync(owner.TenantId, Guid.NewGuid(), [mediaId], ct));
        Assert.Empty(await store.ReadActiveReferenceMediaBatchAsync(Guid.NewGuid(), [mediaId], ct));

        var replay = await core.RunOwnerAsync(firstRequest, ct);
        Assert.True(replay.Replayed);
        Assert.Equal(1, replay.Head);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.ActionNeed));
        await Assert.ThrowsAsync<BusinessMemoryConflictException>(() => core.RunOwnerAsync(
            firstRequest with { Text = "A different message with the same source identity." },
            ct));
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.ActionNeed));

        var reviseId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                reviseId.ToString("D"),
                "The short haircut is 55 dollars now.",
                ConversationCapabilities.KnowledgeUpdate));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            "The short haircut is 55 dollars now.",
            "revise-search");
        EnqueueApplyMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            Relevant(item.ItemId),
            [new MemoryChangeInput
            {
                Operation = MemoryChangeOperations.Update,
                ItemId = item.ItemId,
                Statement = "A short haircut costs 55 dollars."
            }],
            "revise-apply");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeUpdate,
            KnowledgeResult(
                "The short haircut price is now 55 dollars.",
                [item.ItemId],
                Relevant(item.ItemId)));
        var revised = await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                reviseId,
                1,
                "The short haircut is 55 dollars now.",
                []),
            ct);

        Assert.Null(revised.ErrorCode);
        Assert.True(revised.MemoryChanged);
        Assert.Equal(2, revised.Head);
        var active = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        Assert.Equal("A short haircut costs 55 dollars.", active.Statement);
        Assert.Equal(mediaId, Assert.Single(active.Images).MediaId);
        Assert.Equal(2, state.Chats.CallCount(AiChatActions.ActionNeed));
        var followUpImage = Assert.Single(state.Chats.Calls
            .Last(call => call.Action == AiChatActions.KnowledgeUpdate)
            .Messages
            .SelectMany(message => message.Contents)
            .OfType<DataContent>());
        Assert.Equal("image/png", followUpImage.MediaType);
        Assert.Equal(mediaBytes, followUpImage.Data.ToArray());
    }

    [Fact]
    public async Task ClarificationStaleHeadAndProviderFailureStayDistinct()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);

        var firstId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(firstId.ToString("D"), "We open at 9.", ConversationCapabilities.KnowledgeUpdate));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeUpdate, "We open at 9.");
        EnqueueApplyMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            [],
            [new MemoryChangeInput
            {
                Operation = MemoryChangeOperations.Create,
                Statement = "The salon opens at 9."
            }]);
        state.Chats.EnqueueResult(AiChatActions.KnowledgeUpdate, KnowledgeResult("Saved."));
        await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                firstId,
                0,
                "We open at 9.",
                []),
            ct);

        var item = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        var clarifyId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                clarifyId.ToString("D"),
                "We open at 9 on weekdays except holidays.",
                ConversationCapabilities.KnowledgeUpdate));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            "We open at 9 on weekdays except holidays.",
            "clarify-search");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeUpdate,
            KnowledgeResult(
                "Do you mean all weekdays?",
                judgments: Relevant(item.ItemId),
                outcome: SelectedNodeOutcomes.AwaitingInput,
                missingFields: [UnresolvedNeedKinds.Scope],
                disposition: NodeResponseDispositions.Clarify));
        var clarification = await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                clarifyId,
                1,
                "We open at 9 on weekdays except holidays.",
                []),
            ct);
        Assert.Null(clarification.ErrorCode);
        Assert.False(clarification.MemoryChanged);
        Assert.Equal("Do you mean all weekdays?", clarification.Turn.Reply);
        Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));

        var calls = state.Chats.CallCount(AiChatActions.ActionNeed);
        await Assert.ThrowsAsync<BusinessMemoryConflictException>(() => core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                1,
                "This was based on an old head.",
                []),
            ct));
        Assert.Equal(calls, state.Chats.CallCount(AiChatActions.ActionNeed));

        state.Chats.EnqueueFailure(AiChatActions.ActionNeed);
        var failedRequest = new OwnerConversationRequest(
            owner.TenantId,
            owner.UserId,
            Guid.NewGuid(),
            2,
            "Please save this revision.",
            []);
        var failed = await core.RunOwnerAsync(failedRequest, ct);
        Assert.Equal("business.provider_unavailable", failed.ErrorCode);
        Assert.False(failed.MemoryChanged);
        Assert.Equal(3, failed.Head);
        Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));

        var failedReplay = await core.RunOwnerAsync(failedRequest, ct);
        Assert.True(failedReplay.Replayed);
        Assert.Equal("business.provider_unavailable", failedReplay.ErrorCode);
        Assert.Equal(calls + 1, state.Chats.CallCount(AiChatActions.ActionNeed));
    }

    [Theory]
    [InlineData(ConversationChannel.DirectMessage)]
    [InlineData(ConversationChannel.PublicComment)]
    public async Task ChannelDependenciesBlockOperationsUntilTheirPrerequisiteCompletes(ConversationChannel channel)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var source = new ConversationSourceReference { MessageId = "dependency-message" };
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, new ActionNeedDecision
        {
            PendingRelation = ActionNeedPendingRelations.None,
            KnowledgeAnswer = true,
            Occurrences =
            [
                new ActionNeedOccurrence { Capability = ConversationCapabilities.KnowledgeAnswer, SourceRefs = [source], DependsOn = [] },
                new ActionNeedOccurrence { Capability = ConversationCapabilities.KnowledgeAnswer, SourceRefs = [source], DependsOn = [0] }
            ],
            Unresolved = [new ActionNeedUnresolved { Occurrence = 0, SourceRefs = [source], Kind = UnresolvedNeedKinds.Reference }]
        });
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Clarify, Text = "Which service do you mean?" });
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var result = await GetRequiredService<ConversationCore>().RunChannelGraphAsync(new ChannelConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), channel, "dependency-conversation", "contact",
            "dependency-message", null, "Do that, then answer the dependent question.", null, null,
            [new ChannelConversationMessage("earlier-message", "customer", "RAW HISTORY SENTINEL", DateTimeOffset.UtcNow, [])],
            [], []), ct);
        Assert.Null(result.ErrorCode);
        Assert.Equal("Which service do you mean?", result.Text);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.KnowledgeRead));
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Calendar));
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
        Assert.Contains("RAW HISTORY SENTINEL", PromptText(state.Chats.Calls[^1]));
    }

    [Fact]
    public async Task UnavailableHistoricalMediaDoesNotMarkCurrentPhotoUnavailable()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(AiChatActions.Response, new NodeResponse
        {
            Disposition = NodeResponseDispositions.Answer,
            Text = "I can see the current photo."
        });
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var result = await GetRequiredService<ConversationCore>().RunChannelGraphAsync(new ChannelConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), ConversationChannel.DirectMessage,
            "media-conversation", "contact", "current-message", null, "This is my hair.",
            null, null,
            [
                new ChannelConversationMessage(
                    "old-message", "customer", "Old attachment.", DateTimeOffset.UtcNow.AddMinutes(-5),
                    [new ChannelConversationMedia("old-media", "history:old:0", "image/jpeg", null)])
            ],
            [new ChannelConversationMedia("current-media", "current:new:0", "image/jpeg", new byte[] { 1, 2, 3 })],
            []), ct);

        Assert.Null(result.ErrorCode);
        Assert.Equal("I can see the current photo.", result.Text);
        var actionCall = Assert.Single(state.Chats.Calls, call => call.Action == AiChatActions.ActionNeed);
        Assert.DoesNotContain("never pretend an image was seen", PromptText(actionCall), StringComparison.Ordinal);
        Assert.Single(actionCall.Messages.SelectMany(message => message.Contents).OfType<DataContent>());
    }

    [Theory]
    [InlineData(4999L, false)]
    [InlineData(5000L, true)]
    [InlineData(5001L, true)]
    [InlineData(null, false)]
    public async Task KbCompactionUsesNativeTotalInputThreshold(long? inputTokens, bool shouldCompact)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);

        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "First reply." });
        var first = await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                0,
                "First topic message",
                []),
            ct);
        Assert.Null(first.ErrorCode);

        if (inputTokens is null)
        {
            state.Chats.EnqueueJsonWithoutUsage(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        }
        else
        {
            state.Chats.EnqueueJsonWithUsage(AiChatActions.ActionNeed, NoCapabilityActionNeed(),
                outputTokens: 5, inputTokens: inputTokens.Value);
        }

        if (shouldCompact)
        {
            state.Chats.EnqueueResult(AiChatActions.Compaction,
                new CompactionResult { Summary = "CONTINUITY-SUMMARY" });
        }
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Second reply." });
        var second = await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                1,
                "Second topic message",
                []),
            ct);

        Assert.Null(second.ErrorCode);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
        var queue = GetRequiredService<System.Threading.Channels.Channel<KbCompactionRequest>>();
        Assert.Equal(shouldCompact, queue.Reader.TryRead(out var job));
        if (shouldCompact) await core.CompactKbHistoryInBackgroundAsync(job!, ct);
        Assert.Equal(shouldCompact ? 1 : 0, state.Chats.CallCount(AiChatActions.Compaction));
        var snapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        if (shouldCompact) Assert.Contains("CONTINUITY-SUMMARY", snapshot.CompactionSummary);
        else Assert.Null(snapshot.CompactionSummary);
        Assert.Equal(shouldCompact ? 2L : (long?)null, snapshot.CompactedThroughSequence);
        if (shouldCompact)
        {
            var nativeCall = state.Chats.Calls.Single(call => call.Action == AiChatActions.Compaction);
            Assert.Contains("First topic message", PromptText(nativeCall));
            Assert.Contains("\"toolCallRecordsIncluded\":false", PromptText(nativeCall));
            Assert.Contains("Tool-call records are omitted from this input and are not evidence that no tools were called",
                PromptText(nativeCall), StringComparison.Ordinal);
#pragma warning disable MAAI001
            Assert.Equal(Microsoft.Agents.AI.Compaction.SummarizationCompactionStrategy.DefaultSummarizationPrompt,
                nativeCall.Messages.Single(message => message.Role == ChatRole.System).Text);
            Assert.Equal(ChatRole.User, nativeCall.Messages[^1].Role);
            Assert.Equal(Microsoft.Agents.AI.Compaction.SummarizationCompactionStrategy.DefaultSummarizationPrompt,
                nativeCall.Messages[^1].Text);
#pragma warning restore MAAI001
            Assert.Null(nativeCall.Options?.ResponseFormat);
            Assert.Equal(5000, nativeCall.Options?.MaxOutputTokens);
            Assert.Contains(snapshot.Turns, turn => turn.Text == "First topic message" && turn.Reply == "First reply.");
        }
        var responseCall = state.Chats.Calls.Last(call => call.Action == AiChatActions.Response);
        var responsePrompt = string.Join("\n", responseCall.Messages
            .SelectMany(message => message.Contents)
            .OfType<TextContent>()
            .Select(content => content.Text));
        Assert.Contains("<conversation_summary>", responsePrompt);
        Assert.Contains("<recent_conversation_turns>", responsePrompt);
        Assert.Contains("<current_user_message>", responsePrompt);
        Assert.Contains("Second topic message", responsePrompt);
        Assert.DoesNotContain("CONTINUITY-SUMMARY", responsePrompt);
        Assert.Contains("First topic message", responsePrompt);
        Assert.Contains("First reply.", responsePrompt);
    }

    [Fact]
    public async Task TopicChangeDoesNotTriggerCompaction()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Start reply." });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "Start topic", []),
            ct);

        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            NoCapabilityActionNeed(ActionNeedTopicRelations.NewTopic));
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "New topic reply." });
        var changed = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "New topic", []),
            ct);
        Assert.Null(changed.ErrorCode);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
        var snapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Null(snapshot.CompactionSummary);
        Assert.Null(snapshot.CompactedThroughSequence);

        state.Chats.EnqueueJsonWithoutUsage(
            AiChatActions.ActionNeed,
            NoCapabilityActionNeed(ActionNeedTopicRelations.NewTopic));
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Third reply." });
        var third = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 2, "Another topic", []),
            ct);
        Assert.Null(third.ErrorCode);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
        var finalSnapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Null(finalSnapshot.CompactionSummary);
        Assert.Null(finalSnapshot.CompactedThroughSequence);
    }

    [Fact]
    public async Task KbSummaryOutputLimitIsSeparateFromNativeInputTrigger()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        await SetKbHistoryTokenLimitAsync(owner.UserId, 321, ct);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "First reply." });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "First topic", []),
            ct);

        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.ActionNeed, NoCapabilityActionNeed(), outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueResult(
            AiChatActions.Compaction,
            new CompactionResult { Summary = "FIRST-LIMITED-SUMMARY" });
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Second reply." });
        var second = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "Second topic", []),
            ct);
        Assert.Null(second.ErrorCode);

        await DrainKbCompactionAsync(ct);
        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.ActionNeed, NoCapabilityActionNeed(), outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueResult(
            AiChatActions.Compaction,
            new CompactionResult { Summary = "MERGED-LIMITED-SUMMARY" });
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Third reply." });
        var third = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 2, "Third topic", []),
            ct);
        Assert.Null(third.ErrorCode);
        await DrainKbCompactionAsync(ct);

        var compactionCalls = state.Chats.Calls
            .Where(call => call.Action == AiChatActions.Compaction)
            .ToArray();
        Assert.Equal(2, compactionCalls.Length);
        Assert.All(compactionCalls, call => Assert.Equal(321, call.Options?.MaxOutputTokens ?? 0));
        Assert.Contains("FIRST-LIMITED-SUMMARY", PromptText(compactionCalls[1]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task KbRawWindowUsesTenCompletedTurnsAndCurrentMessageOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var state = GetRequiredService<TestAiState>();
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        for (var index = 0; index < 12; index++)
        {
            state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
            state.Chats.EnqueueResult(AiChatActions.Response,
                new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = $"REPLY-{index:D2}" });
            var result = await core.RunOwnerAsync(new OwnerConversationRequest(
                owner.TenantId, owner.UserId, Guid.NewGuid(), index, $"USER-{index:D2}", []), ct);
            Assert.Null(result.ErrorCode);
        }

        var windowCall = state.Chats.Calls.Last(call => call.Action == AiChatActions.Response);
        var windowPrompt = PromptText(windowCall);
        Assert.Equal(10, windowCall.Messages.Count(message => message.Role == ChatRole.Assistant));
        Assert.DoesNotContain("USER-00", windowPrompt);
        for (var index = 1; index < 11; index++)
        {
            Assert.Contains($"USER-{index:D2}", windowPrompt);
            Assert.Contains($"REPLY-{index:D2}", windowPrompt);
        }
        Assert.Equal(1, windowPrompt.Split("USER-11").Length - 1);

        state.Chats.EnqueueJsonWithUsage(AiChatActions.ActionNeed, NoCapabilityActionNeed(),
            outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueResult(AiChatActions.Compaction,
            new CompactionResult { Summary = "EARLIER-CONVERSATION-SUMMARY" });
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "REPLY-12" });
        var compacted = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), 12, "USER-12", []), ct);
        Assert.Null(compacted.ErrorCode);
        await DrainKbCompactionAsync(ct);
        var compactionPrompt = PromptText(state.Chats.Calls.Single(call => call.Action == AiChatActions.Compaction));
        Assert.Contains("USER-00", compactionPrompt);
        Assert.Contains("REPLY-11", compactionPrompt);
        Assert.Contains("USER-12", compactionPrompt);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "REPLY-13" });
        var next = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), 13, "USER-13", []), ct);
        Assert.Null(next.ErrorCode);
        foreach (var call in state.Chats.Calls.TakeLast(2))
        {
            var prompt = PromptText(call);
            Assert.Contains("<conversation_summary>", prompt);
            Assert.Contains("EARLIER-CONVERSATION-SUMMARY", prompt);
            Assert.Contains("<recent_conversation_turns>", prompt);
            Assert.Contains("USER-12", prompt);
            Assert.Contains("REPLY-12", prompt);
            Assert.Contains("USER-11", prompt);
            Assert.Contains("REPLY-11", prompt);
            Assert.Equal(1, prompt.Split("USER-13").Length - 1);
            Assert.Contains("<current_user_message>", prompt);
        }
    }

    [Fact]
    public async Task ContinueTopicKeepsRawHistoryUncompactedEvenWithSmallSummaryLimit()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        await SetKbHistoryTokenLimitAsync(owner.UserId, 1, ct);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "First raw reply." });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "First raw topic message", []),
            ct);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Second raw reply." });
        var continued = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "Second raw topic message", []),
            ct);

        Assert.Null(continued.ErrorCode);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
        var snapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Null(snapshot.CompactionSummary);
        Assert.Null(snapshot.CompactedThroughSequence);
        var responsePrompt = PromptText(state.Chats.Calls.Last(call => call.Action == AiChatActions.Response));
        Assert.Contains("First raw topic message", responsePrompt);
        Assert.Contains("First raw reply.", responsePrompt);
        Assert.Equal(1, responsePrompt.Split("Second raw topic message").Length - 1);
    }

    [Fact]
    public async Task CompactionOutputAboveProviderLimitPreservesPublishedState()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Base reply." });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "Base topic", []),
            ct);

        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.ActionNeed, NoCapabilityActionNeed(), outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueResult(
            AiChatActions.Compaction,
            new CompactionResult { Summary = "BASE-SUMMARY" });
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "New topic reply." });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "New topic message", []),
            ct);
        await DrainKbCompactionAsync(ct);
        await SetKbHistoryTokenLimitAsync(owner.UserId, 321, ct);

        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.ActionNeed, NoCapabilityActionNeed(), outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.Compaction,
            new CompactionResult { Summary = "TOO-LARGE-SUMMARY" },
            322);
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Overflow turn reply." });
        var failed = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 2, "Overflow topic", []),
            ct);

        Assert.Null(failed.ErrorCode);
        Assert.Equal("Overflow turn reply.", failed.Turn.Reply);
        await Assert.ThrowsAnyAsync<Exception>(() => DrainKbCompactionAsync(ct));
        var snapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Contains("BASE-SUMMARY", snapshot.CompactionSummary);
        Assert.Equal(2, snapshot.CompactedThroughSequence);
        Assert.Contains(snapshot.Turns, turn => turn.Text == "Base topic");
        Assert.Contains(snapshot.Turns, turn => turn.Text == "New topic message");
        Assert.DoesNotContain("TOO-LARGE-SUMMARY", snapshot.CompactionSummary ?? string.Empty);
        var failedCompaction = state.Chats.Calls.Last(call => call.Action == AiChatActions.Compaction);
        Assert.Equal(321, failedCompaction.Options?.MaxOutputTokens);
    }

    [Fact]
    public async Task TruncatedCompactionOutputNeverPublishesSummaryAndPreservesRawHistory()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "First reply." });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "First raw message", []),
            ct);

        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.ActionNeed, NoCapabilityActionNeed(), outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueJsonWithUsage(
            AiChatActions.Compaction,
            new CompactionResult { Summary = "TRUNCATED-SUMMARY" },
            10,
            ChatFinishReason.Length);
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Next reply." });
        var failed = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "Next topic", []),
            ct);

        Assert.Null(failed.ErrorCode);
        Assert.Equal("Next reply.", failed.Turn.Reply);
        await Assert.ThrowsAnyAsync<Exception>(() => DrainKbCompactionAsync(ct));
        var snapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Null(snapshot.CompactionSummary);
        Assert.Null(snapshot.CompactedThroughSequence);
        Assert.Contains(snapshot.Turns, turn => turn.Text == "First raw message");
        Assert.Contains(snapshot.Turns, turn => turn.Text == "Next topic");
    }

    [Theory]
    [InlineData("provider")]
    [InlineData("empty")]
    [InlineData("truncated")]
    public async Task NativeCompactionFailurePreservesStoredHistory(string failure)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var state = GetRequiredService<TestAiState>();
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Original reply" });
        await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "Original message", []), ct);
        state.Chats.EnqueueJsonWithUsage(AiChatActions.ActionNeed, NoCapabilityActionNeed(),
            outputTokens: 5, inputTokens: 5000);
        if (failure == "provider")
        {
            state.Chats.EnqueueException(AiChatActions.Compaction, new InvalidOperationException("Provider failed"));
        }
        else if (failure == "empty")
        {
            state.Chats.EnqueueText(AiChatActions.Compaction, "");
        }
        else
        {
            state.Chats.EnqueueJsonWithUsage(AiChatActions.Compaction,
                new CompactionResult { Summary = "Incomplete" }, 5, ChatFinishReason.Length);
        }
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Current reply" });
        var result = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "Current message", []), ct);
        Assert.Null(result.ErrorCode);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
        await Assert.ThrowsAnyAsync<Exception>(() => DrainKbCompactionAsync(ct));
        var snapshot = await GetRequiredService<ConversationStore>().ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Null(snapshot.CompactionSummary);
        Assert.Null(snapshot.CompactedThroughSequence);
        Assert.Contains(snapshot.Turns, turn => turn.Text == "Original message" && turn.Reply == "Original reply");
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.Compaction));
    }

    private async Task DrainKbCompactionAsync(CancellationToken cancellationToken)
    {
        var queue = GetRequiredService<System.Threading.Channels.Channel<KbCompactionRequest>>();
        Assert.True(queue.Reader.TryRead(out var job));
        await GetRequiredService<ConversationCore>().CompactKbHistoryInBackgroundAsync(job!, cancellationToken);
    }

    [Fact]
    public async Task KbManagementDoesNotInheritContactIntakeInstructions()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var policies = GetRequiredService<PersonalizationStore>();
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        await policies.PatchAsync(owner.TenantId, owner.UserId, new PersonalizationPatch
        {
            ResponseInstructionSpecified = true,
            ResponseInstruction = "CUSTOMER INTAKE: ask the customer for hair photos."
        }, cancellationToken: ct);
        var kb = await policies.ReadPolicyAsync(owner.TenantId, owner.UserId,
            PersonalizationChannelRegistry.KbChatKey, ct);
        var dm = await policies.ReadPolicyAsync(owner.TenantId, owner.UserId, "instagram.dm", ct);
        Assert.DoesNotContain("CUSTOMER INTAKE", kb.ComposeReplyInstructions(PersonalizationInstructionKeys.Response));
        Assert.Contains("CUSTOMER INTAKE", dm.ComposeReplyInstructions(PersonalizationInstructionKeys.Response));
        Assert.Equal(kb.ResponseInstruction, dm.ResponseInstruction);
        Assert.Contains(kb.ToneText, kb.ComposeReplyInstructions(PersonalizationInstructionKeys.Response));
        var routingSchema = AIJsonUtilities.CreateJsonSchema(typeof(ActionNeedDecision)).GetRawText();
        Assert.Contains("personalization changes belong to settings", routingSchema);
        Assert.Contains("apply_settings", routingSchema);
    }

    [Fact]
    public async Task BackgroundCompactionAllowsAnotherTurnAndPreservesConcurrentHistory()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        state.Chats.EnqueueJsonWithUsage(AiChatActions.ActionNeed, NoCapabilityActionNeed(),
            outputTokens: 5, inputTokens: 5000);
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "First reply" });
        var first = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), 0, "First message", []), ct);
        Assert.Null(first.ErrorCode);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));

        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        state.Chats.CompactionGate = release.Task;
        state.Chats.EnqueueText(AiChatActions.Compaction, "Earlier summary");
        var worker = DrainKbCompactionAsync(ct);
        await state.Chats.CompactionStarted.Task.WaitAsync(ct);
        Assert.False(worker.IsCompleted);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, NoCapabilityActionNeed());
        state.Chats.EnqueueResult(AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Second reply" });
        var second = await core.RunOwnerAsync(new OwnerConversationRequest(
            owner.TenantId, owner.UserId, Guid.NewGuid(), 1, "Concurrent message", []), ct);
        Assert.Null(second.ErrorCode);
        Assert.False(worker.IsCompleted);
        release.SetResult();
        await worker;

        var snapshot = await store.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Equal(2, snapshot.Head);
        Assert.Equal(1, snapshot.CompactedThroughSequence);
        Assert.Contains("Earlier summary", snapshot.CompactionSummary);
        Assert.Contains(snapshot.Turns, turn => turn.Text == "First message" && turn.Reply == "First reply");
        Assert.Contains(snapshot.Turns, turn => turn.Text == "Concurrent message" && turn.Reply == "Second reply");
        Assert.False(await store.PublishKbCompactionAsync(owner.TenantId, owner.UserId,
            0, 2, "Stale summary", ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KbNoReplyBecomesTerminalModelErrorBeforePersistence(bool selectedNode)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var id = Guid.NewGuid();
        const string message = "Keep this conversation context.";
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, selectedNode
            ? ActionNeedFor(id.ToString("D"), message, ConversationCapabilities.Settings)
            : NoCapabilityActionNeed());
        var response = new NodeResponse { Disposition = NodeResponseDispositions.NoReply };
        if (selectedNode)
        {
            state.Chats.EnqueueResult(AiChatActions.Settings, new SelectedNodeResult
            {
                Outcome = SelectedNodeOutcomes.NoOp,
                Response = response
            });
        }
        else
        {
            state.Chats.EnqueueResult(AiChatActions.Response, response);
        }
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var outcome = await GetRequiredService<ConversationCore>().RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, id, 0, message, []), ct);
        Assert.Equal("business.invalid_model_response", outcome.ErrorCode);
        Assert.Equal(502, outcome.FailureStatus);
        Assert.Null(outcome.Turn.Reply);
        Assert.False(outcome.MemoryChanged);
        var snapshot = await GetRequiredService<ConversationStore>().ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Equal(1, snapshot.Head);
        Assert.Equal(message, Assert.Single(snapshot.Turns).Text);
        Assert.Equal(2, state.Chats.Calls.Count);
        var call = state.Chats.Calls[^1];
        var schema = selectedNode
            ? call.Options!.Tools!.OfType<AIFunctionDeclaration>().Single(tool => tool.Name == "complete_result").JsonSchema
                .GetProperty("properties").GetProperty("result").GetProperty("properties").GetProperty("response")
            : Assert.IsType<ChatResponseFormatJson>(call.Options!.ResponseFormat).Schema!.Value;
        var properties = schema.GetProperty("properties");
        Assert.Equal(KbReplyDispositions, properties.GetProperty("disposition").GetProperty("enum")
            .EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("string", properties.GetProperty("text").GetProperty("type").GetString());
        Assert.Equal(1, properties.GetProperty("text").GetProperty("minLength").GetInt32());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task CalendarStatusAndReadRecoveryKeepReplyOwnership(bool status, bool suppliedReply)
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var id = Guid.NewGuid();
        const string message = "Is my Calendar connected? Do not create an appointment.";
        const string reply = "Your Google Calendar is not connected.";
        state.Chats.EnqueueResult(AiChatActions.ActionNeed,
            ActionNeedFor(id.ToString("D"), message, ConversationCapabilities.Calendar));
        state.Chats.EnqueueFunctionCall(AiChatActions.Calendar, "read",
            status ? "calendar_get_status" : "calendar_list_events",
            status ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["timeMin"] = null, ["timeMax"] = null });
        state.Chats.EnqueueResult(AiChatActions.Calendar, new SelectedNodeResult
        {
            Outcome = status ? SelectedNodeOutcomes.Succeeded : SelectedNodeOutcomes.AwaitingAuthorization,
            Response = suppliedReply ? new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = reply } : null
        });
        if (!suppliedReply)
        {
            state.Chats.EnqueueResult(AiChatActions.Response,
                new NodeResponse { Disposition = NodeResponseDispositions.Clarify, Text = reply });
        }
        using var tenant = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var outcome = await GetRequiredService<ConversationCore>().RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, id, 0, message, []), ct);
        Assert.Null(outcome.ErrorCode);
        Assert.Equal(reply, outcome.Turn.Reply);
        Assert.False(outcome.MemoryChanged);
        Assert.Equal(suppliedReply ? 0 : 1, state.Chats.CallCount(AiChatActions.Response));
        var calendarCalls = state.Chats.Calls.Where(call => call.Action == AiChatActions.Calendar).ToArray();
        Assert.Equal(2, calendarCalls.Length);
        Assert.DoesNotContain(calendarCalls, call => call.Messages.SelectMany(message => message.Contents)
            .OfType<FunctionCallContent>().Any(content => content.Name == "calendar_create_event"));
    }

    [Fact]
    public async Task MalformedOrContradictoryActionNeedFailsSafelyWithoutKnowledgeWrite()
    {
        var ct = TestContext.Current.CancellationToken;
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var state = GetRequiredService<TestAiState>();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var owner = await CreateOwnerAsync(ct);
            var clientMessageId = Guid.NewGuid();
            ActionNeedDecision malformed = attempt == 0
                ? new ActionNeedDecision
                {
                    PendingRelation = ActionNeedPendingRelations.None,
                    TopicRelation = ActionNeedTopicRelations.Continue,
                    KnowledgeAnswer = true,
                    Occurrences = []
                }
                : new ActionNeedDecision
                {
                    PendingRelation = ActionNeedPendingRelations.None,
                    TopicRelation = ActionNeedTopicRelations.Continue,
                    KnowledgeAnswer = true,
                    Occurrences =
                    [
                        new ActionNeedOccurrence
                        {
                            Capability = ConversationCapabilities.KnowledgeAnswer,
                            SourceRefs =
                            [
                                new ConversationSourceReference
                                {
                                    MessageId = clientMessageId.ToString("D"),
                                    TextField = ConversationTextFields.Text,
                                    Start = 0,
                                    End = "When do you open?".Length
                                }
                            ],
                            DependsOn = [0]
                        }
                    ]
                };
            state.Chats.EnqueueResult(AiChatActions.ActionNeed, malformed);
            using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
            var outcome = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    owner.TenantId,
                    owner.UserId,
                    clientMessageId,
                    0,
                    "When do you open?",
                    []),
                ct);

            Assert.Equal("business.invalid_model_response", outcome.ErrorCode);
            Assert.Equal(502, outcome.FailureStatus);
            Assert.False(outcome.MemoryChanged);
            Assert.Null(outcome.Turn.Reply);
            Assert.Empty(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        }

        Assert.Equal(2, state.Chats.CallCount(AiChatActions.ActionNeed));
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.KnowledgeRead));
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.KnowledgeUpdate));
    }

    [Fact]
    public async Task MultiplePendingClarificationsRequireExplicitSourceTurn()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);

        var firstId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(firstId.ToString("D"), "We open on weekdays.", ConversationCapabilities.KnowledgeAnswer));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "We open on weekdays.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Which weekdays?",
                outcome: SelectedNodeOutcomes.AwaitingInput,
                missingFields: [UnresolvedNeedKinds.Scope],
                disposition: NodeResponseDispositions.Clarify));
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, firstId, 0, "We open on weekdays.", []),
            ct);

        var secondId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedWithPending(
                ActionNeedPendingRelations.Unrelated,
                null,
                ActionNeedFor(secondId.ToString("D"), "Our prices vary.", ConversationCapabilities.KnowledgeAnswer)));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "Our prices vary.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Which service do you mean?",
                outcome: SelectedNodeOutcomes.AwaitingInput,
                missingFields: [UnresolvedNeedKinds.Scope],
                disposition: NodeResponseDispositions.Clarify));
        await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, secondId, 1, "Our prices vary.", []),
            ct);

        var twoPending = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.NotNull(twoPending.PendingState);
        using (var pendingDocument = JsonDocument.Parse(twoPending.PendingState!))
        {
            Assert.Equal(2, pendingDocument.RootElement.GetArrayLength());
        }

        var knowledgeReadsBeforeAmbiguous = state.Chats.CallCount(AiChatActions.KnowledgeRead);
        var answerId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            NoCapabilityActionNeed(
                pendingRelation: ActionNeedPendingRelations.Answer));
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Clarify, Text = "Which question do you mean?" });
        var ambiguous = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, answerId, 2, "Every weekday.", []),
            ct);

        Assert.Null(ambiguous.ErrorCode);
        Assert.Equal("Which question do you mean?", ambiguous.Turn.Reply);
        Assert.Equal(knowledgeReadsBeforeAmbiguous, state.Chats.CallCount(AiChatActions.KnowledgeRead));
        var stillPending = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        using (var pendingDocument = JsonDocument.Parse(stillPending.PendingState!))
        {
            Assert.Equal(2, pendingDocument.RootElement.GetArrayLength());
        }

        Guid firstSourceTurnId;
        Guid secondSourceTurnId;
        using (var pendingDocument = JsonDocument.Parse(stillPending.PendingState!))
        {
            firstSourceTurnId = Guid.Parse(
                pendingDocument.RootElement[0].GetProperty("sourceTurnId").GetString()!);
            secondSourceTurnId = Guid.Parse(
                pendingDocument.RootElement[1].GetProperty("sourceTurnId").GetString()!);
        }

        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            NoCapabilityActionNeed(
                pendingRelation: ActionNeedPendingRelations.Answer,
                pendingSourceTurnId: firstSourceTurnId.ToString("D")));
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.Answer, Text = "Noted for every weekday." });
        var answered = await core.RunOwnerAsync(
            new OwnerConversationRequest(owner.TenantId, owner.UserId, Guid.NewGuid(), 3, "Every weekday.", []),
            ct);

        Assert.Null(answered.ErrorCode);
        var remaining = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.NotNull(remaining.PendingState);
        using (var pendingDocument = JsonDocument.Parse(remaining.PendingState!))
        {
            var entry = Assert.Single(pendingDocument.RootElement.EnumerateArray());
            Assert.Equal(secondSourceTurnId, Guid.Parse(entry.GetProperty("sourceTurnId").GetString()!));
        }
    }

    [Fact]
    public async Task LegacyBackfillKeepsOnlyEffectiveApprovedFactsAndReportsAmbiguity()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = await CreateOwnerAsync(ct);
        var second = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var now = DateTimeOffset.UtcNow;
        var supersededId = Guid.NewGuid();
        var currentId = Guid.NewGuid();
        var expiredId = Guid.NewGuid();
        var conflictOne = Guid.NewGuid();
        var conflictTwo = Guid.NewGuid();
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumKnowledgeDbContext>>().GetDbContextAsync();
            await InsertLegacyAsync(db, supersededId, first.TenantId, "services", "Old haircut price 40.", 1,
                "superseded", now.AddDays(-3), now.AddDays(-1), now.AddDays(-3), ct);
            await InsertLegacyAsync(db, currentId, first.TenantId, "services", "Short haircut price is 50 dollars.", 2,
                "approved", now.AddDays(-1), null, now, ct);
            await InsertLegacyAsync(db, expiredId, first.TenantId, "hours", "Expired opening hours.", 1,
                "approved", now.AddDays(-3), now.AddHours(-1), now.AddDays(-3), ct);
            await uow.CompleteAsync(ct);
        }

        Assert.Equal(0, await BusinessMemoryBackfill.RunAsync(ServiceProvider, ct));
        var queryVector = (await state.Embeddings.GenerateAsync(
            ["short haircut price"],
            cancellationToken: ct))[0].Vector.ToArray();
        using (GetRequiredService<ICurrentTenant>().Change(first.TenantId))
        {
            var active = Assert.Single(await store.ReadActiveItemsAsync(first.TenantId, ct));
            Assert.Equal("Short haircut price is 50 dollars.", active.Statement);
            Assert.Equal("services", active.LegacyKey);
            Assert.Equal("approved", active.LegacyStatus);
            var page = await store.ReadCandidatePageAsync(
                first.TenantId,
                queryVector,
                BusinessMemoryStore.EmbeddingProfile(state.Options),
                [],
                null,
                1,
                ct);
            Assert.Equal(active.Statement, Assert.Single(page.Items).Statement);
        }

        Assert.Equal(0, await BusinessMemoryBackfill.RunAsync(ServiceProvider, ct));
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumKnowledgeDbContext>>().GetDbContextAsync();
            await InsertLegacyAsync(db, conflictOne, second.TenantId, "conflicting rules", "First active rule.", 1,
                "approved", now.AddHours(-2), null, now.AddHours(-2), ct);
            await InsertLegacyAsync(db, conflictTwo, second.TenantId, "conflicting rules", "Second active rule.", 2,
                "approved", now.AddHours(-1), null, now.AddHours(-1), ct);
            await uow.CompleteAsync(ct);
        }
        Assert.Equal(2, await BusinessMemoryBackfill.RunAsync(ServiceProvider, ct));
        using (GetRequiredService<ICurrentTenant>().Change(second.TenantId))
        {
            Assert.Empty(await store.ReadActiveItemsAsync(second.TenantId, ct));
        }
    }

    [Fact]
    public async Task PersonalizationAndPrivateMediaUseTheAuthenticatedOwnerScope()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var other = await CreateOwnerAsync(ct);
        var sessions = GetRequiredService<VitreumRequestSession>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var mediaId = Guid.NewGuid();
        var bytes = new byte[] { 7, 8, 9 };

        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            await conversationStore.CommitKbTurnAsync(
                new BusinessMemoryCommitRequest(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    0,
                    null,
                    "Reference photo",
                    [new BusinessMemoryMediaInput(mediaId, "image/jpeg", bytes)],
                    "Saved the photo.",
                    null,
                    null),
                cancellationToken: ct);
        }

        var personalization = new PersonalizationController(
            sessions,
            GetRequiredService<PersonalizationStore>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        Assert.IsType<UnauthorizedResult>((await personalization.Read(ct)).Result);
        personalization.Request.Headers.Cookie = $"vitreum_session={owner.Session:N}";
        personalization.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        var initial = (await personalization.Read(ct)).Value!;
        Assert.Equal("match", initial.ToneKey);
        Assert.Contains(initial.Tones, tone => tone.Key == "match" && tone.Text.Length > 0);
        Assert.Contains(
            PersonalizationCapabilities.Handoff,
            initial.Channels.Single(item =>
                item.ChannelKey == PersonalizationChannelRegistry.InstagramDmKey).ServerCapabilities);
        Assert.Contains(
            PersonalizationCapabilities.Handoff,
            initial.Channels.Single(item =>
                item.ChannelKey == PersonalizationChannelRegistry.InstagramCommentKey).ServerCapabilities);
        Assert.DoesNotContain(
            PersonalizationCapabilities.Handoff,
            initial.Channels.Single(item =>
                item.ChannelKey == PersonalizationChannelRegistry.KbChatKey).ServerCapabilities);
        Assert.Contains(initial.NodeInstructions, node =>
            node.NodeKey == PersonalizationInstructionKeys.Handoff);
        var formal = new UpdatePersonalizationRequest { ToneKey = "formal" };
        formal.Present.Add(nameof(UpdatePersonalizationRequest.ToneKey));
        Assert.Equal("formal", (await personalization.Update(formal, ct)).Value!.ToneKey);
        var invalidTone = new UpdatePersonalizationRequest { ToneKey = "loud" };
        invalidTone.Present.Add(nameof(UpdatePersonalizationRequest.ToneKey));
        Assert.Equal(400, Assert.IsType<ObjectResult>((await personalization.Update(invalidTone, ct)).Result).StatusCode);
        var operatorPatch = new UpdatePersonalizationRequest
        {
            NodeInstructions = [new UpdatePersonalizationNodeInstructionRequest
            {
                NodeKey = PersonalizationInstructionKeys.ActionNeed,
                Text = "replace operator"
            }]
        };
        Assert.Equal(400, Assert.IsType<ObjectResult>((await personalization.Update(operatorPatch, ct)).Result).StatusCode);

        var media = new PrivateMemoryMediaController(sessions, conversationStore)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        Assert.IsType<UnauthorizedResult>(await media.Content(mediaId, ct));
        media.Request.Headers.Cookie = $"vitreum_session={owner.Session:N}";
        var file = Assert.IsType<FileContentResult>(await media.Content(mediaId, ct));
        Assert.Equal(bytes, file.FileContents);
        Assert.Equal("image/jpeg", file.ContentType);

        media.Request.Headers.Cookie = $"vitreum_session={other.Session:N}";
        Assert.IsType<NotFoundResult>(await media.Content(mediaId, ct));
    }

    [Fact]
    public void PersonalizationRequestSerializationPreservesPatchFieldsAndNulls()
    {
        var request = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {
              "toneKey": "formal",
              "emoji": null,
              "channels": [
                {
                  "channelKey": "instagram.dm",
                  "responsePolicy": "DM policy",
                  "toneKey": null,
                  "allowedCapabilities": ["knowledge.read"]
                }
              ],
              "nodeInstructions": [
                { "nodeKey": "knowledge.read", "text": null }
              ]
            }
            """)!;

        var json = JsonSerializer.Serialize(request);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("formal", root.GetProperty("toneKey").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("emoji").ValueKind);
        Assert.False(root.TryGetProperty("warmth", out _));
        var channel = root.GetProperty("channels")[0];
        Assert.Equal("instagram.dm", channel.GetProperty("channelKey").GetString());
        Assert.Equal("DM policy", channel.GetProperty("responsePolicy").GetString());
        Assert.Equal(JsonValueKind.Null, channel.GetProperty("toneKey").ValueKind);
        Assert.Equal("knowledge.read", channel.GetProperty("allowedCapabilities")[0].GetString());
        var node = root.GetProperty("nodeInstructions")[0];
        Assert.Equal("knowledge.read", node.GetProperty("nodeKey").GetString());
        Assert.Equal(JsonValueKind.Null, node.GetProperty("text").ValueKind);
    }

    [Fact]
    public async Task PersonalizationPatchSemanticsAndTokenLimitResolution()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var other = await CreateOwnerAsync(ct);
        var controller = CreatePersonalizationController(owner);
        var store = GetRequiredService<PersonalizationStore>();

        var initialPatch = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {
              "responseInstruction": "initial preference",
              "toneKey": "formal",
              "toneText": "custom formal tone",
              "warmth": "",
              "channels": [
                {
                  "channelKey": "instagram.dm",
                  "responsePolicy": "DM policy",
                  "toneKey": "formal",
                  "allowedCapabilities": ["knowledge.read"]
                },
                {
                  "channelKey": "instagram.comment",
                  "responsePolicy": "Comment policy"
                }
              ]
            }
            """)!;
        var updated = (await controller.Update(initialPatch, ct)).Value!;
        Assert.Equal("initial preference", updated.ResponseInstruction);
        Assert.Equal("formal", updated.ToneKey);
        Assert.Equal("custom formal tone", updated.ToneText);
        Assert.Equal(string.Empty, updated.Warmth);
        var dm = updated.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramDmKey);
        Assert.Equal("DM policy", dm.ResponsePolicy);
        Assert.True(dm.ResponsePolicyOverridden);
        Assert.Equal("formal", dm.ToneKey);
        Assert.Equal(KnowledgeReadCapability, dm.AllowedCapabilities);
        Assert.Equal(
            "Comment policy",
            updated.Channels.Single(item =>
                item.ChannelKey == PersonalizationChannelRegistry.InstagramCommentKey).ResponsePolicy);

        var kbPatch = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"channels":[{"channelKey":"internal.kb_chat","responsePolicy":"KB policy"}]}
            """)!;
        var merged = (await controller.Update(kbPatch, ct)).Value!;
        Assert.Equal("initial preference", merged.ResponseInstruction);
        Assert.Equal("DM policy", merged.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramDmKey).ResponsePolicy);
        Assert.Equal("Comment policy", merged.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramCommentKey).ResponsePolicy);
        Assert.Equal("KB policy", merged.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.KbChatKey).ResponsePolicy);

        var emptyInstruction = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"responseInstruction":""}
            """)!;
        var emptied = (await controller.Update(emptyInstruction, ct)).Value!;
        Assert.Equal(string.Empty, emptied.ResponseInstruction);
        var emojiOnly = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"emoji":"none"}
            """)!;
        var afterEmoji = (await controller.Update(emojiOnly, ct)).Value!;
        Assert.Equal(string.Empty, afterEmoji.ResponseInstruction);
        Assert.Equal("none", afterEmoji.Emoji);

        var emptyNode = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"nodeInstructions":[{"nodeKey":"knowledge.read","text":""}]}
            """)!;
        var nodeEmptied = (await controller.Update(emptyNode, ct)).Value!;
        Assert.Equal(string.Empty, nodeEmptied.NodeInstructions.Single(item =>
            item.NodeKey == PersonalizationInstructionKeys.KnowledgeRead).OverrideText);
        var omittedNodeText = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"nodeInstructions":[{"nodeKey":"knowledge.read"}]}
            """)!;
        var nodeUnchanged = (await controller.Update(omittedNodeText, ct)).Value!;
        Assert.Equal(string.Empty, nodeUnchanged.NodeInstructions.Single(item =>
            item.NodeKey == PersonalizationInstructionKeys.KnowledgeRead).OverrideText);
        var clearedNode = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"nodeInstructions":[{"nodeKey":"knowledge.read","text":null}]}
            """)!;
        var nodeCleared = (await controller.Update(clearedNode, ct)).Value!;
        Assert.Null(nodeCleared.NodeInstructions.Single(item =>
            item.NodeKey == PersonalizationInstructionKeys.KnowledgeRead).OverrideText);

        var resetChannel = JsonSerializer.Deserialize<UpdatePersonalizationRequest>("""
            {"channels":[{"channelKey":"instagram.dm","toneKey":null,"responsePolicy":null}]}
            """)!;
        var reset = (await controller.Update(resetChannel, ct)).Value!;
        var resetDm = reset.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramDmKey);
        Assert.Null(resetDm.ToneKey);
        Assert.Equal("formal", resetDm.EffectiveToneKey);
        Assert.False(resetDm.ResponsePolicyOverridden);
        Assert.Contains("Instagram DM", resetDm.ResponsePolicy ?? string.Empty);
        Assert.Equal("Comment policy", reset.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramCommentKey).ResponsePolicy);

        Assert.Equal(5000, await store.ResolveChatHistoryTokenLimitAsync(owner.UserId, ct));
        Assert.Equal(5000, await store.ResolveChatHistoryTokenLimitAsync(other.UserId, ct));
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumAiDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "VitreumOperatorSetting" ("Id", "Key", "UserId", "Value")
                VALUES ({Guid.NewGuid()}, {OperatorSettingKeys.KbChatHistoryTokenLimit}, {owner.UserId}, {"321"})
                """, ct);
            await uow.CompleteAsync(ct);
        }

        Assert.Equal(321, await store.ResolveChatHistoryTokenLimitAsync(owner.UserId, ct));
        Assert.Equal(5000, await store.ResolveChatHistoryTokenLimitAsync(other.UserId, ct));
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumAiDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "VitreumOperatorSetting"
                SET "Value" = {"0"}
                WHERE "Key" = {OperatorSettingKeys.KbChatHistoryTokenLimit}
                  AND "UserId" = {owner.UserId}
                """, ct);
            await uow.CompleteAsync(ct);
        }

        await Assert.ThrowsAsync<PersonalizationConfigurationException>(() =>
            store.ResolveChatHistoryTokenLimitAsync(owner.UserId, ct));
    }

    [Fact]
    public async Task VitreumUserSalonFixtureAppliesSampleKnowledgeAndPersonalization()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var fixturePath = Path.Combine(
            AppContext.BaseDirectory,
            "Fixtures",
            "vitreum_1-salon.json");
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(fixturePath, ct));
        var root = fixture.RootElement;
        Assert.Equal("vitreum_1", root.GetProperty("account").GetProperty("username").GetString());

        var personalization = JsonSerializer.Deserialize<UpdatePersonalizationRequest>(
            root.GetProperty("personalization").GetRawText())!;
        var updated = (await CreatePersonalizationController(owner).Update(personalization, ct)).Value!;
        Assert.Equal("match", updated.ToneKey);
        Assert.Contains("عزیزم", updated.ToneText);
        Assert.Contains("عکس واضح از پشت سر مو", updated.ResponseInstruction);
        Assert.Contains("بدون تیتر", updated.HeadersAndLists);
        Assert.Contains("🪷", updated.Emoji);

        var dm = updated.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramDmKey);
        Assert.Contains(PersonalizationCapabilities.Handoff, dm.ServerCapabilities);
        Assert.Contains(PersonalizationCapabilities.Handoff, dm.AllowedCapabilities);
        Assert.Contains("عکس واضح از پشت سر مو", dm.ResponsePolicy);
        Assert.Contains("تست مو", dm.ResponsePolicy);

        var comment = updated.Channels.Single(item =>
            item.ChannelKey == PersonalizationChannelRegistry.InstagramCommentKey);
        Assert.Contains("قیمت عمومی اعلام نکن", comment.ResponsePolicy);
        Assert.Contains("دایرکت", comment.ResponsePolicy);

        var handoff = updated.NodeInstructions.Single(item =>
            item.NodeKey == PersonalizationInstructionKeys.Handoff);
        Assert.Contains("request_handoff", handoff.OverrideText ?? string.Empty);
        Assert.Contains("حدس نزن", handoff.OverrideText ?? string.Empty);
        Assert.Contains("ادعا نکن", handoff.OverrideText ?? string.Empty);

        var statements = root.GetProperty("knowledgeBase")
            .EnumerateArray()
            .Select(item => item.GetString()!)
            .ToArray();
        Assert.NotEmpty(statements);
        long head = 0;
        foreach (var statement in statements)
        {
            var commit = await CommitMemoryAsync(owner, statement, head, ct);
            head = commit.Head;
        }

        var store = GetRequiredService<BusinessMemoryStore>();
        var active = await store.ReadActiveItemsAsync(owner.TenantId, ct);
        Assert.Equal(statements.Length, active.Count);
        Assert.All(statements, statement =>
            Assert.Contains(active, item => item.Statement == statement));
        Assert.Contains(active, item => item.Statement.Contains("عمارت طوبی"));
        Assert.Contains(active, item => item.Statement.Contains("امبره اسکاتلندی"));
        Assert.Contains(active, item => item.Statement.Contains("کامنت‌ها قیمت اعلام نکن"));
        Assert.Contains(active, item => item.Statement.Contains("فرمول و ترکیب دقیق رنگ"));

        var forbidden = root.GetProperty("forbiddenPhrases")
            .EnumerateArray()
            .Select(item => item.GetString()!)
            .ToArray();
        Assert.NotEmpty(forbidden);
        Assert.All(statements, statement =>
            Assert.DoesNotContain(forbidden, phrase => statement.Contains(phrase)));
        var personalizationText = root.GetProperty("personalization").GetRawText();
        Assert.All(forbidden, phrase =>
            Assert.DoesNotContain(phrase, personalizationText));

        var scenarios = root.GetProperty("scenarios");
        Assert.Contains("عکس واضح از پشت سر مو", scenarios.GetProperty("dmColorPrice").GetRawText());
        Assert.Contains("دایرکت", scenarios.GetProperty("commentPriceInquiry").GetRawText());
        Assert.Contains("request_handoff", scenarios.GetProperty("handoffColorFormula").GetRawText());
    }

    [Fact]
    public async Task SettingsChatUsesSharedWriterAndCommittedPolicyInSameAttempt()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var state = GetRequiredService<TestAiState>();
        var clientMessageId = Guid.NewGuid();
        var message = "From now on be concise and start with Bonjour.";
        var reference = new ConversationSourceReference
        {
            MessageId = clientMessageId.ToString("D"),
            TextField = ConversationTextFields.Text,
            Start = 0,
            End = message.Length
        };
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            new ActionNeedDecision
            {
                PendingRelation = ActionNeedPendingRelations.None,
                TopicRelation = ActionNeedTopicRelations.Continue,
                KnowledgeAnswer = true,
                Settings = true,
                Occurrences =
                [
                    new ActionNeedOccurrence
                    {
                        Capability = ConversationCapabilities.Settings,
                        SourceRefs = [reference],
                        DependsOn = []
                    },
                    new ActionNeedOccurrence
                    {
                        Capability = ConversationCapabilities.KnowledgeAnswer,
                        SourceRefs = [reference],
                        DependsOn = []
                    }
                ]
            });
        state.Chats.EnqueueFunctionCall(
            AiChatActions.Settings,
            "settings-1",
            "apply_settings",
            new Dictionary<string, object?>
            {
                ["changes"] = new[]
                {
                    new SettingsChangeInput
                    {
                        Field = "responseInstruction",
                        Value = "Be concise and start with Bonjour."
                    }
                }
            });
        state.Chats.EnqueueResult(
            AiChatActions.Settings,
            new SelectedNodeResult
            {
                Outcome = SelectedNodeOutcomes.Succeeded,
                Response = new NodeResponse
                {
                    Disposition = NodeResponseDispositions.Answer,
                    Text = "Saved the response preference."
                }
            });
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "What is the rule?");
        state.Chats.EnqueueResult(AiChatActions.KnowledgeRead, KnowledgeResult("No confirmed facts found."));
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse
            {
                Disposition = NodeResponseDispositions.Answer,
                Text = "Bonjour — no confirmed fact was found."
            });

        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            var result = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    owner.TenantId,
                    owner.UserId,
                    clientMessageId,
                    0,
                    message,
                    []),
                ct);
            Assert.Null(result.ErrorCode);
            Assert.Equal("Bonjour — no confirmed fact was found.", result.Turn.Reply);
            var personalization = (await CreatePersonalizationController(owner).Read(ct)).Value!;
            Assert.Equal("Be concise and start with Bonjour.", personalization.ResponseInstruction);
            var responsePrompt = PromptText(
                state.Chats.Calls.Last(call => call.Action == AiChatActions.Response));
            // Customer-facing response instructions belong to external channels and are
            // intentionally withheld from KB-management replies (see
            // KbManagementDoesNotInheritContactIntakeInstructions).
            Assert.DoesNotContain("Be concise and start with Bonjour.", responsePrompt);
        }
    }

    [Fact]
    public async Task PendingClarificationReloadsRelatedItemsBeforeSearch()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var state = GetRequiredService<TestAiState>();
        await CommitMemoryAsync(owner, "We open at 9.", 0, ct);
        await CommitMemoryAsync(owner, "Prices vary by service.", 1, ct);
        var active = await store.ReadActiveItemsAsync(owner.TenantId, ct);
        var related = active.Single(item => item.Statement == "We open at 9.");
        var other = active.Single(item => item.Statement == "Prices vary by service.");

        var firstId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                firstId.ToString("D"),
                "We open at 9.",
                ConversationCapabilities.KnowledgeAnswer));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "We open at 9.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Which weekdays?",
                judgments: Relevant(related.ItemId),
                outcome: SelectedNodeOutcomes.AwaitingInput,
                missingFields: [UnresolvedNeedKinds.Scope],
                disposition: NodeResponseDispositions.Clarify));
        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            var clarification = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    owner.TenantId,
                    owner.UserId,
                    firstId,
                    2,
                    "We open at 9.",
                    []),
                ct);
            Assert.Null(clarification.ErrorCode);
        }

        var pendingSnapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.NotNull(pendingSnapshot.PendingState);
        string sourceTurnId;
        using (var pendingDocument = JsonDocument.Parse(pendingSnapshot.PendingState!))
        {
            var entry = Assert.Single(pendingDocument.RootElement.EnumerateArray());
            sourceTurnId = entry.GetProperty("sourceTurnId").GetString()!;
            Assert.Contains(
                related.ItemId,
                entry.GetProperty("relatedItemIds").EnumerateArray().Select(item => item.GetGuid()));
        }

        var secondId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedWithPending(
                ActionNeedPendingRelations.Answer,
                sourceTurnId,
                ActionNeedFor(
                    secondId.ToString("D"),
                    "Prices vary by service.",
                    ConversationCapabilities.KnowledgeAnswer)));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "Prices vary by service.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "We open weekdays at 9.",
                [related.ItemId],
                [
                    new SearchMemoryJudgment
                    {
                        ItemId = related.ItemId,
                        Relevance = SearchRelevance.Relevant
                    },
                    new SearchMemoryJudgment
                    {
                        ItemId = other.ItemId,
                        Relevance = SearchRelevance.Irrelevant
                    }
                ]));
        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            var answered = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    owner.TenantId,
                    owner.UserId,
                    secondId,
                    3,
                    "Prices vary by service.",
                    []),
                ct);
            Assert.Null(answered.ErrorCode);
            Assert.Equal("We open weekdays at 9.", answered.Turn.Reply);
        }

        var cleared = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
        Assert.Null(cleared.PendingState);
    }

    [Fact]
    public async Task SemanticCandidatePagingStampsAndForceOrdering()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var store = GetRequiredService<BusinessMemoryStore>();
        var state = GetRequiredService<TestAiState>();
        await CommitMemoryAsync(owner, "First semantic item.", 0, ct);
        await CommitMemoryAsync(owner, "Second semantic item.", 1, ct);
        var active = await store.ReadActiveItemsAsync(owner.TenantId, ct);
        Assert.Equal(2, active.Count);
        var queryVector = (await state.QueryEmbeddings.GenerateAsync(
            ["semantic query"],
            cancellationToken: ct))[0].Vector.ToArray();
        var profile = BusinessMemoryStore.EmbeddingProfile(state.Options);
        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            var first = await store.ReadCandidatePageAsync(
                owner.TenantId,
                queryVector,
                profile,
                [],
                null,
                1,
                ct);
            Assert.Single(first.Items);
            Assert.True(first.HasMore);
            Assert.NotNull(first.LastCursor);
            Assert.NotNull(first.ReadStamp);
            var second = await store.ReadCandidatePageAsync(
                owner.TenantId,
                queryVector,
                profile,
                [],
                first.LastCursor,
                1,
                ct);
            Assert.Single(second.Items);
            Assert.False(second.HasMore);
            Assert.Equal(first.ReadStamp, second.ReadStamp);
            var delivered = first.Items.Concat(second.Items).Select(item => item.ItemId).ToHashSet();
            Assert.True(active.Select(item => item.ItemId).ToHashSet().SetEquals(delivered));

            var forcedId = second.Items[0].ItemId;
            var forced = await store.ReadCandidatePageAsync(
                owner.TenantId,
                queryVector,
                profile,
                [forcedId],
                null,
                1,
                ct);
            Assert.Equal(forcedId, forced.Items[0].ItemId);
            Assert.Contains(first.Items[0].ItemId, forced.Items.Select(item => item.ItemId));
            Assert.Equal(2, forced.Items.Count);

            await CommitMemoryAsync(owner, "Third semantic item.", 2, ct);
            var rejectedVector = (await state.Embeddings.GenerateAsync(
                ["Should not commit"],
                cancellationToken: ct))[0].Vector.ToArray();
            using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(
                requiresNew: true,
                isTransactional: true);
            await Assert.ThrowsAsync<BusinessMemoryConflictException>(() =>
                store.ApplyChangesInCurrentUnitAsync(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    first.ReadStamp,
                    [new BusinessMemoryCreate("Should not commit.", rejectedVector, profile, [])],
                    [],
                    DateTimeOffset.UtcNow,
                    ct));
        }

        var finalItems = await store.ReadActiveItemsAsync(owner.TenantId, ct);
        Assert.Equal(3, finalItems.Count);
        Assert.DoesNotContain(finalItems, item => item.Statement == "Should not commit.");
    }

    [Fact]
    public async Task MissingVectorAndInvalidJudgmentsFailWithoutMutation()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var emptyOwner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var state = GetRequiredService<TestAiState>();
        await CommitMemoryAsync(owner, "The salon opens at 9.", 0, ct);
        var item = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        var queryVector = (await state.QueryEmbeddings.GenerateAsync(
            ["opening time"],
            cancellationToken: ct))[0].Vector.ToArray();
        var profile = BusinessMemoryStore.EmbeddingProfile(state.Options);
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumKnowledgeDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "MemoryTextVector"
                SET "Profile" = {"wrong:8"}
                WHERE "TenantId" = {owner.TenantId}
                """, ct);
            await uow.CompleteAsync(ct);
        }

        await Assert.ThrowsAsync<BusinessMemoryValidationException>(() =>
            store.ReadCandidatePageAsync(owner.TenantId, queryVector, profile, [], null, 1, ct));
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumKnowledgeDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM "MemoryTextVector"
                WHERE "TenantId" = {owner.TenantId}
                """, ct);
            await uow.CompleteAsync(ct);
        }

        await Assert.ThrowsAsync<BusinessMemoryValidationException>(() =>
            store.ReadCandidatePageAsync(owner.TenantId, queryVector, profile, [], null, 1, ct));
        var emptyPage = await store.ReadCandidatePageAsync(
            emptyOwner.TenantId,
            queryVector,
            profile,
            [],
            null,
            1,
            ct);
        Assert.Empty(emptyPage.Items);
        Assert.False(emptyPage.HasMore);

        var invalidId = Guid.NewGuid();
        var judgmentOwner = await CreateOwnerAsync(ct);
        await CommitMemoryAsync(judgmentOwner, "The salon opens at 9.", 0, ct);
        Assert.Single(await store.ReadActiveItemsAsync(judgmentOwner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(invalidId.ToString("D"), "When do you open?", ConversationCapabilities.KnowledgeAnswer));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "When do you open?");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Answer",
                judgments: [new SearchMemoryJudgment
                {
                    ItemId = Guid.NewGuid(),
                    Relevance = SearchRelevance.Relevant
                }]));
        using (GetRequiredService<ICurrentTenant>().Change(judgmentOwner.TenantId))
        {
            var failed = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    judgmentOwner.TenantId,
                    judgmentOwner.UserId,
                    invalidId,
                    1,
                    "When do you open?",
                    []),
                ct);
            Assert.NotNull(failed.ErrorCode);
            Assert.False(failed.MemoryChanged);
        }

        Assert.Single(await store.ReadActiveItemsAsync(judgmentOwner.TenantId, ct));
    }

    [Fact]
    public async Task KnowledgeCommitFailureRollsBackAndUnchangedVectorIsReused()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var personalizations = GetRequiredService<PersonalizationStore>();
        var state = GetRequiredService<TestAiState>();

        var failedVector = (await state.Embeddings.GenerateAsync(
            ["Atomic failure item."],
            cancellationToken: ct))[0].Vector.ToArray();
        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            await Assert.ThrowsAsync<PersonalizationValidationException>(() =>
                conversationStore.CommitKbTurnAsync(
                    new BusinessMemoryCommitRequest(
                        owner.TenantId,
                        owner.UserId,
                        Guid.NewGuid(),
                        0,
                        null,
                        "Atomic failure teaching.",
                        [],
                        "Saved.",
                        null,
                        [new BusinessMemoryCreate(
                            "Atomic failure item.",
                            failedVector,
                            BusinessMemoryStore.EmbeddingProfile(state.Options),
                            [])]),
                    [new PersonalizationPatch
                    {
                        ToneKeySpecified = true,
                        ToneKey = "missing-tone"
                    }],
                    cancellationToken: ct));
            var snapshot = await conversationStore.ReadSnapshotAsync(owner.TenantId, owner.UserId, ct);
            Assert.Equal(0, snapshot.Head);
            Assert.Empty(snapshot.Turns);
            Assert.Empty(await store.ReadActiveItemsAsync(owner.TenantId, ct));
            Assert.Equal("match", (await personalizations.ReadAsync(owner.TenantId, owner.UserId, ct)).ToneKey);
        }

        await CommitMemoryAsync(owner, "Short haircut costs 50 dollars.", 0, ct);
        var item = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        var approvedBefore = state.Embeddings.CallCount;
        var queryBefore = state.QueryEmbeddings.CallCount;
        var updateId = Guid.NewGuid();
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                updateId.ToString("D"),
                "Short haircut costs 50 dollars.",
                ConversationCapabilities.KnowledgeUpdate));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeUpdate, "Short haircut costs 50 dollars.");
        EnqueueApplyMemory(
            state,
            AiChatActions.KnowledgeUpdate,
            Relevant(item.ItemId),
            [new MemoryChangeInput
            {
                Operation = MemoryChangeOperations.Update,
                ItemId = item.ItemId,
                Statement = "Short haircut costs 50 dollars."
            }]);
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeUpdate,
            KnowledgeResult(
                "The current statement is unchanged.",
                [item.ItemId],
                Relevant(item.ItemId)));
        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            var updated = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    owner.TenantId,
                    owner.UserId,
                    updateId,
                    1,
                    "Short haircut costs 50 dollars.",
                    []),
                ct);
            Assert.Null(updated.ErrorCode);
            Assert.True(updated.MemoryChanged);
            Assert.Equal(approvedBefore, state.Embeddings.CallCount);
            Assert.Equal(queryBefore + 1, state.QueryEmbeddings.CallCount);
        }
    }

    [Fact]
    public async Task DmDryRunUsesOwnerKnowledgeAndConversationMediaWithoutWriting()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var evidence = GetRequiredService<InstagramDryRunEvidenceStore>();
        var conversations = GetRequiredService<ConversationCore>();
        var bindings = GetRequiredService<IAccountBindingReader>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var conversationId = "conversation-fixture";
        var mediaBytes = new byte[] { 10, 11, 12 };

        using (tenant.Change(owner.TenantId))
        {
            var generated = await state.Embeddings.GenerateAsync(
                ["Short haircut costs 50 dollars."],
                cancellationToken: ct);
            await conversationStore.CommitKbTurnAsync(
                new BusinessMemoryCommitRequest(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    0,
                    null,
                    "Teach the haircut price.",
                    [],
                    "Saved.",
                    null,
                    [new BusinessMemoryCreate(
                        "Short haircut costs 50 dollars.",
                        generated[0].Vector.ToArray(),
                        BusinessMemoryStore.EmbeddingProfile(state.Options),
                        [])]),
                cancellationToken: ct);
        }

        evidence.SeedDmMedia(
            new InstagramDmFixtureMediaKey(
                owner.TenantId,
                bindingId,
                "instagram",
                conversationId,
                "prior-message",
                0),
            "image/png",
            mediaBytes);
        var plane = new ScriptedOperatingPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request is Messages
                ? new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data =
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "prior-message",
                                ConversationId = conversationId,
                                AccountId = "account-fixture",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "This is the length I mean.",
                                SenderId = "customer-fixture",
                                CreatedAt = "2026-12-23T10:00:00Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Id = "attachment-fixture",
                                        Type = "image",
                                        MimeType = "image/png"
                                    }
                                ]
                            },
                            new InstagramProviderMessageOutput
                            {
                                Id = "page-message",
                                ConversationId = conversationId,
                                AccountId = "account-fixture",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Outgoing,
                                Message = "Please share the style you want.",
                                SenderId = "account-fixture",
                                CreatedAt = "2026-12-23T10:01:00Z"
                            },
                            new InstagramProviderMessageOutput
                            {
                                Id = "current-message",
                                ConversationId = conversationId,
                                AccountId = "account-fixture",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "How much is this short haircut?",
                                SenderId = "customer-fixture",
                                CreatedAt = "2026-12-23T10:02:00Z"
                            },
                            new InstagramProviderMessageOutput
                            {
                                Id = "missing-photo-message",
                                ConversationId = conversationId,
                                AccountId = "account-fixture",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "Can you tell from this photo?",
                                SenderId = "customer-fixture",
                                CreatedAt = "2026-12-23T10:03:00Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Id = "missing-photo-attachment",
                                        Type = "image",
                                        MimeType = "image/png",
                                        RequiresExternalView = true
                                    }
                                ]
                            }
                        ],
                        Pagination = new() { HasMore = false }
                    })
                : throw new InvalidOperationException("Unexpected read.")
        };
        var active = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                "current-message",
                "How much is this short haircut?",
                kbChat: false));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "How much is this short haircut?");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "For that short haircut, the price is 50 dollars.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var dryRun = new InstagramDmDryRun(
            new AdminInstagramOperations(tenant, plane),
            conversations,
            evidence,
            bindings);
        var message = new SocialMessageReceivedEto(
            owner.TenantId,
            bindingId,
            "instagram",
            "event-fixture",
            conversationId,
            "current-message",
            "customer-fixture",
            "How much is this short haircut?",
            DateTimeOffset.UtcNow,
            false,
            true);

        var result = await dryRun.RunAsync(message, ct);
        Assert.Equal(InstagramDryRunOutcome.Draft, result.Outcome);
        Assert.Equal(1, state.QueryEmbeddings.CallCount);
        Assert.Equal("For that short haircut, the price is 50 dollars.", result.Draft);
        Assert.Equal(0, plane.WriteCalls);
        var stored = Assert.Single(evidence.DmDrafts, item => item.Key.TenantId == owner.TenantId);
        Assert.Equal("current-message", stored.MessageId);
        var actionCall = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        Assert.NotEmpty(actionCall.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        var knowledgePrompt = string.Join(
            "\n",
            state.Chats.Calls
                .Where(item => item.Action == AiChatActions.KnowledgeRead)
                .Select(PromptText));
        Assert.Contains("Short haircut costs 50 dollars.", knowledgePrompt);
        Assert.Contains("This is the length I mean.", PromptText(actionCall));

        var readCount = plane.ReadCalls;
        var duplicate = await dryRun.RunAsync(message, ct);
        Assert.Equal("duplicate", duplicate.ReasonCode);
        Assert.Equal(readCount, plane.ReadCalls);

        var echo = await dryRun.RunAsync(message with { ProviderMessageId = "page-message" }, ct);
        Assert.Equal("page_echo", echo.ReasonCode);
        Assert.Equal(readCount + 1, plane.ReadCalls);
        var callsAfterFirst = state.Chats.Calls.Count;
        Assert.Equal(3, callsAfterFirst);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse
            {
                Disposition = NodeResponseDispositions.Answer,
                Text = "Please share that photo again so I can help."
            });
        var missing = await dryRun.RunAsync(
            message with
            {
                ProviderMessageId = "missing-photo-message",
                Text = "Can you tell from this photo?",
                ObservedAt = message.ObservedAt.AddMinutes(1)
            },
            ct);
        Assert.Equal(InstagramDryRunOutcome.Draft, missing.Outcome);
        Assert.Equal("Please share that photo again so I can help.", missing.Draft);
        Assert.Equal(readCount + 2, plane.ReadCalls);
        var missingCall = state.Chats.Calls.Last(item => item.Action == AiChatActions.ActionNeed);
        var missingPrompt = string.Join("\n", missingCall.Messages
            .SelectMany(item => item.Contents)
            .OfType<TextContent>()
            .Select(item => item.Text));
        Assert.Contains("attachment:missing-photo-message:0", missingPrompt);
        Assert.Contains("\"available\":false", missingPrompt);
        Assert.Equal(0, plane.WriteCalls);
    }

    [Fact]
    public async Task CommentDryRunUsesPublicThreadAndPostContextAndKeepsFailuresDistinct()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var evidence = GetRequiredService<InstagramDryRunEvidenceStore>();
        var conversations = GetRequiredService<ConversationCore>();
        var bindings = GetRequiredService<IAccountBindingReader>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var postId = "post-fixture";
        var mediaBytes = new byte[] { 21, 22, 23 };
        var postImage = CreatePostFixture(postId, "Winter haircut examples.");
        var commentRoot = CreateCommentThreadFixture("root-comment", "current-comment");
        var noReplyRoot = CreateCommentThreadFixture("no-reply-root", "no-reply-current");
        var plane = new CommentPlane(tenant, owner.TenantId)
        {
            PostResponse = postImage,
            CommentRows = [commentRoot, noReplyRoot]
        };
        using (tenant.Change(owner.TenantId))
        {
            var generated = await state.Embeddings.GenerateAsync(
                ["Public comments do not announce prices; ask customers to send a photo by DM."],
                cancellationToken: ct);
            await conversationStore.CommitKbTurnAsync(
                new BusinessMemoryCommitRequest(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    0,
                    null,
                    "Teach the public-price rule.",
                    [],
                    "Saved.",
                    null,
                    [new BusinessMemoryCreate(
                        "Public comments do not announce prices; ask customers to send a photo by DM.",
                        generated[0].Vector.ToArray(),
                        BusinessMemoryStore.EmbeddingProfile(state.Options),
                        [])]),
                cancellationToken: ct);
        }

        evidence.SeedPostMedia(
            new InstagramCommentPostFixtureMediaKey(owner.TenantId, bindingId, postId, 0),
            "image/png",
            mediaBytes);
        var active = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor("current-comment", "Can you confirm here?", kbChat: false));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "Can you confirm here?");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Please send a clear photo by DM so we can help.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var dryRun = new InstagramCommentDryRun(
            new AdminInstagramOperations(tenant, plane),
            conversations,
            evidence,
            bindings);
        var current = new SocialCommentReceivedEto(
            new SocialEventContext(owner.TenantId, bindingId, "delivery-fixture", DateTimeOffset.UtcNow),
            "current-comment",
            postId,
            "customer-fixture",
            "Can you confirm here?",
            DateTimeOffset.UtcNow,
            false);

        var draft = await dryRun.RunAsync(current, ct);
        Assert.Equal(InstagramDryRunOutcome.Draft, draft.Outcome);
        Assert.Equal(1, state.QueryEmbeddings.CallCount);
        Assert.Equal("Please send a clear photo by DM so we can help.", draft.Decision!.Reply);
        Assert.Equal(0, plane.WriteCalls);
        var record = Assert.Single(evidence.CommentDecisions, item => item.Key.TenantId == owner.TenantId);
        Assert.Equal("root-comment", record.Key.RootThreadId);
        var actionCall = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        Assert.NotEmpty(actionCall.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        var prompt = PromptText(actionCall);
        Assert.Contains("Winter haircut examples.", prompt);
        Assert.Contains("What is the public price for this?", prompt);
        Assert.Equal(
            1,
            prompt.Split("Can you confirm here?", StringSplitOptions.None).Length - 1);
        var knowledgePrompt = string.Join(
            "\n",
            state.Chats.Calls
                .Where(item => item.Action == AiChatActions.KnowledgeRead)
                .Select(PromptText));
        Assert.Contains("Public comments do not announce prices", knowledgePrompt);
        Assert.Equal(2, plane.ReadCalls);

        var readsBeforeSkip = plane.ReadCalls;
        var callsBeforeSkip = state.Chats.Calls.Count;
        var own = await dryRun.RunAsync(current with { IsOwnAccount = true }, ct);
        Assert.Equal("own_page", own.ReasonCode);
        var emoji = await dryRun.RunAsync(current with { Text = "😍😍" }, ct);
        Assert.Equal("non_textual", emoji.ReasonCode);
        Assert.Equal(readsBeforeSkip, plane.ReadCalls);
        Assert.Equal(callsBeforeSkip, state.Chats.Calls.Count);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.NoReply });
        var noReply = await dryRun.RunAsync(current with { CommentId = "no-reply-current" }, ct);
        Assert.Equal(InstagramDryRunOutcome.NoReply, noReply.Outcome);
        Assert.True(noReply.Decision!.NoReply);
        Assert.Null(noReply.Decision.Reply);

        var failureOwner = await CreateOwnerAsync(ct);
        var failureBindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(failureOwner.TenantId, failureOwner.UserId, failureBindingId, ct);
        var failurePlane = new CommentPlane(tenant, failureOwner.TenantId)
        {
            PostResponse = CreatePostFixture(postId, "Failure post."),
            CommentRows = [CreateCommentThreadFixture("failure-root")]
        };
        state.Chats.EnqueueFailure(AiChatActions.ActionNeed);
        var failureDryRun = new InstagramCommentDryRun(
            new AdminInstagramOperations(tenant, failurePlane),
            conversations,
            evidence,
            bindings);
        var failed = await failureDryRun.RunAsync(
            new SocialCommentReceivedEto(
                new SocialEventContext(failureOwner.TenantId, failureBindingId, "delivery-failure", DateTimeOffset.UtcNow),
                "failure-root",
                postId,
                "customer-fixture",
                "How much is it?",
                DateTimeOffset.UtcNow,
                false),
            ct);
        Assert.Equal(InstagramDryRunOutcome.Failed, failed.Outcome);
        Assert.Null(failed.Decision);
        Assert.Equal("business.provider_unavailable", failed.ReasonCode);
        Assert.DoesNotContain(evidence.CommentDecisions, item => item.Key.TenantId == failureOwner.TenantId);
        Assert.Equal(0, plane.WriteCalls + failurePlane.WriteCalls);
    }

    [Fact]
    public async Task LiveDmUsesBusinessMemoryProviderMediaAndSendsExactlyOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        await TeachMemoryAsync(owner, "Short haircut costs 50 dollars.", ct);

        var providerConversationId = $"conversation-{Guid.NewGuid():N}";
        var observedAt = DateTimeOffset.UtcNow;
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-live",
            providerConversationId,
            "current-message",
            string.Empty,
            observedAt,
            "I would like the short haircut shown here.",
            "prior-message",
            ct);
        var initialMessageIds = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.ConversationMessages.AsNoTracking()
                .Where(item => item.TenantId == owner.TenantId && item.ConversationId == conversationId)
                .Select(item => item.ProviderMessageId)
                .ToArrayAsync(token),
            ct);
        Assert.Equal("current-message", Assert.Single(initialMessageIds));
        var messageCursors = new List<string?>();
        var imageBytes = new byte[] { 10, 11, 12 };
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, page, _) =>
            {
                if (request is Messages)
                {
                    messageCursors.Add(page?.Cursor);
                    Assert.True(page?.Cursor is null or "next-dm-page");
                }

                return request switch
            {
                Messages => new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data = page?.Cursor is null ?
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "prior-message",
                                ConversationId = providerConversationId,
                                AccountId = "account-live",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "This is the length I mean.",
                                SenderId = "customer-live",
                                CreatedAt = "2026-12-23T10:00:00Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Id = "prior-photo",
                                        Type = "image",
                                        MimeType = "image/png"
                                    }
                                ]
                            }
                        ] :
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "current-message",
                                ConversationId = providerConversationId,
                                AccountId = "account-live",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = string.Empty,
                                SenderId = "customer-live",
                                CreatedAt = "2026-12-23T10:02:00Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Id = "current-photo",
                                        Type = "image",
                                        MimeType = "image/png"
                                    }
                                ]
                            }
                        ],
                        Pagination = new()
                        {
                            HasMore = page?.Cursor is null,
                            NextCursor = page?.Cursor is null ? "next-dm-page" : null
                        }
                    }),
                Attachment => new InstagramProviderResult(
                    "getMessageAttachment",
                    new InstagramProviderMessageAttachment
                    {
                        Url = "https://media.test/photo.png",
                        Refreshed = true
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            };
            }
        };
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                "current-message",
                "I would like the short haircut shown here.",
                kbChat: false));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeRead,
            "I would like the short haircut shown here.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "For that short haircut, the price is 50 dollars.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var coordinator = CreateCoordinator(plane, new StaticHttpClientFactory(imageBytes, "image/png"));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal("confirmed", result.State);
        var write = Assert.Single(plane.Writes);
        var send = Assert.IsType<SendMessage>(write.Command);
        Assert.Equal(providerConversationId, send.ConversationId);
        Assert.Equal("For that short haircut, the price is 50 dollars.", send.Text);
        var actionCall = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        var prompt = PromptText(actionCall);
        Assert.Contains("I would like the short haircut shown here.", prompt);
        Assert.Contains("This is the length I mean.", prompt);
        Assert.Equal(2, messageCursors.Count);
        Assert.Null(messageCursors[0]);
        Assert.Equal("next-dm-page", messageCursors[1]);
        var images = actionCall.Messages
            .SelectMany(item => item.Contents)
            .OfType<DataContent>()
            .ToArray();
        Assert.Equal(2, images.Length);
        Assert.All(images, item => Assert.Equal("image/png", item.MediaType));
        var knowledgePrompt = string.Join(
            "\n",
            state.Chats.Calls
                .Where(item => item.Action == AiChatActions.KnowledgeRead)
                .Select(PromptText));
        Assert.Contains("Short haircut costs 50 dollars.", knowledgePrompt);

        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Outbound = await db.ConversationMessages.AsNoTracking().SingleAsync(
                    item => item.TenantId == owner.TenantId &&
                            item.ConversationId == conversationId &&
                            item.Actor == ConversationActors.Assistant,
                    token),
                IncomingIds = await db.ConversationMessages.AsNoTracking()
                    .Where(item => item.TenantId == owner.TenantId &&
                                   item.ConversationId == conversationId &&
                                   item.Actor == ConversationActors.Customer)
                    .OrderBy(item => item.OccurredAt ?? item.RecordedAt)
                    .Select(item => item.ProviderMessageId)
                    .ToArrayAsync(token),
                Media = await (
                        from media in db.ConversationMedia.AsNoTracking()
                        join message in db.ConversationMessages.AsNoTracking()
                            on media.MessageId equals message.Id
                        where media.TenantId == owner.TenantId &&
                              message.TenantId == owner.TenantId &&
                              message.ConversationId == conversationId
                        select media)
                    .ToListAsync(token)
            },
            ct);
        Assert.Equal("For that short haircut, the price is 50 dollars.", stored.Outbound.Text);
        Assert.Equal(ConversationActors.Assistant, stored.Outbound.Actor);
        Assert.Equal("provider-1", stored.Outbound.ProviderMessageId);
        Assert.Equal(2, stored.IncomingIds.Length);
        Assert.Equal("prior-message", stored.IncomingIds[0]);
        Assert.Equal("current-message", stored.IncomingIds[1]);
        Assert.Equal(2, stored.Media.Count);
        Assert.All(stored.Media, row =>
        {
            Assert.Equal("image", row.Kind);
            Assert.Equal(imageBytes, row.Bytes);
        });

        var readsBeforeReplay = plane.ReadCalls;
        var replay = await RunCoordinatorAsync(
            coordinator,
            owner.TenantId,
            conversationId,
            result.ConversationRevision,
            ct);
        Assert.Equal("already_sent", replay.State);
        Assert.True(replay.Sent);
        Assert.Equal(readsBeforeReplay, plane.ReadCalls);
        Assert.Single(plane.Writes);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.ActionNeed));
    }

    [Fact]
    public async Task LiveDmUsesProviderOrderForSplitPhotoAndCaption()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);

        var providerConversationId = $"split-{Guid.NewGuid():N}";
        var imageAt = new DateTimeOffset(2026, 12, 24, 2, 10, 32, 804, TimeSpan.Zero);
        var captionAt = imageAt.AddMilliseconds(-554);
        var (conversationId, _) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-split",
            providerConversationId,
            "caption-message",
            "Please check this photo.",
            captionAt,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        long revision;
        (_, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-split",
            providerConversationId,
            "image-message",
            string.Empty,
            imageAt,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);

        var imageBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request switch
            {
                Messages => new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data =
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "caption-message",
                                ConversationId = providerConversationId,
                                AccountId = "account-live",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "Please check this photo.",
                                SenderId = "customer-split",
                                CreatedAt = "2026-12-24T02:10:32.250Z"
                            },
                            new InstagramProviderMessageOutput
                            {
                                Id = "image-message",
                                ConversationId = providerConversationId,
                                AccountId = "account-live",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = string.Empty,
                                SenderId = "customer-split",
                                CreatedAt = "2026-12-24T02:10:32.804Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Type = "image"
                                    }
                                ]
                            }
                        ],
                        Pagination = new() { HasMore = false }
                    }),
                Attachment => new InstagramProviderResult(
                    "getMessageAttachment",
                    new InstagramProviderMessageAttachment
                    {
                        Url = "https://media.test/photo.png",
                        Refreshed = true
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse
            {
                Disposition = NodeResponseDispositions.Answer,
                Text = "I can see the photo."
            });
        var userAgents = new List<string>();
        var coordinator = CreateCoordinator(
            plane,
            new RecordingHttpClientFactory(imageBytes, "image/jpeg", userAgents));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Single(plane.Writes);
        Assert.Contains("Vitreum-Instagram-Media/1.0", Assert.Single(userAgents));
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        var prompt = PromptText(call);
        Assert.Contains("Please check this photo.", prompt);
        var image = Assert.Single(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        Assert.Equal("image/png", image.MediaType);
        Assert.Equal(imageBytes, image.Data.ToArray());

        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                LastInboundAt = (await db.Conversations.AsNoTracking()
                    .SingleAsync(item => item.Id == conversationId, token)).LastInboundAt,
                Media = await (
                        from media in db.ConversationMedia.AsNoTracking()
                        join message in db.ConversationMessages.AsNoTracking()
                            on media.MessageId equals message.Id
                        where media.TenantId == owner.TenantId &&
                              message.TenantId == owner.TenantId &&
                              message.ConversationId == conversationId
                        select media)
                    .SingleAsync(token)
            },
            ct);
        Assert.Equal(imageAt, stored.LastInboundAt.GetValueOrDefault());
        Assert.Equal("image/png", stored.Media.ContentType);
        Assert.Equal(imageBytes, stored.Media.Bytes);
    }

    [Fact]
    public async Task AdminAiWorkerRunsDraftInsideUnitOfWork()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var workerPlane = GetRequiredService<WorkerOperatingPlaneState>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        await TeachMemoryAsync(owner, "Short haircut costs 50 dollars.", ct);

        var providerConversationId = $"worker-{Guid.NewGuid():N}";
        var observedAt = DateTimeOffset.UtcNow;
        var (conversationId, _) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-worker",
            providerConversationId,
            "worker-message",
            "How much is a short haircut?",
            observedAt,
            transcript: null,
            replyToProviderMessageId: null,
            ct,
            scheduleWork: true);

        workerPlane.ReadAsync = (request, _, _) => request switch
        {
            Messages => Task.FromResult(new InstagramProviderResult(
                "listConversationMessages",
                new InstagramProviderListConversationMessagesResponse
                {
                    Data =
                    [
                        new InstagramProviderMessageOutput
                        {
                            Id = "worker-message",
                            ConversationId = providerConversationId,
                            AccountId = "account-worker",
                            Platform = "instagram",
                            Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                            Message = "How much is a short haircut?",
                            SenderId = "customer-worker",
                            CreatedAt = observedAt.ToString("O")
                        }
                    ],
                    Pagination = new() { HasMore = false }
                })),
            _ => throw new InvalidOperationException("Unexpected worker read.")
        };
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor("worker-message", "How much is a short haircut?", kbChat: false));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "How much is a short haircut?");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "A short haircut costs 50 dollars.",
                [active.ItemId],
                Relevant(active.ItemId)));

        var worker = new AdminAiWorker(
            GetRequiredService<IServiceScopeFactory>(),
            GetRequiredService<ILogger<AdminAiWorker>>());
        await using var claim = await worker.TryClaimAsync(ct);

        Assert.NotNull(claim);
        Assert.Equal(conversationId, claim.ConversationId);
        Assert.True(await worker.ProcessAsync(claim, ct));

        var write = Assert.Single(workerPlane.Writes);
        var send = Assert.IsType<SendMessage>(write.Command);
        Assert.Equal(providerConversationId, send.ConversationId);
        Assert.Equal("A short haircut costs 50 dollars.", send.Text);

        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Outbound = await db.ConversationMessages.AsNoTracking().SingleAsync(
                    item => item.TenantId == owner.TenantId &&
                            item.ConversationId == conversationId &&
                            item.Actor == ConversationActors.Assistant,
                    token),
                Conversation = await db.Conversations.AsNoTracking().SingleAsync(
                    item => item.Id == conversationId && item.TenantId == owner.TenantId,
                    token)
            },
            ct);
        Assert.Equal("A short haircut costs 50 dollars.", stored.Outbound.Text);
        Assert.Null(stored.Conversation.Transient);
        Assert.Null(stored.Conversation.AutomationBlockedAt);
    }

    [Fact]
    public async Task ConsecutiveDmMessagesBeforeReplyShareOneTurn()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var workerPlane = GetRequiredService<WorkerOperatingPlaneState>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);

        var providerConversationId = $"burst-{Guid.NewGuid():N}";
        var observedAt = DateTimeOffset.UtcNow;
        var (conversationId, _) = await SeedDmConversationAsync(
            owner.TenantId, bindingId, "customer-burst", providerConversationId,
            "burst-1", "First question about color.", observedAt,
            transcript: null, replyToProviderMessageId: null, ct, scheduleWork: true);
        var (secondConversationId, _) = await SeedDmConversationAsync(
            owner.TenantId, bindingId, "customer-burst", providerConversationId,
            "burst-2", "Second question about keratin.", observedAt.AddSeconds(1),
            transcript: null, replyToProviderMessageId: null, ct, scheduleWork: true);
        Assert.Equal(conversationId, secondConversationId);

        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Messages = await db.ConversationMessages.AsNoTracking()
                    .Where(item => item.TenantId == owner.TenantId &&
                                   item.ConversationId == conversationId)
                    .OrderBy(item => item.Sequence)
                    .Select(item => item.Id)
                    .ToArrayAsync(token),
                Conversation = await db.Conversations.AsNoTracking()
                    .SingleAsync(item => item.Id == conversationId, token)
            },
            ct);
        Assert.Equal(2, stored.Messages.Length);
        var continuation = Assert.Single(stored.Conversation.ReadTransient().Continuations);
        Assert.Equal(stored.Messages[1], continuation.SourceTurnId);

        workerPlane.ReadAsync = (request, _, _) => request switch
        {
            Messages => Task.FromResult(new InstagramProviderResult(
                "listConversationMessages",
                new InstagramProviderListConversationMessagesResponse
                {
                    Data =
                    [
                        new InstagramProviderMessageOutput
                        {
                            Id = "burst-1", ConversationId = providerConversationId,
                            AccountId = "account-burst", Platform = "instagram",
                            Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                            Message = "First question about color.", SenderId = "customer-burst",
                            CreatedAt = observedAt.ToString("O")
                        },
                        new InstagramProviderMessageOutput
                        {
                            Id = "burst-2", ConversationId = providerConversationId,
                            AccountId = "account-burst", Platform = "instagram",
                            Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                            Message = "Second question about keratin.", SenderId = "customer-burst",
                            CreatedAt = observedAt.AddSeconds(1).ToString("O")
                        }
                    ],
                    Pagination = new() { HasMore = false }
                })),
            _ => throw new InvalidOperationException("Unexpected worker read.")
        };
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(AiChatActions.Response, new NodeResponse
        {
            Disposition = NodeResponseDispositions.Answer,
            Text = "Answered both questions in one turn."
        });

        var worker = new AdminAiWorker(
            GetRequiredService<IServiceScopeFactory>(),
            GetRequiredService<ILogger<AdminAiWorker>>());
        AdminAiClaim? claim;
        await using (claim = await worker.TryClaimAsync(ct))
        {
            Assert.NotNull(claim);
            Assert.Equal(stored.Messages[1], claim.SourceTurnId);
            Assert.True(await worker.ProcessAsync(claim, ct));
        }

        var write = Assert.Single(workerPlane.Writes);
        var send = Assert.IsType<SendMessage>(write.Command);
        Assert.Equal("Answered both questions in one turn.", send.Text);
        var responseCall = state.Chats.Calls.Single(call => call.Action == AiChatActions.Response);
        var prompt = PromptText(responseCall);
        Assert.Contains("First question about color.", prompt, StringComparison.Ordinal);
        Assert.Contains("Second question about keratin.", prompt, StringComparison.Ordinal);
        Assert.Null(await worker.TryClaimAsync(ct));
    }

    [Fact]
    public async Task LiveDmVoiceUsesTranscriptionAndKeepsAudioOutOfModelImages()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var transcription = Assert.IsType<StubTranscriptionService>(GetRequiredService<IAiTranscriptionService>());
        transcription.Result = "I would like the short haircut.";
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        await TeachMemoryAsync(owner, "Short haircut costs 50 dollars.", ct);

        var providerConversationId = $"voice-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-voice",
            providerConversationId,
            "voice-message",
            string.Empty,
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        var audioBytes = new byte[] { 21, 22, 23 };
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request switch
            {
                Messages => new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data =
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "voice-message",
                                ConversationId = providerConversationId,
                                AccountId = "account-live",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = null,
                                SenderId = "customer-voice",
                                CreatedAt = "2026-12-23T10:02:00Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Id = "voice-attachment",
                                        Type = "voice",
                                        MimeType = "audio/ogg"
                                    }
                                ]
                            }
                        ],
                        Pagination = new() { HasMore = false }
                    }),
                Attachment => new InstagramProviderResult(
                    "getMessageAttachment",
                    new InstagramProviderMessageAttachment
                    {
                        Url = "https://media.test/voice.ogg",
                        Refreshed = true
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor("voice-message", "I would like the short haircut.", kbChat: false));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "I would like the short haircut.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "The short haircut is 50 dollars.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var coordinator = CreateCoordinator(plane, new StaticHttpClientFactory(audioBytes, "audio/ogg"));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal(1, transcription.Calls);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        Assert.Contains("I would like the short haircut.", PromptText(call));
        Assert.Empty(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Media = await (
                        from media in db.ConversationMedia.AsNoTracking()
                        join message in db.ConversationMessages.AsNoTracking()
                            on media.MessageId equals message.Id
                        where media.TenantId == owner.TenantId &&
                              message.TenantId == owner.TenantId &&
                              message.ConversationId == conversationId
                        select media)
                    .SingleAsync(token),
                Transcript = await db.ConversationMessages.AsNoTracking()
                    .Where(item => item.TenantId == owner.TenantId &&
                                   item.ConversationId == conversationId &&
                                   item.ProviderMessageId == "voice-message")
                    .Select(item => item.Transcript)
                    .SingleAsync(token)
            },
            ct);
        Assert.Equal("audio", stored.Media.Kind);
        Assert.Equal(audioBytes, stored.Media.Bytes);
        Assert.Equal("I would like the short haircut.", stored.Transcript);
    }

    [Fact]
    public async Task LiveDmUnavailableImageRemainsExplicitAndIsNotDownloaded()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);

        var providerConversationId = $"photo-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-photo",
            providerConversationId,
            "photo-message",
            "Can you tell from this photo?",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request switch
            {
                Messages => new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data =
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "photo-message",
                                ConversationId = providerConversationId,
                                AccountId = "account-live",
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "Can you tell from this photo?",
                                SenderId = "customer-photo",
                                CreatedAt = "2026-12-23T10:02:00Z",
                                Attachments =
                                [
                                    new InstagramProviderMessageOutputAttachmentsItem
                                    {
                                        Id = "external-photo",
                                        Type = "image",
                                        MimeType = "image/png",
                                        RequiresExternalView = true
                                    }
                                ]
                            }
                        ],
                        Pagination = new() { HasMore = false }
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse
            {
                Disposition = NodeResponseDispositions.Answer,
                Text = "Please share the photo again by DM."
            });
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        var prompt = PromptText(call);
        Assert.Contains("current:photo-message:0", prompt);
        Assert.Contains("\"available\":false", prompt);
        Assert.Empty(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        Assert.Equal(1, plane.ReadCalls);
        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => (
                    from media in db.ConversationMedia.AsNoTracking()
                    join message in db.ConversationMessages.AsNoTracking()
                        on media.MessageId equals message.Id
                    where media.TenantId == owner.TenantId &&
                          message.TenantId == owner.TenantId &&
                          message.ConversationId == conversationId
                    select media)
                .SingleAsync(token),
            ct);
        Assert.Null(stored.Bytes);
        Assert.Equal("external_view_only", stored.UnavailableReason);
    }

    [Fact]
    public async Task LiveDmFailsClosedForMismatchedBindingAndStopsOnHumanChallenge()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var other = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var foreignBinding = Guid.NewGuid();
        await SeedConnectedBindingAsync(other.TenantId, other.UserId, foreignBinding, ct);
        var mismatched = await GetRequiredService<ConversationStore>().AppendNativeMessageAsync(
            new ConversationAppendRequest(
                owner.TenantId,
                owner.UserId,
                foreignBinding,
                1,
                "instagram",
                "instagram:platform-fixture",
                "customer-mismatch",
                ConversationInteractionTypes.Dm,
                Guid.NewGuid(),
                "provider-message:mismatch-message",
                ConversationActors.Customer,
                "instagram:platform-fixture",
                "customer-mismatch",
                "How much is the haircut?",
                Transcript: null,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                $"mismatch-{Guid.NewGuid():N}",
                "mismatch-message",
                PostId: null,
                ParentProviderMessageId: null,
                ReplyToMessageId: null,
                ContentState: ConversationContentStates.Observed,
                Visibility: ConversationVisibilities.Visible,
                SourceUpdatedAt: null,
                ResultReferences: null,
                Media: null,
                ScheduleWork: false,
                CompareMedia: false),
            ct);
        var mismatchedConversationId = mismatched.Conversation.Id;
        var mismatchedRevision = mismatched.Conversation.Revision;
        var rejectedPlane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (_, _, _) => throw new InvalidOperationException("Unconnected binding must not read.")
        };
        var coordinator = CreateCoordinator(rejectedPlane, new ThrowingHttpClientFactory());
        var rejected = await RunCoordinatorAsync(
            coordinator,
            owner.TenantId,
            mismatchedConversationId,
            mismatchedRevision,
            ct);
        Assert.Equal("identity_unresolved", rejected.State);
        Assert.False(rejected.Sent);
        Assert.Equal(0, rejectedPlane.ReadCalls);
        Assert.Equal(0, rejectedPlane.WriteCalls);

        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var providerConversationId = $"challenge-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-challenge",
            providerConversationId,
            "challenge-message",
            "Are you there?",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        var challengePlane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request is Messages
                ? throw new SocialProviderException(
                    "provider_error",
                    new ProviderErrorDetails(
                        "provider_error",
                        HttpStatusCode: 400,
                        ProviderCode: "challenge_required",
                        ProviderMessage: "Human challenge required."))
                : throw new InvalidOperationException("Unexpected read.")
        };
        var blockedCoordinator = CreateCoordinator(challengePlane, new ThrowingHttpClientFactory());
        var blocked = await RunCoordinatorAsync(blockedCoordinator, owner.TenantId, conversationId, revision, ct);
        Assert.Equal("blocked", blocked.State);
        Assert.False(blocked.Sent);
        Assert.Equal(1, challengePlane.ReadCalls);
        Assert.Equal(0, challengePlane.WriteCalls);
        var blockedAt = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.Conversations.AsNoTracking()
                .Where(item => item.TenantId == owner.TenantId && item.Id == conversationId)
                .Select(item => item.AutomationBlockedAt)
                .SingleAsync(token),
            ct);
        Assert.NotNull(blockedAt);

        var again = await RunCoordinatorAsync(blockedCoordinator, owner.TenantId, conversationId, revision, ct);
        Assert.Equal("blocked", again.State);
        Assert.Equal(1, challengePlane.ReadCalls);
        Assert.Equal(0, challengePlane.WriteCalls);
        Assert.Empty(state.Chats.Calls);
    }

    [Fact]
    public async Task LiveCommentReplyUsesPostAndThreadContextWithoutPrivateDmHistory()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        await TeachMemoryAsync(
            owner,
            "Public comments do not announce prices; ask customers to send a photo by DM.",
            ct);

        var observedAt = DateTimeOffset.UtcNow;
        const string postId = "post-comment-live";
        const string platformCommentId = "current-comment";
        const string providerCommentId = "account-fixture:post-comment-live:current-comment";
        _ = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            "other-post",
            "other-post-comment",
            "OTHER POST SENTINEL",
            ConversationActors.Customer,
            observedAt.AddMinutes(-3),
            ct);
        _ = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            postId,
            "root-comment",
            "What is the public price for this?",
            ConversationActors.Customer,
            observedAt.AddMinutes(-2),
            ct);
        _ = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            postId,
            "page-reply",
            "Please send a photo by DM.",
            ConversationActors.Page,
            observedAt.AddMinutes(-1),
            ct);
        var (conversationId, revision) = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            postId,
            platformCommentId,
            string.Empty,
            ConversationActors.Customer,
            observedAt,
            ct);
        _ = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "private-dm-customer",
            $"private-{Guid.NewGuid():N}",
            "private-message",
            "PRIVATE DM SENTINEL",
            observedAt,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        var postImageBytes = new byte[] { 31, 32, 33 };
        var hideProviderComment = false;
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, page, _) => request switch
            {
                Vitreum.Social.Comments => new InstagramProviderResult(
                    "listPostComments",
                    new InstagramProviderListPostCommentsResponse
                    {
                        Data = hideProviderComment
                            ? [CreateCommentThreadFixture("root-comment")]
                            : [
                                CreateCommentThreadFixture(
                                    "root-comment",
                                    providerCommentId,
                                    "root-comment",
                                    platformCommentId),
                                CreateCommentThreadFixture("no-reply-root", "no-reply-current")
                            ],
                        Pagination = new() { HasMore = false },
                        Meta = new() { Platform = "instagram" }
                    }),
                Vitreum.Social.CommentedPosts => new InstagramProviderResult(
                    "listCommentedPosts",
                    new InstagramProviderListCommentedPostsResponse
                    {
                        Data = page?.Cursor switch
                        {
                            null => [new InstagramProviderCommentedPost
                            {
                                Id = "other-post",
                                AccountId = "account-fixture",
                                AccountUsername = "page-fixture",
                                Platform = "instagram",
                                Content = "Other post.",
                                CreatedTime = "2026-12-23T10:00:00Z",
                                Permalink = "https://example.invalid/other",
                                CommentCount = 1,
                                LikeCount = 0
                            }],
                            "next-commented-post" => [new InstagramProviderCommentedPost
                            {
                                Id = postId,
                                AccountId = "account-fixture",
                                AccountUsername = "page-fixture",
                                Platform = "instagram",
                                Content = "Winter haircut examples.",
                                CreatedTime = "2026-12-23T09:00:00Z",
                                Permalink = "https://example.invalid/post",
                                Picture = "https://example.invalid/post.png",
                                CommentCount = 2,
                                LikeCount = 0
                            }],
                            _ => throw new InvalidOperationException("Unexpected commented-post cursor.")
                        },
                        Pagination = new()
                        {
                            HasMore = page?.Cursor is null,
                            NextCursor = page?.Cursor is null ? "next-commented-post" : null
                        },
                        Meta = new() { AccountsFailed = 0 }
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(providerCommentId, "Can you confirm here?", kbChat: false));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "Can you confirm here?");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Please send a clear photo by DM so we can help.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var coordinator = CreateCoordinator(plane, new StaticHttpClientFactory(postImageBytes, "image/png"));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        var write = Assert.Single(plane.Writes);
        var reply = Assert.IsType<ReplyComment>(write.Command);
        Assert.Equal(providerCommentId, reply.CommentId);
        Assert.Equal(postId, reply.PostId);
        Assert.Equal("Please send a clear photo by DM so we can help.", reply.Text);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed);
        var prompt = PromptText(call);
        Assert.Contains("Winter haircut examples.", prompt);
        Assert.Contains("What is the public price for this?", prompt);
        Assert.Contains("Can you confirm here?", prompt);
        Assert.DoesNotContain("PRIVATE DM SENTINEL", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("OTHER POST SENTINEL", prompt, StringComparison.Ordinal);
        var knowledgePrompt = string.Join(
            "\n",
            state.Chats.Calls
                .Where(item => item.Action == AiChatActions.KnowledgeRead)
                .Select(PromptText));
        Assert.Contains("Public comments do not announce prices", knowledgePrompt);
        Assert.Single(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());

        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.ConversationMessages.AsNoTracking()
                .SingleAsync(
                    item => item.TenantId == owner.TenantId &&
                            item.ConversationId == conversationId &&
                            item.Actor == ConversationActors.Assistant,
                    token),
            ct);
        Assert.StartsWith("admin.ai.comment:", stored.SourceIdentity, StringComparison.Ordinal);
        Assert.Equal("Please send a clear photo by DM so we can help.", stored.Text);

        var (noReplyConversationId, noReplyRevision) = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            postId,
            "no-reply-current",
            string.Empty,
            ConversationActors.Customer,
            observedAt.AddMinutes(1),
            ct);

        state.Chats.EnqueueResult(AiChatActions.ActionNeed, SocialActionNeed());
        state.Chats.EnqueueResult(
            AiChatActions.Response,
            new NodeResponse { Disposition = NodeResponseDispositions.NoReply });
        var noReply = await RunCoordinatorAsync(
            coordinator,
            owner.TenantId,
            noReplyConversationId,
            noReplyRevision,
            ct);
        Assert.Equal("no_reply", noReply.State);
        Assert.False(noReply.Sent);
        Assert.Single(plane.Writes);

        const string lateCommentId = "late-comment";
        var (lateConversationId, lateRevision) = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            postId,
            lateCommentId,
            string.Empty,
            ConversationActors.Customer,
            observedAt.AddMinutes(2),
            ct);
        await SeedCommentActivityAsync(
            owner.TenantId,
            bindingId,
            postId,
            lateCommentId,
            "What is the keratin treatment timeline?",
            observedAt.AddMinutes(2),
            ct);
        hideProviderComment = true;
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                lateCommentId,
                "What is the keratin treatment timeline?",
                kbChat: false));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeRead,
            "What is the keratin treatment timeline?",
            "fallback-search");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult(
                "Please send a photo by DM and we will confirm the timeline.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var fallback = await RunCoordinatorAsync(coordinator, owner.TenantId, lateConversationId, lateRevision, ct);
        Assert.True(fallback.Sent);
        Assert.Equal(2, plane.Writes.Count);
        var fallbackReply = Assert.IsType<ReplyComment>(plane.Writes[1].Command);
        Assert.Equal(lateCommentId, fallbackReply.CommentId);
        Assert.Equal(postId, fallbackReply.PostId);
        var fallbackPrompt = PromptText(state.Chats.Calls.Last(item => item.Action == AiChatActions.ActionNeed));
        Assert.Contains("What is the keratin treatment timeline?", fallbackPrompt);
        Assert.Contains("Winter haircut examples.", fallbackPrompt);
        Assert.Equal(3, state.Chats.CallCount(AiChatActions.ActionNeed));
    }

    [Fact]
    public async Task CommentIntakeIgnoresOwnNonTextAndUnconnectedBinding()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var observedAt = DateTimeOffset.UtcNow;
        var handler = new AdminSocialActivityHandler(
            GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>(),
            GetRequiredService<ICancellationTokenProvider>(),
            GetRequiredService<IAccountBindingReader>(),
            GetRequiredService<ConversationStore>());

        using (tenant.Change(owner.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            await handler.HandleEventAsync(new SocialCommentReceivedEto(
                new SocialEventContext(owner.TenantId, bindingId, "delivery-own", observedAt),
                "comment-own",
                "post-intake",
                "actor-own",
                "Can you confirm?",
                observedAt,
                IsOwnAccount: true));
            await handler.HandleEventAsync(new SocialCommentReceivedEto(
                new SocialEventContext(owner.TenantId, bindingId, "delivery-emoji", observedAt),
                "comment-emoji",
                "post-intake",
                "actor-emoji",
                "😍😍",
                observedAt,
                IsOwnAccount: false));
            await handler.HandleEventAsync(new SocialCommentReceivedEto(
                new SocialEventContext(owner.TenantId, Guid.NewGuid(), "delivery-unconnected", observedAt),
                "comment-unconnected",
                "post-intake",
                "actor-unconnected",
                "How much is this haircut?",
                observedAt,
                IsOwnAccount: false));
            await uow.CompleteAsync(ct);
        }

        var counts = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Conversations = await db.Conversations.AsNoTracking()
                    .CountAsync(item => item.TenantId == owner.TenantId, token),
                Messages = await db.ConversationMessages.AsNoTracking()
                    .CountAsync(item => item.TenantId == owner.TenantId, token),
                Activities = await db.SocialActivities.AsNoTracking()
                    .CountAsync(item => item.TenantId == owner.TenantId, token)
            },
            ct);
        Assert.Equal(0, counts.Conversations);
        Assert.Equal(0, counts.Messages);
        Assert.Equal(2, counts.Activities);
    }

    [Fact]
    public async Task DmDeliverySplitsReservesPartsReplaysAndRecordsPartReads()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var binding = await ReadBindingAsync(owner.TenantId, bindingId, ct);
        var conversationStore = GetRequiredService<ConversationStore>();
        var providerConversationId = $"conversation-split-{Guid.NewGuid():N}";
        var (conversationId, _) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-split",
            providerConversationId,
            "incoming-split",
            "Please send me the long answer.",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            ct);
        var longText = string.Join(" ", Enumerable.Repeat("word", 300));
        var plane = new LiveChannelPlane(tenant, owner.TenantId);
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var identity = $"admin.human.reply:{conversationId:N}:request-1";

        var sent = await coordinator.DirectHumanSendAsync(
            owner.TenantId,
            conversationId,
            "request-1",
            longText,
            ct);

        Assert.True(sent.Sent);
        Assert.Equal("confirmed", sent.State);
        Assert.Equal("provider-1", sent.ProviderResourceId);
        Assert.Equal(identity, sent.CommandIdentity);
        Assert.Equal(2, plane.WriteCalls);
        var parts = plane.Writes.Select(item => Assert.IsType<SendMessage>(item.Command)).ToArray();
        Assert.Equal(longText, string.Concat(parts.Select(item => item.Text)));
        Assert.Equal($"{identity}:part:0", plane.Writes[0].CommandIdentity);
        Assert.Equal($"{identity}:part:1", plane.Writes[1].CommandIdentity);
        Assert.All(parts, item => Assert.True(item.Text.Length <= InstagramNativeLimits.DirectMessageCharacters));

        var stored = await conversationStore.FindDeliveryAsync(owner.TenantId, conversationId, identity, ct);
        Assert.NotNull(stored?.Message);
        var message = stored!.Message!;
        Assert.Equal(ConversationActors.Human, message.Actor);
        Assert.Equal(longText, message.Text);
        Assert.Equal("provider-1", message.ProviderMessageId);
        Assert.NotNull(message.OccurredAt);
        Assert.Equal("confirmed", DeliveryPart(message.ResultReferences, 0).GetProperty("state").GetString());
        Assert.Equal("provider-1", DeliveryPart(message.ResultReferences, 0).GetProperty("resourceId").GetString());
        Assert.Equal("confirmed", DeliveryPart(message.ResultReferences, 1).GetProperty("state").GetString());
        Assert.Equal("provider-2", DeliveryPart(message.ResultReferences, 1).GetProperty("resourceId").GetString());
        var linkCount = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.ConversationEffectLinks.AsNoTracking()
                .CountAsync(item => item.MessageId == message.Id, token),
            ct);
        Assert.Equal(2, linkCount);

        var callsBeforeReplay = state.Chats.Calls.Count;
        var replay = await coordinator.DirectHumanSendAsync(
            owner.TenantId,
            conversationId,
            "request-1",
            longText,
            ct);
        Assert.True(replay.Sent);
        Assert.Equal("already_sent", replay.State);
        Assert.Equal("provider-1", replay.ProviderResourceId);
        Assert.Equal(2, plane.WriteCalls);
        Assert.Equal(callsBeforeReplay, state.Chats.Calls.Count);

        var readAt = DateTimeOffset.UtcNow.AddMinutes(1);
        Assert.True(await conversationStore.RecordProviderReadAsync(
            owner.TenantId,
            bindingId,
            binding.AuthorizationGeneration,
            providerConversationId,
            "provider-2",
            readAt,
            ct));
        var afterRead = await conversationStore.FindDeliveryAsync(owner.TenantId, conversationId, identity, ct);
        Assert.Equal(JsonValueKind.Null, DeliveryPart(afterRead!.Message!.ResultReferences, 0).GetProperty("providerReadAt").ValueKind);
        Assert.Equal(JsonValueKind.String, DeliveryPart(afterRead.Message.ResultReferences, 1).GetProperty("providerReadAt").ValueKind);
        Assert.False(await conversationStore.RecordProviderReadAsync(
            owner.TenantId,
            bindingId,
            binding.AuthorizationGeneration,
            providerConversationId,
            "provider-2",
            readAt.AddHours(-2),
            ct));
        Assert.True(await conversationStore.RecordProviderReadAsync(
            owner.TenantId,
            bindingId,
            binding.AuthorizationGeneration,
            providerConversationId,
            "provider-2",
            readAt,
            ct));

        var conflict = await Assert.ThrowsAsync<SocialProviderException>(() => conversationStore.ReserveDeliveryAsync(
            owner.TenantId,
            new ConversationDeliveryRequest(
                conversationId,
                bindingId,
                binding.AuthorizationGeneration,
                binding.ProviderAccountId,
                Guid.NewGuid(),
                identity,
                ConversationActors.Human,
                AdminSocialInboundConsumer.CounterpartyNamespace(binding),
                binding.VerifiedNativeAccountId,
                longText + " changed",
                providerConversationId,
                null,
                null,
                null,
                null,
                [new SocialOutboundIntent($"{identity}:part:0", new SendMessage(providerConversationId, longText + " changed"))]),
            ct));
        Assert.Equal("command_intent_conflict", conflict.Code);

        var fewerParts = await Assert.ThrowsAsync<SocialProviderException>(() => conversationStore.ReserveDeliveryAsync(
            owner.TenantId,
            new ConversationDeliveryRequest(
                conversationId,
                bindingId,
                binding.AuthorizationGeneration,
                binding.ProviderAccountId,
                Guid.NewGuid(),
                identity,
                ConversationActors.Human,
                AdminSocialInboundConsumer.CounterpartyNamespace(binding),
                binding.VerifiedNativeAccountId,
                longText,
                providerConversationId,
                null,
                null,
                null,
                null,
                [new SocialOutboundIntent($"{identity}:part:0", new SendMessage(providerConversationId, longText))]),
            ct));
        Assert.Equal("command_intent_conflict", fewerParts.Code);
    }

    [Fact]
    public async Task ProviderSuccessLocalFailureReconcilesWithoutResendOrInference()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var binding = await ReadBindingAsync(owner.TenantId, bindingId, ct);
        var conversationStore = GetRequiredService<ConversationStore>();
        var providerConversationId = $"conversation-reconcile-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-reconcile",
            providerConversationId,
            "incoming-reconcile",
            "Do you have availability?",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            ct);
        var source = (await conversationStore.ReadProjectedMessagesAsync(
                owner.TenantId,
                conversationId,
                cancellationToken: ct))
            .Single(item => item.Actor == ConversationActors.Customer);
        var identity = $"admin.ai.reply:{conversationId:N}:{source.Id:N}";
        const string replyText = "Yes, we can help with that.";
        var command = new SendMessage(providerConversationId, replyText);
        await ReserveAssistantDeliveryAsync(
            owner.TenantId,
            binding,
            conversationId,
            revision,
            identity,
            replyText,
            providerConversationId,
            source.Id,
            [new SocialOutboundIntent(identity, command)],
            ct);
        var providerWrites = 0;
        InstagramWriteResult executed;
        using (tenant.Change(owner.TenantId))
        {
            executed = await GetRequiredService<SocialCommandExecutor>().ExecuteAsync(
                owner.TenantId,
                bindingId,
                binding.AuthorizationGeneration,
                identity,
                binding.ProviderAccountId,
                command,
                _ =>
                {
                    providerWrites++;
                    return new InstagramWriteResult("ig-reply-reconciled", "confirmed");
                },
                ct);
        }
        Assert.Equal("confirmed", executed.State);
        Assert.Equal(1, providerWrites);

        var plane = new LiveChannelPlane(tenant, owner.TenantId);
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal("confirmed", result.State);
        Assert.Equal("ig-reply-reconciled", result.ProviderResourceId);
        Assert.Equal(1, providerWrites);
        Assert.Equal(0, plane.WriteCalls);
        Assert.Empty(state.Chats.Calls);
        var replay = await conversationStore.FindDeliveryAsync(owner.TenantId, conversationId, identity, ct);
        Assert.NotNull(replay?.Message);
        Assert.Equal("ig-reply-reconciled", replay!.Message!.ProviderMessageId);
        Assert.NotNull(replay.Message.OccurredAt);
        Assert.Equal("confirmed", DeliveryPart(replay.Message.ResultReferences, 0).GetProperty("state").GetString());
    }

    [Fact]
    public async Task AmbiguousDeliveryReconcilesThroughBoundCommandWithoutResend()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var binding = await ReadBindingAsync(owner.TenantId, bindingId, ct);
        var conversationStore = GetRequiredService<ConversationStore>();
        var providerConversationId = $"conversation-ambiguous-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-ambiguous",
            providerConversationId,
            "incoming-ambiguous",
            "Please confirm the appointment.",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            ct);
        var source = (await conversationStore.ReadProjectedMessagesAsync(
                owner.TenantId,
                conversationId,
                cancellationToken: ct))
            .Single(item => item.Actor == ConversationActors.Customer);
        var identity = $"admin.ai.reply:{conversationId:N}:{source.Id:N}";
        const string replyText = "The appointment is confirmed.";
        var command = new SendMessage(providerConversationId, replyText);
        await ReserveAssistantDeliveryAsync(
            owner.TenantId,
            binding,
            conversationId,
            revision,
            identity,
            replyText,
            providerConversationId,
            source.Id,
            [new SocialOutboundIntent(identity, command)],
            ct);
        var attempts = 0;
        using (tenant.Change(owner.TenantId))
        {
            await Assert.ThrowsAsync<SocialProviderException>(() => GetRequiredService<SocialCommandExecutor>().ExecuteAsync(
                owner.TenantId,
                bindingId,
                binding.AuthorizationGeneration,
                identity,
                binding.ProviderAccountId,
                command,
                _ =>
                {
                    attempts++;
                    throw new SocialProviderException("provider_unavailable");
                },
                ct));
        }
        Assert.Equal(1, attempts);

        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ResolveHandler = async (commandIdentity, _, token) =>
            {
                Assert.Equal(identity, commandIdentity);
                var resolved = new InstagramWriteResult("ig-reply-reconciled", "reconciled");
                using (var resolveUow = GetRequiredService<IUnitOfWorkManager>().Begin(
                           requiresNew: true,
                           isTransactional: true))
                {
                    await GetRequiredService<ISocialOutboundCommandLedger>()
                        .UpdateResultInCurrentUnitAsync(owner.TenantId, commandIdentity, resolved, null, token);
                    await resolveUow.CompleteAsync(token);
                }
                return resolved;
            }
        };
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal("reconciled", result.State);
        Assert.Equal("ig-reply-reconciled", result.ProviderResourceId);
        Assert.Equal(1, attempts);
        Assert.Equal(0, plane.WriteCalls);
        Assert.Equal(1, plane.ResolveCalls);
        Assert.Empty(state.Chats.Calls);
        var replay = await conversationStore.FindDeliveryAsync(owner.TenantId, conversationId, identity, ct);
        Assert.NotNull(replay?.Message);
        Assert.Equal("ig-reply-reconciled", replay!.Message!.ProviderMessageId);
        Assert.Equal("reconciled", DeliveryPart(replay.Message.ResultReferences, 0).GetProperty("state").GetString());
    }

    [Fact]
    public async Task EarlyReadReceiptWaitsForAssociationAndReconcilesAfterDelivery()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var binding = await ReadBindingAsync(owner.TenantId, bindingId, ct);
        var conversationStore = GetRequiredService<ConversationStore>();
        var providerConversationId = $"conversation-receipt-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-receipt",
            providerConversationId,
            "incoming-receipt",
            "Any update?",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            ct);
        var source = (await conversationStore.ReadProjectedMessagesAsync(
                owner.TenantId,
                conversationId,
                cancellationToken: ct))
            .Single(item => item.Actor == ConversationActors.Customer);
        var identity = $"admin.ai.reply:{conversationId:N}:{source.Id:N}";
        const string replyText = "Here is the update.";
        var command = new SendMessage(providerConversationId, replyText);
        await ReserveAssistantDeliveryAsync(
            owner.TenantId,
            binding,
            conversationId,
            revision,
            identity,
            replyText,
            providerConversationId,
            source.Id,
            [new SocialOutboundIntent(identity, command)],
            ct);
        InstagramWriteResult executed;
        using (tenant.Change(owner.TenantId))
        {
            executed = await GetRequiredService<SocialCommandExecutor>().ExecuteAsync(
                owner.TenantId,
                bindingId,
                binding.AuthorizationGeneration,
                identity,
                binding.ProviderAccountId,
                command,
                _ => new InstagramWriteResult("ig-receipt-reply", "confirmed"),
                ct);
        }
        Assert.Equal("confirmed", executed.State);

        var eventId = $"evt-read-{Guid.NewGuid():N}";
        var statusAt = DateTimeOffset.UtcNow.AddMinutes(1);
        var payload = BuildReadReceiptWebhook(
            eventId,
            binding.ProviderAccountId,
            providerConversationId,
            "ig-receipt-reply",
            statusAt);
        var accepted = await GetRequiredService<IZernioWebhookIngress>().AcceptAsync(
            payload,
            SignWebhook(payload),
            ct);
        Assert.Equal(SocialWebhookDisposition.Accepted, accepted.Disposition);
        using (var scope = ServiceProvider.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
            while (await processor.ProcessOneAsync(ct)) { }
        }

        var waiting = await ReadSocialAsync(
            owner.TenantId,
            (db, token) => db.InboundEvents.AsNoTracking()
                .SingleAsync(item => item.ProviderEventId == eventId, token),
            ct);
        Assert.Equal("awaiting_match", waiting.ProcessingState);
        Assert.NotNull(waiting.PayloadBody);

        var plane = new LiveChannelPlane(tenant, owner.TenantId);
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal("confirmed", result.State);
        Assert.Equal("ig-receipt-reply", result.ProviderResourceId);
        Assert.Equal(0, plane.WriteCalls);
        Assert.Empty(state.Chats.Calls);
        var processed = await ReadSocialAsync(
            owner.TenantId,
            (db, token) => db.InboundEvents.AsNoTracking()
                .SingleAsync(item => item.ProviderEventId == eventId, token),
            ct);
        Assert.Equal("processed", processed.ProcessingState);
        Assert.Null(processed.PayloadBody);
        var replay = await conversationStore.FindDeliveryAsync(owner.TenantId, conversationId, identity, ct);
        var part = DeliveryPart(replay!.Message!.ResultReferences, 0);
        Assert.Equal("confirmed", part.GetProperty("state").GetString());
        Assert.Equal(
            statusAt.ToUniversalTime(),
            DateTimeOffset.Parse(part.GetProperty("providerReadAt").GetString()!, CultureInfo.InvariantCulture).ToUniversalTime());
    }

    [Fact]
    public async Task FreshDmIngressMarksReadBeforeSchedulingAndSurvivesProviderFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var binding = await ReadBindingAsync(owner.TenantId, bindingId, ct);
        var providerConversationId = $"conversation-ingress-{Guid.NewGuid():N}";
        const string providerMessageId = "ig-customer-ingress-1";
        var cancellationTokens = GetRequiredService<ICancellationTokenProvider>();
        var plane = new LiveChannelPlane(tenant, owner.TenantId) { FailWrites = true };
        var consumer = new AdminSocialInboundConsumer(
            cancellationTokens,
            GetRequiredService<IAccountBindingReader>(),
            GetRequiredService<ConversationStore>(),
            new AdminInstagramOperations(tenant, plane),
            GetRequiredService<ILogger<AdminSocialInboundConsumer>>());
        using var cancellationScope = cancellationTokens.Use(ct);
        await consumer.HandleEventAsync(new SocialMessageReceivedEto(
            owner.TenantId,
            bindingId,
            "zernio",
            $"event-ingress-{Guid.NewGuid():N}",
            providerConversationId,
            providerMessageId,
            "customer-ingress",
            "Hello, are you open?",
            DateTimeOffset.UtcNow,
            Historical: false,
            Actionable: true));

        await plane.WriteObserved.WaitAsync(TimeSpan.FromSeconds(10), ct);
        Assert.Equal(1, plane.WriteCalls);
        var write = Assert.Single(plane.Writes);
        Assert.Equal($"admin.ingress.mark-read:{bindingId:N}:{providerMessageId}", write.CommandIdentity);
        var markRead = Assert.IsType<MarkRead>(write.Command);
        Assert.Equal(providerConversationId, markRead.ConversationId);
        var stored = await GetRequiredService<ConversationStore>().FindProviderMessageAsync(
            owner.TenantId,
            bindingId,
            binding.AuthorizationGeneration,
            providerConversationId,
            providerMessageId,
            ct);
        Assert.NotNull(stored);
        Assert.Equal("Hello, are you open?", stored!.Projection.Text);
        var continuation = Assert.Single(stored.Conversation.ReadTransient().Continuations);
        Assert.Equal(ConversationContinuationStatuses.Pending, continuation.Status);
    }

    [Fact]
    public async Task DmPublicHistoryJoinUsesExactIdentityAndCachedPostObservation()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var binding = await ReadBindingAsync(owner.TenantId, bindingId, ct);
        const string customerId = "customer-public";
        const string otherCustomerId = "other-public";
        const string postId = "post-public";
        const string postCaption = "POST-CAPTION-SENTINEL";
        var observedAt = DateTimeOffset.UtcNow;
        _ = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            customerId,
            postId,
            "public-comment-1",
            "PUBLIC-COMMENT-SENTINEL",
            ConversationActors.Customer,
            observedAt.AddMinutes(-5),
            ct);
        _ = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            customerId,
            postId,
            "public-comment-2",
            "PUBLIC-PAGE-REPLY-SENTINEL",
            ConversationActors.Page,
            observedAt.AddMinutes(-4),
            ct);
        _ = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            otherCustomerId,
            postId,
            "other-comment-1",
            "OTHER-COMMENT-SENTINEL",
            ConversationActors.Customer,
            observedAt.AddMinutes(-3),
            ct);
        var providerConversationId = $"conversation-public-{Guid.NewGuid():N}";
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            customerId,
            providerConversationId,
            "dm-current",
            "DM question about the post.",
            observedAt,
            transcript: null,
            replyToProviderMessageId: null,
            ct);
        await TeachMemoryAsync(owner, "Public DM facts.", ct);
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));

        var postObservationStore = GetRequiredService<InstagramPostObservationStore>();
        var seedPlane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request is CommentedPosts
                ? new InstagramProviderResult(
                    "listCommentedPosts",
                    new InstagramProviderListCommentedPostsResponse
                    {
                        Data =
                        [
                            new InstagramProviderCommentedPost
                            {
                                Id = postId,
                                AccountId = binding.ProviderAccountId,
                                AccountUsername = "connected-account",
                                Platform = "instagram",
                                Content = postCaption,
                                CreatedTime = "2026-12-23T10:00:00Z",
                                Permalink = null,
                                CommentCount = 1,
                                LikeCount = 0
                            }
                        ],
                        Pagination = new() { HasMore = false, NextCursor = null },
                        Meta = new() { AccountsQueried = 1, AccountsFailed = 0, FailedAccounts = [] }
                    })
                : throw new InvalidOperationException("Unexpected seed read.")
        };
        var seedEvidence = new InstagramChannelEvidenceReader(
            new AdminInstagramOperations(tenant, seedPlane),
            postObservationStore);
        var seededPost = await seedEvidence.ReadSourcePostAsync(
            owner.TenantId,
            bindingId,
            binding.AuthorizationGeneration,
            owner.UserId,
            binding.Platform,
            postId,
            false,
            ct);
        Assert.NotNull(seededPost);
        Assert.Equal(postCaption, seededPost!.Content);

        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request switch
            {
                Messages => new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data =
                        [
                            new InstagramProviderMessageOutput
                            {
                                Id = "dm-current",
                                ConversationId = providerConversationId,
                                AccountId = binding.ProviderAccountId,
                                Platform = "instagram",
                                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                                Message = "DM question about the post.",
                                SenderId = customerId,
                                CreatedAt = "2026-12-23T10:02:00Z",
                                Attachments = []
                            }
                        ],
                        Pagination = new() { HasMore = false }
                    }),
                CommentedPosts => throw new InvalidOperationException("Cached post observation must be reused."),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor("dm-current", "DM question about the post.", kbChat: false));
        EnqueueSearchMemory(state, AiChatActions.KnowledgeRead, "DM question about the post.");
        state.Chats.EnqueueResult(
            AiChatActions.KnowledgeRead,
            KnowledgeResult("Public DM reply.", [active.ItemId], Relevant(active.ItemId)));
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal(1, plane.WriteCalls);
        var prompt = PromptText(Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.ActionNeed));
        Assert.Contains("PUBLIC-COMMENT-SENTINEL", prompt);
        Assert.Contains("PUBLIC-PAGE-REPLY-SENTINEL", prompt);
        Assert.Contains(postCaption, prompt);
        Assert.DoesNotContain("OTHER-COMMENT-SENTINEL", prompt, StringComparison.Ordinal);

        var cancellationTokens = GetRequiredService<ICancellationTokenProvider>();
        using var cancellationScope = cancellationTokens.Use(ct);
        var activityHandler = new AdminSocialActivityHandler(
            GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>(),
            cancellationTokens,
            GetRequiredService<IAccountBindingReader>(),
            GetRequiredService<ConversationStore>(),
            postObservationStore);
        await activityHandler.HandleEventAsync(new SocialPublishingEventEto(
            new SocialEventContext(owner.TenantId, bindingId, "delivery-external-updated", DateTimeOffset.UtcNow),
            "internal-post-1",
            postId,
            SocialPublishingChange.ExternalUpdated));
        Assert.Null(await postObservationStore.GetAsync(
            owner.TenantId,
            owner.UserId,
            bindingId,
            binding.AuthorizationGeneration,
            binding.Platform,
            postId,
            ct));

        await activityHandler.HandleEventAsync(new SocialPublishingEventEto(
            new SocialEventContext(owner.TenantId, bindingId, "delivery-external-deleted", DateTimeOffset.UtcNow),
            "internal-post-1",
            postId,
            SocialPublishingChange.ExternalDeleted));
        var unavailable = await postObservationStore.GetAsync(
            owner.TenantId,
            owner.UserId,
            bindingId,
            binding.AuthorizationGeneration,
            binding.Platform,
            postId,
            ct);
        Assert.NotNull(unavailable);
        Assert.True(unavailable!.Unavailable);
        Assert.Equal(nameof(SocialPublishingChange.ExternalDeleted), unavailable.UnavailableReason);
        Assert.Null(await seedEvidence.ReadCachedSourcePostAsync(
            owner.TenantId,
            bindingId,
            binding.AuthorizationGeneration,
            owner.UserId,
            binding.Platform,
            postId,
            ct));

        await activityHandler.HandleEventAsync(new SocialPublishingEventEto(
            new SocialEventContext(owner.TenantId, bindingId, "delivery-platform-deleted", DateTimeOffset.UtcNow),
            "internal-post-1",
            postId,
            SocialPublishingChange.PlatformDeleted));
        var platformDeleted = await postObservationStore.GetAsync(
            owner.TenantId,
            owner.UserId,
            bindingId,
            binding.AuthorizationGeneration,
            binding.Platform,
            postId,
            ct);
        Assert.NotNull(platformDeleted);
        Assert.True(platformDeleted!.Unavailable);
        Assert.Equal(nameof(SocialPublishingChange.PlatformDeleted), platformDeleted.UnavailableReason);
    }

    [Fact]
    public async Task HumanReplyReservesOnceAndReplays()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        var providerConversationId = $"conversation-human-{Guid.NewGuid():N}";
        var (conversationId, _) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-human",
            providerConversationId,
            "incoming-human",
            "Can I book?",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            ct);
        var plane = new LiveChannelPlane(tenant, owner.TenantId);
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var first = await coordinator.DirectHumanSendAsync(
            owner.TenantId,
            conversationId,
            "request-1",
            "Sure, what time works?",
            ct);
        Assert.True(first.Sent);
        Assert.Equal("confirmed", first.State);
        var replay = await coordinator.DirectHumanSendAsync(
            owner.TenantId,
            conversationId,
            "request-1",
            "Sure, what time works?",
            ct);
        Assert.True(replay.Sent);
        Assert.Equal("already_sent", replay.State);
        Assert.Equal(1, plane.WriteCalls);
        var second = await coordinator.DirectHumanSendAsync(
            owner.TenantId,
            conversationId,
            "request-2",
            "We are open tomorrow.",
            ct);
        Assert.True(second.Sent);
        Assert.Equal("confirmed", second.State);
        Assert.Equal(2, plane.WriteCalls);
        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.ConversationMessages.AsNoTracking()
                .Where(item => item.TenantId == owner.TenantId &&
                               item.ConversationId == conversationId &&
                               item.Actor == ConversationActors.Human)
                .OrderBy(item => item.Sequence)
                .Select(item => item.Text)
                .ToListAsync(token),
            ct);
        Assert.Equal(2, stored.Count);
        var mode = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.Conversations.AsNoTracking()
                .Where(item => item.TenantId == owner.TenantId && item.Id == conversationId)
                .Select(item => item.AutomationMode)
                .SingleAsync(token),
            ct);
        Assert.Equal(ConversationAutomationModes.Human, mode);
    }

    [Fact]
    public async Task HandoffRecordsPanelItemAllowsDirectHumanReplyAndBlocksAiUntilResumed()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var other = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        await TeachMemoryAsync(
            owner,
            "When a contact asks for an unconfirmed color formula, refer the request to the Vitreum user and tell the contact it will be followed up.",
            ct);

        var providerConversationId = $"handoff-dm-{Guid.NewGuid():N}";
        var observedAt = DateTimeOffset.UtcNow;
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-handoff",
            providerConversationId,
            "handoff-message-1",
            "ترکیب رنگ ۹.۱۲ چیه؟",
            observedAt,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        var providerMessages = new List<InstagramProviderMessageOutput>
        {
            new()
            {
                Id = "handoff-message-1",
                ConversationId = providerConversationId,
                AccountId = "account-live",
                Platform = "instagram",
                Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
                Message = "ترکیب رنگ ۹.۱۲ چیه؟",
                SenderId = "customer-handoff",
                CreatedAt = "2026-12-27T10:00:00Z"
            }
        };
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request switch
            {
                Messages => new InstagramProviderResult(
                    "listConversationMessages",
                    new InstagramProviderListConversationMessagesResponse
                    {
                        Data = providerMessages,
                        Pagination = new() { HasMore = false }
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                "handoff-message-1",
                "ترکیب رنگ ۹.۱۲ چیه؟",
                ConversationCapabilities.Handoff,
                kbChat: false));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeRead,
            "ترکیب رنگ ۹.۱۲ چیه؟");
        EnqueueRequestHandoff(
            state,
            AiChatActions.KnowledgeRead,
            "پرسش ترکیب رنگ تأییدشده نیست و باید به کاربر ویترئوم ارجاع شود.",
            KnowledgeResult(
                "این مورد رو برای بررسی به کاربر ویترئوم ارجاع می‌دم و پیگیری می‌شه.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        var assistantWrite = Assert.IsType<SendMessage>(Assert.Single(plane.Writes).Command);
        Assert.Equal(providerConversationId, assistantWrite.ConversationId);
        Assert.Equal("این مورد رو برای بررسی به کاربر ویترئوم ارجاع می‌دم و پیگیری می‌شه.", assistantWrite.Text);
        var knowledgeCalls = state.Chats.Calls
            .Where(call => call.Action == AiChatActions.KnowledgeRead)
            .ToArray();
        Assert.Contains(
            knowledgeCalls.SelectMany(call => call.Options?.Tools ?? Array.Empty<AITool>()),
            tool => tool.Name == "request_handoff");
        Assert.Equal(2, knowledgeCalls.Length);
        Assert.All(knowledgeCalls, call => Assert.Null(call.Options?.ResponseFormat));
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));

        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.Conversations.AsNoTracking()
                .Where(item => item.TenantId == owner.TenantId && item.Id == conversationId)
                .Select(item => new
                {
                    item.AutomationMode,
                    item.HandoffState,
                    item.HandoffReason,
                    item.HandoffSourceMessageId,
                    SourceMessageId = db.ConversationMessages.AsNoTracking()
                        .Where(message => message.TenantId == owner.TenantId &&
                                          message.ConversationId == conversationId &&
                                          message.Actor == ConversationActors.Assistant)
                        .Select(message => message.ReplyToMessageId)
                        .Single()
                })
                .SingleAsync(token),
            ct);
        Assert.Equal(ConversationAutomationModes.Human, stored.AutomationMode);
        Assert.Equal(ConversationHandoffStates.Open, stored.HandoffState);
        Assert.Equal(
            "پرسش ترکیب رنگ تأییدشده نیست و باید به کاربر ویترئوم ارجاع شود.",
            stored.HandoffReason);
        Assert.Equal(stored.SourceMessageId, stored.HandoffSourceMessageId);

        var controller = CreateHandoffsController(owner, plane);
        var listed = (await controller.List(ct)).Value;
        var item = Assert.Single(listed!.Items);
        Assert.Equal(conversationId, item.ConversationId);
        Assert.Equal(ConversationInteractionTypes.Dm, item.InteractionType);
        Assert.Equal("customer-handoff", item.ContactId);
        Assert.Equal(stored.HandoffReason, item.Reason);
        Assert.Equal("ترکیب رنگ ۹.۱۲ چیه؟", item.LatestCustomerMessage);

        var reply = (await controller.Reply(
            conversationId,
            new HandoffReplyRequest("panel-reply-1", "سلام، خودم پیگیری می‌کنم."),
            ct)).Value;
        Assert.NotNull(reply);
        Assert.True(reply!.Sent);
        Assert.Equal("confirmed", reply.State);
        Assert.Equal(2, plane.WriteCalls);
        var panelWrite = Assert.IsType<SendMessage>(plane.Writes[1].Command);
        Assert.Equal(providerConversationId, panelWrite.ConversationId);
        Assert.Equal("سلام، خودم پیگیری می‌کنم.", panelWrite.Text);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.ActionNeed));
        var replay = (await controller.Reply(
            conversationId,
            new HandoffReplyRequest("panel-reply-1", "سلام، خودم پیگیری می‌کنم."),
            ct)).Value;
        Assert.True(replay!.Sent);
        Assert.Equal("already_sent", replay.State);
        Assert.Equal(2, plane.WriteCalls);

        var otherController = CreateHandoffsController(other, plane);
        Assert.Empty((await otherController.List(ct)).Value!.Items);
        var denied = await otherController.Reply(
            conversationId,
            new HandoffReplyRequest("other-reply", "نباید ارسال شود."),
            ct);
        Assert.Equal(404, Assert.IsType<ObjectResult>(denied.Result).StatusCode);

        providerMessages.Add(new InstagramProviderMessageOutput
        {
            Id = "handoff-message-2",
            ConversationId = providerConversationId,
            AccountId = "account-live",
            Platform = "instagram",
            Direction = InstagramProviderMessageOutputDirectionValue.Incoming,
            Message = "پیگیری شد؟",
            SenderId = "customer-handoff",
            CreatedAt = "2026-12-27T10:01:00Z"
        });
        var (ongoingConversationId, ongoingRevision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-handoff",
            providerConversationId,
            "handoff-message-2",
            "پیگیری شد؟",
            observedAt.AddMinutes(1),
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
        Assert.Equal(conversationId, ongoingConversationId);
        var aiCallsBefore = state.Chats.Calls.Count;
        var humanOwned = await RunCoordinatorAsync(
            coordinator,
            owner.TenantId,
            ongoingConversationId,
            ongoingRevision,
            ct);
        Assert.Equal("human_owned", humanOwned.State);
        Assert.Equal(aiCallsBefore, state.Chats.Calls.Count);

        var resumed = (await controller.Resume(conversationId, ct)).Value;
        Assert.Equal(ConversationAutomationModes.Ai, resumed!.AutomationMode);
        Assert.Empty((await controller.List(ct)).Value!.Items);
        var resolved = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.Conversations.AsNoTracking()
                .Where(item => item.TenantId == owner.TenantId && item.Id == conversationId)
                .Select(item => new { item.AutomationMode, item.HandoffState })
                .SingleAsync(token),
            ct);
        Assert.Equal(ConversationAutomationModes.Ai, resolved.AutomationMode);
        Assert.Equal(ConversationHandoffStates.Resolved, resolved.HandoffState);
    }

    [Fact]
    public async Task CommentKnowledgeAnswerCanHandoffAndPanelReplyRepliesToSameComment()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, owner.UserId, bindingId, ct);
        await TeachMemoryAsync(
            owner,
            "When a public comment asks for an unconfirmed color formula, refer it to the Vitreum user and ask the contact to continue in DM.",
            ct);

        var observedAt = DateTimeOffset.UtcNow;
        const string postId = "post-handoff-comment";
        const string platformCommentId = "handoff-comment";
        const string providerCommentId = "account-fixture:post-handoff-comment:handoff-comment";
        var (conversationId, revision) = await SeedCommentMessageAsync(
            owner.TenantId,
            bindingId,
            "customer-fixture",
            postId,
            providerCommentId,
            "ترکیب این رنگ چیه؟",
            ConversationActors.Customer,
            observedAt,
            ct);
        var plane = new LiveChannelPlane(tenant, owner.TenantId)
        {
            ReadHandler = (request, _, _) => request switch
            {
                Vitreum.Social.Comments => new InstagramProviderResult(
                    "listPostComments",
                    new InstagramProviderListPostCommentsResponse
                    {
                        Data =
                        [
                            CreateCommentThreadFixture(
                                "root-handoff",
                                providerCommentId,
                                "root-handoff",
                                platformCommentId)
                        ],
                        Pagination = new() { HasMore = false },
                        Meta = new() { Platform = "instagram" }
                    }),
                Vitreum.Social.CommentedPosts => new InstagramProviderResult(
                    "listCommentedPosts",
                    new InstagramProviderListCommentedPostsResponse
                    {
                        Data =
                        [
                            new InstagramProviderCommentedPost
                            {
                                Id = postId,
                                AccountId = "account-fixture",
                                AccountUsername = "page-fixture",
                                Platform = "instagram",
                                Content = "Color formula post.",
                                CreatedTime = "2026-12-27T10:00:00Z",
                                Permalink = "https://example.invalid/post",
                                CommentCount = 1,
                                LikeCount = 0
                            }
                        ],
                        Pagination = new() { HasMore = false },
                        Meta = new() { AccountsFailed = 0 }
                    }),
                _ => throw new InvalidOperationException("Unexpected read.")
            }
        };
        var active = Assert.Single(
            await GetRequiredService<BusinessMemoryStore>().ReadActiveItemsAsync(owner.TenantId, ct));
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                providerCommentId,
                "ترکیب این رنگ چیه؟",
                ConversationCapabilities.KnowledgeAnswer,
                kbChat: false));
        EnqueueSearchMemory(
            state,
            AiChatActions.KnowledgeRead,
            "ترکیب این رنگ چیه؟");
        EnqueueRequestHandoff(
            state,
            AiChatActions.KnowledgeRead,
            "پرسش ترکیب رنگ در کامنت پاسخ تأییدشده ندارد و باید به کاربر ویترئوم ارجاع شود.",
            KnowledgeResult(
                "این مورد رو به کاربر ویترئوم ارجاع می‌دم؛ لطفاً در دایرکت ادامه بدید.",
                [active.ItemId],
                Relevant(active.ItemId)));
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        var assistantWrite = Assert.IsType<ReplyComment>(Assert.Single(plane.Writes).Command);
        Assert.Equal(providerCommentId, assistantWrite.CommentId);
        Assert.Equal(postId, assistantWrite.PostId);
        Assert.Equal(
            "این مورد رو به کاربر ویترئوم ارجاع می‌دم؛ لطفاً در دایرکت ادامه بدید.",
            assistantWrite.Text);
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));

        var controller = CreateHandoffsController(owner, plane);
        var listed = (await controller.List(ct)).Value;
        var item = Assert.Single(listed!.Items);
        Assert.Equal(conversationId, item.ConversationId);
        Assert.Equal(ConversationInteractionTypes.Comment, item.InteractionType);
        Assert.Equal("customer-fixture", item.ContactId);
        Assert.Equal("ترکیب این رنگ چیه؟", item.LatestCustomerMessage);
        var handoff = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.Conversations.AsNoTracking()
                .Where(row => row.TenantId == owner.TenantId && row.Id == conversationId)
                .Select(row => new { row.AutomationMode, row.HandoffState })
                .SingleAsync(token),
            ct);
        Assert.Equal(ConversationAutomationModes.Human, handoff.AutomationMode);
        Assert.Equal(ConversationHandoffStates.Open, handoff.HandoffState);

        var reply = (await controller.Reply(
            conversationId,
            new HandoffReplyRequest("comment-panel-reply-1", "سلام، خودم پاسخ می‌دم."),
            ct)).Value;
        Assert.NotNull(reply);
        Assert.True(reply!.Sent);
        Assert.Equal(2, plane.WriteCalls);
        var panelWrite = Assert.IsType<ReplyComment>(plane.Writes[1].Command);
        Assert.Equal(providerCommentId, panelWrite.CommentId);
        Assert.Equal(postId, panelWrite.PostId);
        Assert.Equal("سلام، خودم پاسخ می‌دم.", panelWrite.Text);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.ActionNeed));

        var resumed = (await controller.Resume(conversationId, ct)).Value;
        Assert.Equal(ConversationAutomationModes.Ai, resumed!.AutomationMode);
        Assert.Empty((await controller.List(ct)).Value!.Items);
    }

    [Fact]
    public async Task KnowledgeBaseChatRejectsHandoffDecision()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var state = GetRequiredService<TestAiState>();
        var clientMessageId = Guid.NewGuid();
        const string text = "این را به کاربر ویترئوم ارجاع بده.";
        state.Chats.EnqueueResult(
            AiChatActions.ActionNeed,
            ActionNeedFor(
                clientMessageId.ToString("D"),
                text,
                ConversationCapabilities.Handoff,
                kbChat: true));

        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            var failed = await core.RunOwnerAsync(
                new OwnerConversationRequest(
                    owner.TenantId,
                    owner.UserId,
                    clientMessageId,
                    0,
                    text,
                    []),
                ct);
            Assert.Equal("business.invalid_model_response", failed.ErrorCode);
            Assert.Null(failed.Turn.Reply);
            Assert.False(failed.MemoryChanged);
        }

        Assert.Equal(0, state.Chats.CallCount(AiChatActions.KnowledgeRead));
        Assert.Equal(0, state.Chats.CallCount(AiChatActions.Compaction));
    }

    private async Task<TestOwner> CreateOwnerAsync(CancellationToken cancellationToken)
    {
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var session = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        return new TestOwner(principal.TenantId, principal.UserId, session);
    }

    private async Task SetKbHistoryTokenLimitAsync(
        Guid userId,
        int value,
        CancellationToken cancellationToken)
    {
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumAiDbContext>>().GetDbContextAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "VitreumOperatorSetting" ("Id", "Key", "UserId", "Value")
            VALUES ({Guid.NewGuid()}, {OperatorSettingKeys.KbChatHistoryTokenLimit}, {userId}, {value.ToString(CultureInfo.InvariantCulture)})
            """, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private PersonalizationController CreatePersonalizationController(TestOwner owner)
    {
        var controller = new PersonalizationController(
            GetRequiredService<VitreumRequestSession>(),
            GetRequiredService<PersonalizationStore>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.Request.Headers.Cookie = $"vitreum_session={owner.Session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        return controller;
    }

    private HandoffsController CreateHandoffsController(TestOwner owner, IInstagramOperatingPlane plane)
    {
        var controller = new HandoffsController(
            GetRequiredService<VitreumRequestSession>(),
            new HandoffService(
                GetRequiredService<ConversationStore>(),
                CreateCoordinator(plane, new ThrowingHttpClientFactory())))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.Request.Headers.Cookie = $"vitreum_session={owner.Session:N}";
        controller.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        return controller;
    }

    private async Task<VitreumAccountBinding> ReadBindingAsync(
        Guid tenantId,
        Guid bindingId,
        CancellationToken cancellationToken) =>
        await GetRequiredService<IAccountBindingReader>().GetByBindingAsync(
            tenantId,
            bindingId,
            cancellationToken)
        ?? throw new InvalidOperationException("A connected binding is required.");

    private async Task ReserveAssistantDeliveryAsync(
        Guid tenantId,
        VitreumAccountBinding binding,
        Guid conversationId,
        long revision,
        string identity,
        string text,
        string providerConversationId,
        Guid replyToMessageId,
        IReadOnlyList<SocialOutboundIntent> intents,
        CancellationToken cancellationToken)
    {
        var reservation = await GetRequiredService<ConversationStore>().ReserveDeliveryAsync(
            tenantId,
            new ConversationDeliveryRequest(
                conversationId,
                binding.Id,
                binding.AuthorizationGeneration,
                binding.ProviderAccountId,
                Guid.NewGuid(),
                identity,
                ConversationActors.Assistant,
                AdminSocialInboundConsumer.CounterpartyNamespace(binding),
                binding.VerifiedNativeAccountId,
                text,
                providerConversationId,
                null,
                null,
                replyToMessageId,
                revision,
                intents),
            cancellationToken);
        Assert.False(reservation.Replayed);
        Assert.NotNull(reservation.Message);
    }

    private async Task TeachMemoryAsync(TestOwner owner, string statement, CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var generated = await state.Embeddings.GenerateAsync(
            [statement],
            cancellationToken: cancellationToken);
        await conversationStore.CommitKbTurnAsync(
            new BusinessMemoryCommitRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                0,
                null,
                "Teach business memory.",
                [],
                "Saved.",
                null,
                [new BusinessMemoryCreate(
                    statement,
                    generated[0].Vector.ToArray(),
                    BusinessMemoryStore.EmbeddingProfile(state.Options),
                    [])]),
            cancellationToken: cancellationToken);
    }

    private async Task<BusinessMemoryCommitResult> CommitMemoryAsync(
        TestOwner owner,
        string statement,
        long observedHead,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var conversationStore = GetRequiredService<ConversationStore>();
        var readStamp = (await store.ReadStateAsync(owner.TenantId, cancellationToken)).ReadStamp;
        var generated = await state.Embeddings.GenerateAsync(
            [statement],
            cancellationToken: cancellationToken);
        return await conversationStore.CommitKbTurnAsync(
            new BusinessMemoryCommitRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                observedHead,
                readStamp,
                "Teach business memory.",
                [],
                "Saved.",
                null,
                [new BusinessMemoryCreate(
                    statement,
                    generated[0].Vector.ToArray(),
                    BusinessMemoryStore.EmbeddingProfile(state.Options),
                    [])]),
            cancellationToken: cancellationToken);
    }

    private AdminConversationCoordinator CreateCoordinator(
        IInstagramOperatingPlane plane,
        IHttpClientFactory httpClients)
    {
        var tenant = GetRequiredService<ICurrentTenant>();
        var operations = new AdminInstagramOperations(tenant, plane);
        var media = new AdminInstagramMediaResolver(
            operations,
            GetRequiredService<IAiTranscriptionService>(),
            GetRequiredService<VitreumAiExecutionContextAccessor>(),
            httpClients,
            GetRequiredService<ILogger<AdminInstagramMediaResolver>>());
        return new AdminConversationCoordinator(
            GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>(),
            tenant,
            GetRequiredService<ConversationCore>(),
            operations,
            GetRequiredService<IAccountBindingReader>(),
            GetRequiredService<ConversationStore>(),
            new InstagramChannelEvidenceReader(
                operations,
                GetRequiredService<InstagramPostObservationStore>()),
            media,
            GetRequiredService<ILogger<AdminConversationCoordinator>>(),
            GetRequiredService<ISocialReadReceiptReconciler>());
    }

    private async Task<AdminSendResult> RunCoordinatorAsync(
        AdminConversationCoordinator coordinator,
        Guid tenantId,
        Guid conversationId,
        long revision,
        CancellationToken cancellationToken)
    {
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var result = await coordinator.DraftAndSendAsync(
            tenantId,
            conversationId,
            revision,
            sourceTurnId: null,
            cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }

    private async Task<T> ReadAdminAsync<T>(
        Guid tenantId,
        Func<VitreumAdminDbContext, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        var result = await read(db, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }

    private async Task<T> ReadSocialAsync<T>(
        Guid tenantId,
        Func<VitreumSocialDbContext, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
        var result = await read(db, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }

    private async Task SeedConnectedBindingAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
        var connection = new UserProviderConnection(
            Guid.NewGuid(),
            tenantId,
            ownerUserId,
            ProviderApiKeyDefaults.FirstId,
            ProviderApiKeyDefaults.Provider,
            ProviderApiKeyDefaults.Platform);
        db.UserProviderConnections.Add(connection);
        db.AccountBindings.Add(new AccountBinding(
            bindingId,
            tenantId,
            ownerUserId,
            connection.Id,
            $"profile-{bindingId:N}",
            $"account-{bindingId:N}",
            $"platform-{bindingId:N}"));
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private async Task<(Guid ConversationId, long Revision)> SeedDmConversationAsync(
        Guid tenantId,
        Guid bindingId,
        string providerCustomerId,
        string providerConversationId,
        string providerMessageId,
        string text,
        DateTimeOffset observedAt,
        string? transcript,
        string? replyToProviderMessageId,
        CancellationToken cancellationToken,
        bool scheduleWork = false)
    {
        var binding = await GetRequiredService<IAccountBindingReader>().GetByBindingAsync(
            tenantId,
            bindingId,
            cancellationToken) ?? throw new InvalidOperationException("A connected binding is required.");
        var namespaceId = AdminSocialInboundConsumer.CounterpartyNamespace(binding);
        var result = await GetRequiredService<ConversationStore>().AppendNativeMessageAsync(
            new ConversationAppendRequest(
                tenantId,
                binding.OwnerUserId,
                binding.Id,
                binding.AuthorizationGeneration,
                binding.Platform,
                namespaceId,
                providerCustomerId,
                ConversationInteractionTypes.Dm,
                Guid.NewGuid(),
                string.IsNullOrWhiteSpace(providerMessageId)
                    ? $"provider-event:{Guid.NewGuid():N}"
                    : $"provider-message:{providerMessageId}",
                ConversationActors.Customer,
                namespaceId,
                providerCustomerId,
                text,
                transcript,
                observedAt,
                DateTimeOffset.UtcNow,
                providerConversationId,
                providerMessageId,
                PostId: null,
                ParentProviderMessageId: replyToProviderMessageId,
                ReplyToMessageId: null,
                ContentState: ConversationContentStates.Observed,
                Visibility: ConversationVisibilities.Visible,
                SourceUpdatedAt: null,
                ResultReferences: null,
                Media: null,
                ScheduleWork: scheduleWork,
                CompareMedia: false),
            cancellationToken);
        return (result.Conversation.Id, result.Conversation.Revision);
    }

    private async Task SeedCommentActivityAsync(
        Guid tenantId,
        Guid bindingId,
        string postId,
        string commentId,
        string text,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        db.SocialActivities.Add(new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = tenantId,
            AccountBindingId = bindingId,
            DeliveryId = $"delivery-{Guid.NewGuid():N}",
            Kind = SocialActivityKind.Comment,
            ResourceId = commentId,
            PlatformPostId = postId,
            Text = text,
            OccurredAt = observedAt
        });
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private async Task<(Guid ConversationId, long Revision)> SeedCommentMessageAsync(
        Guid tenantId,
        Guid bindingId,
        string counterpartNativeId,
        string postId,
        string providerMessageId,
        string text,
        string actor,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        var binding = await GetRequiredService<IAccountBindingReader>().GetByBindingAsync(
            tenantId,
            bindingId,
            cancellationToken) ?? throw new InvalidOperationException("A connected binding is required.");
        var namespaceId = AdminSocialInboundConsumer.CounterpartyNamespace(binding);
        var result = await GetRequiredService<ConversationStore>().AppendNativeMessageAsync(
            new ConversationAppendRequest(
                tenantId,
                binding.OwnerUserId,
                binding.Id,
                binding.AuthorizationGeneration,
                binding.Platform,
                namespaceId,
                counterpartNativeId,
                ConversationInteractionTypes.Comment,
                Guid.NewGuid(),
                $"comment:{providerMessageId}",
                actor,
                namespaceId,
                actor == ConversationActors.Customer
                    ? counterpartNativeId
                    : binding.VerifiedNativeAccountId,
                text,
                Transcript: null,
                observedAt,
                DateTimeOffset.UtcNow,
                ProviderThreadId: null,
                providerMessageId,
                postId,
                ParentProviderMessageId: null,
                ReplyToMessageId: null,
                ContentState: ConversationContentStates.Observed,
                Visibility: ConversationVisibilities.Visible,
                SourceUpdatedAt: null,
                ResultReferences: null,
                Media: null,
                ScheduleWork: false,
                CompareMedia: false),
            cancellationToken);
        return (result.Conversation.Id, result.Conversation.Revision);
    }

    private static string PromptText(RecordedChatCall call) =>
        string.Join(
            "\n",
            new[] { call.Options?.Instructions ?? string.Empty }
                .Concat(call.Messages
                    .SelectMany(item => item.Contents)
                    .Select(content => content switch
                    {
                        TextContent text => text.Text,
                        FunctionResultContent result => result.Result?.ToString() ?? string.Empty,
                        _ => string.Empty
                    }))
                .Where(text => !string.IsNullOrEmpty(text)));

    private static JsonElement DeliveryPart(string? references, int partIndex)
    {
        using var document = JsonDocument.Parse(references ?? "{}");
        return document.RootElement
            .GetProperty("delivery")
            .GetProperty("parts")
            .EnumerateArray()
            .Single(item => item.GetProperty("partIndex").GetInt32() == partIndex)
            .Clone();
    }

    private static byte[] BuildReadReceiptWebhook(
        string eventId,
        string accountId,
        string conversationId,
        string platformMessageId,
        DateTimeOffset statusAt)
    {
        var timestamp = statusAt.ToUniversalTime().ToString("O");
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            id = eventId,
            @event = "message.read",
            account = new
            {
                id = accountId,
                accountId,
                platform = "instagram",
                username = "connected-account"
            },
            timestamp,
            conversation = new
            {
                id = conversationId,
                platformConversationId = "customer",
                status = "active"
            },
            message = new
            {
                id = "provider-message-read",
                conversationId,
                platform = "instagram",
                platformMessageId,
                direction = "outgoing",
                text = (string?)null,
                attachments = Array.Empty<object>(),
                sender = new { id = "connected-account" },
                sentAt = timestamp,
                isRead = true
            },
            statusAt = timestamp
        });
    }

    private static string SignWebhook(ReadOnlySpan<byte> payload, string secret = "test-webhook-secret") =>
        Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload));

    private static ActionNeedDecision SocialActionNeed() =>
        new()
        {
            PendingRelation = ActionNeedPendingRelations.None,
            Occurrences = []
        };

    private static ActionNeedDecision ActionNeedFor(
        string messageId,
        string text,
        string capability = ConversationCapabilities.KnowledgeAnswer,
        bool newTopic = false,
        bool kbChat = true)
    {
        var reference = new ConversationSourceReference
        {
            MessageId = messageId,
            TextField = string.IsNullOrEmpty(text) ? null : ConversationTextFields.Text,
            Start = string.IsNullOrEmpty(text) ? null : 0,
            End = string.IsNullOrEmpty(text) ? null : text.Length
        };
        return new ActionNeedDecision
        {
            PendingRelation = ActionNeedPendingRelations.None,
            TopicRelation = kbChat
                ? newTopic ? ActionNeedTopicRelations.NewTopic : ActionNeedTopicRelations.Continue
                : null,
            KnowledgeAnswer = capability == ConversationCapabilities.KnowledgeAnswer,
            KnowledgeUpdate = capability == ConversationCapabilities.KnowledgeUpdate,
            Calendar = capability == ConversationCapabilities.Calendar,
            Settings = capability == ConversationCapabilities.Settings,
            Handoff = capability == ConversationCapabilities.Handoff,
            Occurrences =
            [
                new ActionNeedOccurrence
                {
                    Capability = capability,
                    SourceRefs = [reference],
                    DependsOn = []
                }
            ]
        };
    }

    private static ActionNeedDecision NoCapabilityActionNeed(
        string topicRelation = ActionNeedTopicRelations.Continue,
        string pendingRelation = ActionNeedPendingRelations.None,
        string? pendingSourceTurnId = null) =>
        new()
        {
            PendingRelation = pendingRelation,
            PendingSourceTurnId = pendingSourceTurnId,
            TopicRelation = topicRelation,
            Occurrences = []
        };

    private static ActionNeedDecision ActionNeedWithPending(
        string pendingRelation,
        string? pendingSourceTurnId,
        ActionNeedDecision decision)
    {
        decision.PendingRelation = pendingRelation;
        decision.PendingSourceTurnId = pendingSourceTurnId;
        return decision;
    }

    private static SelectedNodeResult KnowledgeResult(
        string text,
        Guid[]? evidenceIds = null,
        SearchMemoryJudgment[]? judgments = null,
        SelectedNodeOutcome outcome = SelectedNodeOutcomes.Succeeded,
        string[]? missingFields = null,
        NodeResponseDisposition disposition = NodeResponseDispositions.Answer) =>
        new()
        {
            Outcome = outcome,
            Response = new NodeResponse
            {
                Disposition = disposition,
                Text = text,
                EvidenceIds = evidenceIds?.ToList() ?? [],
                ResultReferences = []
            },
            LastPageJudgments = judgments?.ToList() ?? [],
            MissingFields = missingFields?.ToList()
        };

    private static SearchMemoryJudgment[] Relevant(params Guid[] itemIds) =>
        itemIds.Select(itemId => new SearchMemoryJudgment
        {
            ItemId = itemId,
            Relevance = SearchRelevance.Relevant
        }).ToArray();

    private static void EnqueueSearchMemory(
        TestAiState state,
        string action,
        string query,
        string callId = "search-1") =>
        state.Chats.EnqueueFunctionCall(
            action,
            callId,
            "search_memory",
            new Dictionary<string, object?>
            {
                ["query"] = query
            });

    private static void EnqueueApplyMemory(
        TestAiState state,
        string action,
        SearchMemoryJudgment[] judgments,
        MemoryChangeInput[] changes,
        string callId = "apply-1") =>
        state.Chats.EnqueueFunctionCall(
            action,
            callId,
            "apply_memory_change",
            new Dictionary<string, object?>
            {
                ["lastPageJudgments"] = judgments,
                ["changes"] = changes
            });

    private static void EnqueueRequestHandoff(
        TestAiState state,
        string action,
        string reason,
        SelectedNodeResult completion,
        string callId = "handoff-1") =>
        state.Chats.EnqueueFunctionCall(
            action,
            callId,
            "request_handoff",
            new Dictionary<string, object?>
            {
                ["reason"] = reason,
                ["responseText"] = completion.Response!.Text,
                ["evidenceIds"] = completion.Response.EvidenceIds,
                ["lastPageJudgments"] = completion.LastPageJudgments
            });

    private static InstagramProviderPost CreatePostFixture(string postId, string content) =>
        new()
        {
            Id = postId,
            Status = "published",
            Content = content,
            ContentNotRetained = false,
            CreatedBy = "creator-fixture",
            FromQueue = false,
            ScheduledFor = "2026-12-23T10:00:00Z",
            CreatedAt = "2026-12-23T09:00:00Z",
            UpdatedAt = "2026-12-23T09:00:00Z",
            Tags = [],
            Hashtags = [],
            Mentions = [],
            MediaItems =
            [
                new InstagramProviderPostMediaItem
                {
                    Id = "post-media-fixture",
                    MimeType = "image/png",
                    Url = "https://example.invalid/post.png"
                }
            ],
            Platforms = [],
            Recycling = new InstagramProviderPostRecycling()
        };

    private static InstagramProviderComment CreateCommentThreadFixture(
        string rootId,
        string? currentId = null,
        string? rootPlatformId = null,
        string? currentPlatformId = null)
    {
        var replies = new List<InstagramProviderComment>();
        if (currentId is not null)
        {
            replies.Add(new InstagramProviderComment
            {
                Id = "page-reply",
                Message = "Please send a photo by DM.",
                CreatedTime = "2026-12-23T10:01:00Z",
                FromValue = new InstagramProviderCommentFromValue
                {
                    Id = "page-fixture",
                    IsOwner = true
                },
                ParentId = rootId,
                LikeCount = 0,
                ReplyCount = 0,
                Platform = "instagram"
            });
            replies.Add(new InstagramProviderComment
            {
                Id = currentId,
                PlatformCommentId = currentPlatformId,
                Message = "Can you confirm here?",
                CreatedTime = "2026-12-23T10:02:00Z",
                FromValue = new InstagramProviderCommentFromValue { Id = "customer-fixture" },
                ParentId = rootId,
                LikeCount = 0,
                ReplyCount = 0,
                Platform = "instagram"
            });
        }

        return new InstagramProviderComment
        {
            Id = rootId,
            PlatformCommentId = rootPlatformId,
            Message = "What is the public price for this?",
            CreatedTime = "2026-12-23T10:00:00Z",
            FromValue = new InstagramProviderCommentFromValue { Id = "customer-fixture" },
            LikeCount = 0,
            ReplyCount = replies.Count,
            Platform = "instagram",
            Replies = replies
        };
    }

    private static Task<int> InsertLegacyAsync(
        VitreumKnowledgeDbContext db,
        Guid id,
        Guid tenantId,
        string key,
        string content,
        int version,
        string status,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveUntil,
        DateTimeOffset created,
        CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "VitreumBusinessKnowledge"
                ("Id", "TenantId", "KnowledgeKey", "Kind", "Content", "SourceName", "SourceUri",
                 "Version", "Status", "EffectiveFrom", "EffectiveUntil", "CreatedAt", "UpdatedAt")
            VALUES
                ({id}, {tenantId}, {key}, {"policy"}, {content}, {"test"}, {null},
                 {version}, {status}, {effectiveFrom}, {effectiveUntil}, {created}, {created})
            """, cancellationToken);

    private sealed record TestOwner(Guid TenantId, Guid UserId, Guid Session);

}

internal sealed class CompactionResult
{
    public string? Summary { get; set; }
}

internal sealed class TestAiState
    {
        public TestAiState()
        {
            var model = "test-chat";
            Options = new AiRuntimeOptions(
                AiRuntimeOptions.CloudflareProvider,
                "account-fixture",
                "token-fixture",
                model,
                "test-embedding",
                8,
                "test-transcription")
            {
                ChatProfiles = new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase)
                {
                    ["default"] = new(
                        "default",
                        model,
                        new AiChatInputCapabilities(Text: true, Images: true, MaxImages: 8),
                        new AiChatOutputCapabilities(Text: true, StructuredJson: true),
                        ContextWindowTokens: 262144),
                    ["vision"] = new(
                        "vision",
                        model,
                        new AiChatInputCapabilities(Text: true, Images: true, MaxImages: 16),
                        new AiChatOutputCapabilities(Text: true, StructuredJson: true),
                        ContextWindowTokens: 262144)
                },
                ChatRoutes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [AiChatActions.ActionNeed + AiChatActions.ImageSuffix] = "vision",
                    [AiChatActions.KnowledgeRead + AiChatActions.ImageSuffix] = "vision",
                    [AiChatActions.KnowledgeUpdate + AiChatActions.ImageSuffix] = "vision",
                    [AiChatActions.Response + AiChatActions.ImageSuffix] = "vision",
                    [AiChatActions.Settings + AiChatActions.ImageSuffix] = "vision"
                }
            };
            Embeddings = new DeterministicEmbeddingGenerator(Options.EmbeddingDimensions);
            QueryEmbeddings = new DeterministicEmbeddingGenerator(Options.EmbeddingDimensions);
            Chats = new ScriptedChatClientFactory(Options.ChatProfiles["default"]);
        }

        public AiRuntimeOptions Options { get; }
        public DeterministicEmbeddingGenerator Embeddings { get; }
        public DeterministicEmbeddingGenerator QueryEmbeddings { get; }
        public ScriptedChatClientFactory Chats { get; }
    }

internal sealed class ScriptedChatClientFactory(AiChatProfile profile) : IAiChatClientFactory
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private readonly ConcurrentDictionary<string, ConcurrentQueue<Func<IReadOnlyList<ChatMessage>, ChatOptions?, ChatResponse>>> _responses = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentQueue<RecordedChatCall> _calls = new();

        public IReadOnlyList<RecordedChatCall> Calls => _calls.ToArray();
        public Task? CompactionGate { get; set; }
        public TaskCompletionSource CompactionStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ResolvedAiChatClient DefaultClient => new(profile, new ScriptedChatClient("default", this));

        public ResolvedAiChatClient Resolve(string action, AiChatRequirements? requirements = null) =>
            new(profile, new ScriptedChatClient(action, this));

        public void EnqueueText(string action, string text)
        {
            Enqueue(action, (_, _) => new ChatResponse(
                new ChatMessage(ChatRole.Assistant, text))
            {
                ModelId = profile.Model,
                Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5, TotalTokenCount = 15 }
            });
        }

        public void EnqueueResult<T>(string action, T value)
        {
            if (value is CompactionResult compaction)
            {
                EnqueueText(action, compaction.Summary!);
                return;
            }
            if (value is SelectedNodeResult nodeResult)
            {
                EnqueueFunctionCall(action, "complete-" + Guid.NewGuid().ToString("N"), "complete_result",
                    new Dictionary<string, object?> { ["result"] = nodeResult });
                return;
            }

            var json = JsonSerializer.Serialize(value, JsonOptions);
            EnqueueText(action, json);
        }

        public void EnqueueJsonWithoutUsage<T>(string action, T value)
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            Enqueue(action, (_, _) => new ChatResponse(
                new ChatMessage(ChatRole.Assistant, json))
            {
                ModelId = profile.Model
            });
        }

        public void EnqueueJsonWithUsage<T>(
            string action,
            T value,
            long outputTokens,
            ChatFinishReason? finishReason = null,
            long inputTokens = 10)
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            Enqueue(action, (_, _) =>
            {
                var response = new ChatResponse(
                    new ChatMessage(ChatRole.Assistant, json))
                {
                    ModelId = profile.Model,
                    Usage = new UsageDetails
                    {
                        InputTokenCount = inputTokens,
                        OutputTokenCount = outputTokens,
                        TotalTokenCount = inputTokens + outputTokens
                    }
                };
                if (finishReason is not null)
                {
                    response.FinishReason = finishReason;
                }

                return response;
            });
        }

        public void EnqueueFunctionCall(
            string action,
            string callId,
            string functionName,
            IDictionary<string, object?>? arguments = null)
        {
            Enqueue(action, (_, _) => new ChatResponse(
                new ChatMessage(
                    ChatRole.Assistant,
                    [new FunctionCallContent(callId, functionName, arguments ?? new Dictionary<string, object?>())]))
            {
                ModelId = profile.Model,
                Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5, TotalTokenCount = 15 }
            });
        }

        public void EnqueueFailure(string action) =>
            Enqueue(action, (_, _) => throw new InvalidOperationException("Scripted provider failure."));

        public void EnqueueException(string action, Exception exception) =>
            Enqueue(action, (_, _) => throw exception);

        public int CallCount(string action) => _calls.Count(item => item.Action == action);

        private void Enqueue(
            string action,
            Func<IReadOnlyList<ChatMessage>, ChatOptions?, ChatResponse> response) =>
            _responses.GetOrAdd(action, _ => new()).Enqueue(response);

        private async Task<ChatResponse> InvokeAsync(
            string action,
            IEnumerable<ChatMessage> messages,
            ChatOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var materialized = messages.ToArray();
            _calls.Enqueue(new RecordedChatCall(action, materialized, options?.Clone()));
            if (!_responses.TryGetValue(action, out var queue) || !queue.TryDequeue(out var response))
            {
                throw new InvalidOperationException($"No scripted response for action '{action}'.");
            }

            if (action == AiChatActions.Compaction && CompactionGate is { } gate)
            {
                CompactionStarted.TrySetResult();
                await gate.WaitAsync(cancellationToken);
            }
            return response(materialized, options);
        }

        private sealed class ScriptedChatClient(string action, ScriptedChatClientFactory owner) : IChatClient
        {
            public Task<ChatResponse> GetResponseAsync(
                IEnumerable<ChatMessage> messages,
                ChatOptions? options = null,
                CancellationToken cancellationToken = default) =>
                owner.InvokeAsync(action, messages, options, cancellationToken);

            public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
                IEnumerable<ChatMessage> messages,
                ChatOptions? options = null,
                [EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                await Task.CompletedTask;
                yield break;
            }

            public object? GetService(Type serviceType, object? serviceKey = null) =>
                serviceType.IsInstanceOfType(this) ? this : null;

            public void Dispose()
            {
            }
        }
    }

internal sealed record RecordedChatCall(
        string Action,
        IReadOnlyList<ChatMessage> Messages,
        ChatOptions? Options);

internal sealed class DeterministicEmbeddingGenerator(int dimensions)
        : IEmbeddingGenerator<string, Embedding<float>>
    {
        public int CallCount { get; private set; }

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values,
            EmbeddingGenerationOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            var embeddings = values.Select(value => new Embedding<float>(Vector(value).AsMemory())).ToArray();
            return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(embeddings)
            {
                Usage = new UsageDetails
                {
                    InputTokenCount = embeddings.Length,
                    TotalTokenCount = embeddings.Length
                }
            });
        }

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose()
        {
        }

        private float[] Vector(string value)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
            var vector = new float[dimensions];
            for (var index = 0; index < vector.Length; index++)
            {
                vector[index] = (hash[index % hash.Length] / 255f) * 2f - 1f;
            }

            if (vector.All(item => item == 0))
            {
                vector[0] = 1f;
            }

            return vector;
        }
    }

internal sealed class WorkerOperatingPlaneState
{
    public Func<InstagramRead, SocialPageRequest?, CancellationToken, Task<InstagramProviderResult>> ReadAsync
    { get; set; } = (_, _, _) => throw new InvalidOperationException("Unexpected worker read.");

    public List<(string CommandIdentity, InstagramCommand Command)> Writes { get; } = [];
}

internal sealed class WorkerOperatingPlane(
    ICurrentTenant currentTenant,
    WorkerOperatingPlaneState state) : IInstagramOperatingPlane
{
    public Task<InstagramProviderResult> ReadAsync(
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default) =>
        state.ReadAsync(request, page, cancellationToken);

    public Task<InstagramProviderResult> ReadBoundAsync(
        Guid bindingId,
        long bindingGeneration,
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default) =>
        ReadAsync(request, page, cancellationToken);

    public Task<InstagramWriteResult> ExecuteAsync(
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default)
    {
        Assert.True(currentTenant.Id.HasValue && currentTenant.Id.Value != Guid.Empty);
        state.Writes.Add((commandIdentity, command));
        return Task.FromResult(new InstagramWriteResult(
            $"provider-worker-{state.Writes.Count}",
            "confirmed"));
    }

    public Task<InstagramWriteResult> ExecuteBoundAsync(
        Guid bindingId,
        long bindingGeneration,
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(commandIdentity, command, cancellationToken);

    public Task<InstagramWriteResult> ResolveCommandAsync(
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new InstagramWriteResult(resourceId, "confirmed"));

    public Task<InstagramWriteResult> ResolveBoundCommandAsync(
        Guid bindingId,
        long bindingGeneration,
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default) =>
        ResolveCommandAsync(commandIdentity, resourceId, cancellationToken);

    public Task<SocialPage<InstagramResource>> ListPostsAsync(
        Posts request,
        SocialPageRequest page,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<InstagramWriteResult> PublishAsync(
        string commandIdentity,
        InstagramPost post,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

internal sealed class StubTranscriptionService : IAiTranscriptionService
    {
        public string Result { get; set; } = "Voice transcript";
        public int Calls { get; private set; }

        public Task<string> TranscribeAsync(
            AiTranscriptionRequest request,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }

internal sealed class ScriptedOperatingPlane(ICurrentTenant currentTenant, Guid tenantId)
        : IInstagramOperatingPlane
    {
        public Func<InstagramRead, SocialPageRequest?, CancellationToken, InstagramProviderResult> ReadHandler { get; set; } =
            (_, _, _) => throw new InvalidOperationException("Unexpected read.");

        public int ReadCalls { get; private set; }
        public int WriteCalls { get; private set; }

        public Task<InstagramProviderResult> ReadAsync(
            InstagramRead request,
            SocialPageRequest? page = null,
            CancellationToken cancellationToken = default)
        {
            Assert.Equal(tenantId, currentTenant.Id);
            ReadCalls++;
            return Task.FromResult(ReadHandler(request, page, cancellationToken));
        }

        public Task<InstagramProviderResult> ReadBoundAsync(
            Guid bindingId,
            long bindingGeneration,
            InstagramRead request,
            SocialPageRequest? page = null,
            CancellationToken cancellationToken = default) =>
            ReadAsync(request, page, cancellationToken);

        public Task<InstagramWriteResult> ExecuteAsync(
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot write Instagram data.");
        }

        public Task<InstagramWriteResult> ExecuteBoundAsync(
            Guid bindingId,
            long bindingGeneration,
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default) =>
            ExecuteAsync(commandIdentity, command, cancellationToken);

        public Task<InstagramWriteResult> ResolveCommandAsync(
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot resolve Instagram writes.");
        }

        public Task<InstagramWriteResult> ResolveBoundCommandAsync(
            Guid bindingId,
            long bindingGeneration,
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default) =>
            ResolveCommandAsync(commandIdentity, resourceId, cancellationToken);

        public Task<SocialPage<InstagramResource>> ListPostsAsync(
            Posts request,
            SocialPageRequest page,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Dry runs do not list posts.");

        public Task<InstagramWriteResult> PublishAsync(
            string commandIdentity,
            InstagramPost post,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot publish Instagram data.");
        }
    }

internal sealed class CommentPlane(ICurrentTenant currentTenant, Guid tenantId)
        : IInstagramOperatingPlane
    {
        public InstagramProviderPost PostResponse { get; set; } = null!;
        public IReadOnlyList<InstagramProviderComment> CommentRows { get; set; } = [];
        public int ReadCalls { get; private set; }
        public int WriteCalls { get; private set; }

        public Task<InstagramProviderResult> ReadAsync(
            InstagramRead request,
            SocialPageRequest? page = null,
            CancellationToken cancellationToken = default)
        {
            Assert.Equal(tenantId, currentTenant.Id);
            ReadCalls++;
            return request switch
            {
                Vitreum.Social.Comments => Task.FromResult(new InstagramProviderResult(
                    "listPostComments",
                    new InstagramProviderListPostCommentsResponse
                    {
                        Data = CommentRows.ToList(),
                        Pagination = new() { HasMore = false },
                        Meta = new() { Platform = "instagram" }
                    })),
                Vitreum.Social.Post => Task.FromResult(new InstagramProviderResult("getPost", PostResponse)),
                _ => throw new InvalidOperationException("Unexpected comment read.")
            };
        }

        public Task<InstagramProviderResult> ReadBoundAsync(
            Guid bindingId,
            long bindingGeneration,
            InstagramRead request,
            SocialPageRequest? page = null,
            CancellationToken cancellationToken = default) =>
            ReadAsync(request, page, cancellationToken);

        public Task<InstagramWriteResult> ExecuteAsync(
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot write Instagram data.");
        }

        public Task<InstagramWriteResult> ExecuteBoundAsync(
            Guid bindingId,
            long bindingGeneration,
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default) =>
            ExecuteAsync(commandIdentity, command, cancellationToken);

        public Task<InstagramWriteResult> ResolveCommandAsync(
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot resolve Instagram writes.");
        }

        public Task<InstagramWriteResult> ResolveBoundCommandAsync(
            Guid bindingId,
            long bindingGeneration,
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default) =>
            ResolveCommandAsync(commandIdentity, resourceId, cancellationToken);

        public Task<SocialPage<InstagramResource>> ListPostsAsync(
            Posts request,
            SocialPageRequest page,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Dry runs do not list posts.");

        public Task<InstagramWriteResult> PublishAsync(
            string commandIdentity,
            InstagramPost post,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot publish Instagram data.");
        }
    }

internal sealed record LiveChannelWrite(string CommandIdentity, InstagramCommand Command);

internal sealed class LiveChannelPlane(ICurrentTenant currentTenant, Guid tenantId)
    : IInstagramOperatingPlane
{
    private readonly List<LiveChannelWrite> writes = [];
    private readonly TaskCompletionSource writeObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Func<InstagramRead, SocialPageRequest?, CancellationToken, InstagramProviderResult> ReadHandler { get; set; } =
        (_, _, _) => throw new InvalidOperationException("Unexpected read.");
    public Func<string, string, CancellationToken, Task<InstagramWriteResult>>? ResolveHandler { get; set; }

    public bool FailWrites { get; set; }

    public IReadOnlyList<LiveChannelWrite> Writes => writes;
    public Task WriteObserved => writeObserved.Task;
    public int ReadCalls { get; private set; }
    public int WriteCalls => writes.Count;
    public int ResolveCalls { get; private set; }

    public Task<InstagramProviderResult> ReadAsync(
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default)
    {
        Assert.Equal(tenantId, currentTenant.Id);
        ReadCalls++;
        return Task.FromResult(ReadHandler(request, page, cancellationToken));
    }

    public Task<InstagramProviderResult> ReadBoundAsync(
        Guid bindingId,
        long bindingGeneration,
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default) =>
        ReadAsync(request, page, cancellationToken);

    public Task<InstagramWriteResult> ExecuteAsync(
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default)
    {
        Assert.Equal(tenantId, currentTenant.Id);
        writes.Add(new LiveChannelWrite(commandIdentity, command));
        writeObserved.TrySetResult();
        if (FailWrites)
        {
            throw new SocialProviderException("rate_limited");
        }

        return Task.FromResult(new InstagramWriteResult($"provider-{writes.Count}", "confirmed"));
    }

    public Task<InstagramWriteResult> ExecuteBoundAsync(
        Guid bindingId,
        long bindingGeneration,
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(commandIdentity, command, cancellationToken);

    public Task<InstagramWriteResult> ResolveCommandAsync(
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default)
    {
        Assert.Equal(tenantId, currentTenant.Id);
        ResolveCalls++;
        return ResolveHandler is null
            ? throw new InvalidOperationException("Unexpected resolve.")
            : ResolveHandler(commandIdentity, resourceId, cancellationToken);
    }

    public Task<InstagramWriteResult> ResolveBoundCommandAsync(
        Guid bindingId,
        long bindingGeneration,
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default) =>
        ResolveCommandAsync(commandIdentity, resourceId, cancellationToken);

    public Task<SocialPage<InstagramResource>> ListPostsAsync(
        Posts request,
        SocialPageRequest page,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Unexpected post listing.");

    public Task<InstagramWriteResult> PublishAsync(
        string commandIdentity,
        InstagramPost post,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Unexpected publish.");
}

internal sealed class StaticHttpClientFactory(byte[] bytes, string contentType) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) =>
        new(new StaticResponseHandler(bytes, contentType), disposeHandler: true);
}

internal sealed class StaticResponseHandler(byte[] bytes, string contentType) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}

internal sealed class ThrowingHttpClientFactory : IHttpClientFactory
{
    public HttpClient CreateClient(string name) =>
        throw new InvalidOperationException("Unexpected media download.");
}

internal sealed class RecordingHttpClientFactory(
    byte[] bytes,
    string contentType,
    ICollection<string> userAgents) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) =>
        new(new RecordingResponseHandler(bytes, contentType, userAgents), disposeHandler: true);
}

internal sealed class RecordingResponseHandler(
    byte[] bytes,
    string contentType,
    ICollection<string> userAgents) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        userAgents.Add(request.Headers.UserAgent.ToString());
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}
