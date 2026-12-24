using System.Collections.Concurrent;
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
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task OwnerTeachesRevisesReplaysAndKeepsPrivateMediaScoped()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var core = GetRequiredService<ConversationCore>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var state = GetRequiredService<TestAiState>();
        var mediaId = Guid.NewGuid();
        var mediaBytes = new byte[] { 1, 2, 3, 4 };
        var clientMessageId = Guid.NewGuid();

        state.Chats.EnqueueJson(AiChatActions.OwnerDecision, new OwnerMemoryDecision
        {
            Kind = OwnerMemoryDecisionKinds.Apply,
            Reply = "I saved the short haircut price and its reference image.",
            Additions = [new OwnerMemoryAddition
            {
                Statement = "A short haircut costs 50 dollars.",
                ImageMediaIds = [mediaId]
            }]
        });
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
        Assert.Equal(0, state.QueryEmbeddings.CallCount);
        Assert.True(first.MemoryChanged);
        Assert.False(first.Replayed);
        Assert.Equal(1, first.Head);
        var prompt = string.Join("\n", state.Chats.Calls
            .SelectMany(call => call.Messages)
            .SelectMany(message => message.Contents)
            .OfType<TextContent>()
            .Select(content => content.Text));
        Assert.Contains($"mediaId={mediaId:D}", prompt);
        Assert.DoesNotContain($"mediaId={mediaId:N}", prompt);
        var item = Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));
        Assert.Equal("A short haircut costs 50 dollars.", item.Statement);
        Assert.Equal(mediaId, Assert.Single(item.Images).MediaId);
        Assert.Equal(mediaBytes, (await store.ReadMediaBatchAsync(
            owner.TenantId,
            owner.UserId,
            [mediaId],
            ct))[mediaId].Bytes);
        Assert.Equal(mediaBytes, (await store.ReadActiveReferenceMediaBatchAsync(
            owner.TenantId,
            [mediaId],
            ct))[mediaId].Bytes);
        Assert.Empty(await store.ReadMediaBatchAsync(owner.TenantId, Guid.NewGuid(), [mediaId], ct));
        Assert.Empty(await store.ReadActiveReferenceMediaBatchAsync(Guid.NewGuid(), [mediaId], ct));

        var replay = await core.RunOwnerAsync(firstRequest, ct);
        Assert.True(replay.Replayed);
        Assert.Equal(1, replay.Head);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.OwnerDecision));

        state.Chats.EnqueueJson(AiChatActions.OwnerDecision, new OwnerMemoryDecision
        {
            Kind = OwnerMemoryDecisionKinds.Apply,
            Reply = "The short haircut price is now 55 dollars.",
            Revisions = [new OwnerMemoryRevision
            {
                ItemId = item.ItemId,
                ObservedVersionId = item.VersionId,
                Statement = "A short haircut costs 55 dollars."
            }]
        });
        var revised = await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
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
        Assert.Equal(2, state.Chats.CallCount(AiChatActions.OwnerDecision));
        var followUpImage = Assert.Single(state.Chats.Calls
            .Last(call => call.Action == AiChatActions.OwnerDecision)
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

        state.Chats.EnqueueJson(AiChatActions.OwnerDecision, new OwnerMemoryDecision
        {
            Kind = OwnerMemoryDecisionKinds.Apply,
            Reply = "Saved.",
            Additions = [new OwnerMemoryAddition { Statement = "The salon opens at 9." }]
        });
        await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                0,
                "We open at 9.",
                []),
            ct);

        state.Chats.EnqueueJson(AiChatActions.OwnerDecision, new OwnerMemoryDecision
        {
            Kind = OwnerMemoryDecisionKinds.Clarify,
            Reply = "Do you mean all weekdays?"
        });
        var clarification = await core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                1,
                "We open at 9 on weekdays except holidays.",
                []),
            ct);
        Assert.Null(clarification.ErrorCode);
        Assert.False(clarification.MemoryChanged);
        Assert.Equal("Do you mean all weekdays?", clarification.Turn.Reply);
        Assert.Single(await store.ReadActiveItemsAsync(owner.TenantId, ct));

        var calls = state.Chats.CallCount(AiChatActions.OwnerDecision);
        await Assert.ThrowsAsync<BusinessMemoryConflictException>(() => core.RunOwnerAsync(
            new OwnerConversationRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                1,
                "This was based on an old head.",
                []),
            ct));
        Assert.Equal(calls, state.Chats.CallCount(AiChatActions.OwnerDecision));

        state.Chats.EnqueueFailure(AiChatActions.OwnerDecision);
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
        Assert.Equal(calls + 1, state.Chats.CallCount(AiChatActions.OwnerDecision));
    }

    [Fact]
    public async Task LegacyBackfillKeepsOnlyEffectiveApprovedFactsAndReportsAmbiguity()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = await CreateOwnerAsync(ct);
        var second = await CreateOwnerAsync(ct);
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
        using (GetRequiredService<ICurrentTenant>().Change(first.TenantId))
        {
            var active = Assert.Single(await GetRequiredService<BusinessMemoryStore>()
                .ReadActiveItemsAsync(first.TenantId, ct));
            Assert.Equal("Short haircut price is 50 dollars.", active.Statement);
            Assert.Equal("services", active.LegacyKey);
            Assert.Equal(2, active.VersionNo);
            var evidence = Assert.Single(await GetRequiredService<BusinessKnowledgeService>()
                .SearchAsync(first.TenantId, "short haircut price", cancellationToken: ct));
            Assert.Equal(active.Statement, evidence.Content);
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
            Assert.Empty(await GetRequiredService<BusinessMemoryStore>()
                .ReadActiveItemsAsync(second.TenantId, ct));
        }
    }

    [Fact]
    public async Task StyleAndPrivateMediaUseTheAuthenticatedOwnerScope()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var other = await CreateOwnerAsync(ct);
        var sessions = GetRequiredService<VitreumRequestSession>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var mediaId = Guid.NewGuid();
        var bytes = new byte[] { 7, 8, 9 };

        using (GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        {
            await store.CommitTurnAsync(
                new BusinessMemoryCommitRequest(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    0,
                    0,
                    "Reference photo",
                    [new BusinessMemoryMediaInput(mediaId, "image/jpeg", bytes)],
                    "Saved the photo.",
                    null,
                    null),
                ct);
        }

        var style = new BusinessAssistantStyleController(sessions, store)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        Assert.IsType<UnauthorizedResult>((await style.Get(ct)).Result);
        style.Request.Headers.Cookie = $"vitreum_session={owner.Session:N}";
        style.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.Equal(BusinessMemoryStyles.Match, (await style.Get(ct)).Value!.Style);
        Assert.Equal(BusinessMemoryStyles.Formal, (await style.Update(new("formal"), ct)).Value!.Style);
        Assert.Equal(400, Assert.IsType<ObjectResult>((await style.Update(new("loud"), ct)).Result).StatusCode);

        var media = new PrivateMemoryMediaController(sessions, store)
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
    public async Task DmDryRunUsesOwnerKnowledgeAndConversationMediaWithoutWriting()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var evidence = GetRequiredService<InstagramDryRunEvidenceStore>();
        var conversations = GetRequiredService<ConversationCore>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        var conversationId = "conversation-fixture";
        var mediaBytes = new byte[] { 10, 11, 12 };

        using (tenant.Change(owner.TenantId))
        {
            var generated = await state.Embeddings.GenerateAsync(
                ["Short haircut costs 50 dollars."],
                cancellationToken: ct);
            await store.CommitTurnAsync(
                new BusinessMemoryCommitRequest(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    0,
                    0,
                    "Teach the haircut price.",
                    [],
                    "Saved.",
                    null,
                    new BusinessMemoryProposal(
                        [new BusinessMemoryVersionWrite(
                            null,
                            null,
                            "Short haircut costs 50 dollars.",
                            generated[0].Vector.ToArray(),
                            BusinessMemoryStore.EmbeddingProfile(state.Options),
                            [])],
                        [])),
                ct);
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
        state.Chats.EnqueueText(
            AiChatActions.DmDraft,
            "For that short haircut, the price is 50 dollars.");
        var dryRun = new InstagramDmDryRun(
            new AdminInstagramOperations(tenant, plane),
            conversations,
            evidence);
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
        Assert.Equal(0, state.QueryEmbeddings.CallCount);
        Assert.Equal("For that short haircut, the price is 50 dollars.", result.Draft);
        Assert.Equal(0, plane.WriteCalls);
        var stored = Assert.Single(evidence.DmDrafts, item => item.Key.TenantId == owner.TenantId);
        Assert.Equal("current-message", stored.MessageId);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.DmDraft);
        Assert.NotEmpty(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        var prompt = string.Join("\n", call.Messages
            .SelectMany(item => item.Contents)
            .OfType<TextContent>()
            .Select(item => item.Text));
        Assert.Contains("Short haircut costs 50 dollars.", prompt);
        Assert.Contains("This is the length I mean.", prompt);

        var readCount = plane.ReadCalls;
        var duplicate = await dryRun.RunAsync(message, ct);
        Assert.Equal("duplicate", duplicate.ReasonCode);
        Assert.Equal(readCount, plane.ReadCalls);

        var echo = await dryRun.RunAsync(message with { ProviderMessageId = "page-message" }, ct);
        Assert.Equal("page_echo", echo.ReasonCode);
        Assert.Equal(readCount + 1, plane.ReadCalls);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.DmDraft));

        state.Chats.EnqueueText(
            AiChatActions.DmDraft,
            "Please share that photo again so I can help.");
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
        var missingCall = state.Chats.Calls.Last(item => item.Action == AiChatActions.DmDraft);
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
        var evidence = GetRequiredService<InstagramDryRunEvidenceStore>();
        var conversations = GetRequiredService<ConversationCore>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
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
            await store.CommitTurnAsync(
                new BusinessMemoryCommitRequest(
                    owner.TenantId,
                    owner.UserId,
                    Guid.NewGuid(),
                    0,
                    0,
                    "Teach the public-price rule.",
                    [],
                    "Saved.",
                    null,
                    new BusinessMemoryProposal(
                        [new BusinessMemoryVersionWrite(
                            null,
                            null,
                            "Public comments do not announce prices; ask customers to send a photo by DM.",
                            generated[0].Vector.ToArray(),
                            BusinessMemoryStore.EmbeddingProfile(state.Options),
                            [])],
                        [])),
                ct);
        }

        evidence.SeedPostMedia(
            new InstagramCommentPostFixtureMediaKey(owner.TenantId, bindingId, postId, 0),
            "image/png",
            mediaBytes);
        state.Chats.EnqueueJson(AiChatActions.CommentDecision, new PublicCommentDecision
        {
            Kind = PublicCommentDecisionKinds.Draft,
            Reply = "Please send a clear photo by DM so we can help."
        });
        var dryRun = new InstagramCommentDryRun(
            new AdminInstagramOperations(tenant, plane),
            conversations,
            evidence);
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
        Assert.Equal(0, state.QueryEmbeddings.CallCount);
        Assert.Equal("Please send a clear photo by DM so we can help.", draft.Decision!.Reply);
        Assert.Equal(0, plane.WriteCalls);
        var record = Assert.Single(evidence.CommentDecisions, item => item.Key.TenantId == owner.TenantId);
        Assert.Equal("root-comment", record.Key.RootThreadId);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.CommentDecision);
        Assert.NotEmpty(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        var prompt = string.Join("\n", call.Messages
            .SelectMany(item => item.Contents)
            .OfType<TextContent>()
            .Select(item => item.Text));
        Assert.Contains("Winter haircut examples.", prompt);
        Assert.Contains("What is the public price for this?", prompt);
        Assert.Contains("Public comments do not announce prices", prompt);
        Assert.Equal(
            1,
            prompt.Split("Can you confirm here?", StringSplitOptions.None).Length - 1);
        Assert.Equal(2, plane.ReadCalls);

        var readsBeforeSkip = plane.ReadCalls;
        var callsBeforeSkip = state.Chats.Calls.Count;
        var own = await dryRun.RunAsync(current with { IsOwnAccount = true }, ct);
        Assert.Equal("own_page", own.ReasonCode);
        var emoji = await dryRun.RunAsync(current with { Text = "😍😍" }, ct);
        Assert.Equal("non_textual", emoji.ReasonCode);
        Assert.Equal(readsBeforeSkip, plane.ReadCalls);
        Assert.Equal(callsBeforeSkip, state.Chats.Calls.Count);

        state.Chats.EnqueueJson(AiChatActions.CommentDecision, new PublicCommentDecision
        {
            Kind = PublicCommentDecisionKinds.NoReply,
            Reply = string.Empty
        });
        var noReply = await dryRun.RunAsync(current with { CommentId = "no-reply-current" }, ct);
        Assert.Equal(InstagramDryRunOutcome.NoReply, noReply.Outcome);
        Assert.Equal(PublicCommentDecisionKinds.NoReply, noReply.Decision!.Kind);

        var failureOwner = await CreateOwnerAsync(ct);
        var failurePlane = new CommentPlane(tenant, failureOwner.TenantId)
        {
            PostResponse = CreatePostFixture(postId, "Failure post."),
            CommentRows = [CreateCommentThreadFixture("failure-root")]
        };
        state.Chats.EnqueueFailure(AiChatActions.CommentDecision);
        var failureDryRun = new InstagramCommentDryRun(
            new AdminInstagramOperations(tenant, failurePlane),
            conversations,
            evidence);
        var failed = await failureDryRun.RunAsync(
            new SocialCommentReceivedEto(
                new SocialEventContext(failureOwner.TenantId, bindingId, "delivery-failure", DateTimeOffset.UtcNow),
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
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);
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
        var imageBytes = new byte[] { 10, 11, 12 };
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
                            },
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
        state.Chats.EnqueueText(
            AiChatActions.DmDraft,
            "For that short haircut, the price is 50 dollars.");
        var coordinator = CreateCoordinator(plane, new StaticHttpClientFactory(imageBytes, "image/png"));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal("confirmed", result.State);
        var write = Assert.Single(plane.Writes);
        var send = Assert.IsType<SendMessage>(write.Command);
        Assert.Equal(providerConversationId, send.ConversationId);
        Assert.Equal("For that short haircut, the price is 50 dollars.", send.Text);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.DmDraft);
        var prompt = PromptText(call);
        Assert.Contains("Short haircut costs 50 dollars.", prompt);
        Assert.Contains("I would like the short haircut shown here.", prompt);
        Assert.Contains("This is the length I mean.", prompt);
        var images = call.Messages
            .SelectMany(item => item.Contents)
            .OfType<DataContent>()
            .ToArray();
        Assert.Equal(2, images.Length);
        Assert.All(images, item => Assert.Equal("image/png", item.MediaType));

        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Outbound = await db.Messages.AsNoTracking().SingleAsync(
                    item => item.TenantId == owner.TenantId &&
                            item.ConversationId == conversationId &&
                            item.Direction == "outbound",
                    token),
                Media = await db.MessageMedia.AsNoTracking()
                    .Where(item => item.TenantId == owner.TenantId && item.ConversationId == conversationId)
                    .ToListAsync(token)
            },
            ct);
        Assert.Equal("For that short haircut, the price is 50 dollars.", stored.Outbound.Text);
        Assert.Equal("ai", stored.Outbound.Actor);
        Assert.Equal("provider-1", stored.Outbound.ProviderMessageId);
        Assert.Equal(2, stored.Media.Count);
        Assert.All(stored.Media, row =>
        {
            Assert.Equal("image", row.Kind);
            Assert.Equal(imageBytes, row.Bytes);
        });

        var readsBeforeReplay = plane.ReadCalls;
        var replay = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);
        Assert.Equal("already_sent", replay.State);
        Assert.True(replay.Sent);
        Assert.Equal(readsBeforeReplay, plane.ReadCalls);
        Assert.Single(plane.Writes);
        Assert.Equal(1, state.Chats.CallCount(AiChatActions.DmDraft));
    }

    [Fact]
    public async Task LiveDmUsesProviderOrderForSplitPhotoAndCaption()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);

        var providerConversationId = $"split-{Guid.NewGuid():N}";
        var imageAt = new DateTimeOffset(2026, 12, 24, 2, 10, 32, 804, TimeSpan.Zero);
        var captionAt = imageAt.AddMilliseconds(-554);
        var (conversationId, _) = await SeedDmConversationAsync(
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
        long revision;
        using (tenant.Change(owner.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
            var conversation = await db.Conversations.SingleAsync(item => item.Id == conversationId, ct);
            revision = conversation.RecordInbound(captionAt);
            db.Messages.Add(new AdminMessage(
                Guid.NewGuid(),
                owner.TenantId,
                conversation.Id,
                conversation.CustomerId,
                "caption-message",
                providerEventId: null,
                commandIdentity: null,
                conversationRevision: revision,
                "inbound",
                "customer",
                "Please check this photo.",
                captionAt,
                "provider-live",
                transcript: null,
                replyToProviderMessageId: null));
            await db.SaveChangesAsync(ct);
            await uow.CompleteAsync(ct);
        }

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
        state.Chats.EnqueueText(AiChatActions.DmDraft, "I can see the photo.");
        var userAgents = new List<string>();
        var coordinator = CreateCoordinator(
            plane,
            new RecordingHttpClientFactory(imageBytes, "image/jpeg", userAgents));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Single(plane.Writes);
        Assert.Contains("Vitreum-Instagram-Media/1.0", Assert.Single(userAgents));
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.DmDraft);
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
                Media = await db.MessageMedia.AsNoTracking()
                    .SingleAsync(item => item.TenantId == owner.TenantId && item.ConversationId == conversationId, token)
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
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);
        await TeachMemoryAsync(owner, "Short haircut costs 50 dollars.", ct);

        var providerConversationId = $"worker-{Guid.NewGuid():N}";
        var observedAt = DateTimeOffset.UtcNow;
        var (conversationId, revision) = await SeedDmConversationAsync(
            owner.TenantId,
            bindingId,
            "customer-worker",
            providerConversationId,
            "worker-message",
            "How much is a short haircut?",
            observedAt,
            transcript: null,
            replyToProviderMessageId: null,
            ct);

        using (var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
            var conversation = await db.Conversations.SingleAsync(
                item => item.Id == conversationId && item.TenantId == owner.TenantId,
                ct);
            conversation.SetOwnership("ai");
            conversation.ScheduleAi(revision, observedAt);
            await db.SaveChangesAsync(ct);
            await uow.CompleteAsync(ct);
        }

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
        state.Chats.EnqueueText(
            AiChatActions.DmDraft,
            "A short haircut costs 50 dollars.");

        var worker = new AdminAiWorker(
            GetRequiredService<IServiceScopeFactory>(),
            GetRequiredService<ILogger<AdminAiWorker>>());
        var claim = await worker.TryClaimAsync(ct);

        Assert.NotNull(claim);
        Assert.Equal(conversationId, claim.ConversationId);
        await worker.ProcessAsync(claim, ct);

        var write = Assert.Single(workerPlane.Writes);
        var send = Assert.IsType<SendMessage>(write.Command);
        Assert.Equal(providerConversationId, send.ConversationId);
        Assert.Equal("A short haircut costs 50 dollars.", send.Text);

        var stored = await ReadAdminAsync(
            owner.TenantId,
            async (db, token) => new
            {
                Outbound = await db.Messages.AsNoTracking().SingleAsync(
                    item => item.TenantId == owner.TenantId &&
                            item.ConversationId == conversationId &&
                            item.Direction == "outbound",
                    token),
                Conversation = await db.Conversations.AsNoTracking().SingleAsync(
                    item => item.Id == conversationId && item.TenantId == owner.TenantId,
                    token)
            },
            ct);
        Assert.Equal("A short haircut costs 50 dollars.", stored.Outbound.Text);
        Assert.Null(stored.Conversation.PendingAiRevision);
        Assert.Null(stored.Conversation.ProcessingAiRevision);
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
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);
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
        state.Chats.EnqueueText(AiChatActions.DmDraft, "The short haircut is 50 dollars.");
        var coordinator = CreateCoordinator(plane, new StaticHttpClientFactory(audioBytes, "audio/ogg"));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        Assert.Equal(1, transcription.Calls);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.DmDraft);
        Assert.Contains("I would like the short haircut.", PromptText(call));
        Assert.Empty(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.MessageMedia.AsNoTracking()
                .SingleAsync(
                    item => item.TenantId == owner.TenantId && item.ConversationId == conversationId,
                    token),
            ct);
        Assert.Equal("audio", stored.Kind);
        Assert.Equal(audioBytes, stored.Bytes);
        Assert.Equal("I would like the short haircut.", stored.Transcription);
    }

    [Fact]
    public async Task LiveDmUnavailableImageRemainsExplicitAndIsNotDownloaded()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var state = GetRequiredService<TestAiState>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);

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
        state.Chats.EnqueueText(AiChatActions.DmDraft, "Please share the photo again by DM.");
        var coordinator = CreateCoordinator(plane, new ThrowingHttpClientFactory());
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.DmDraft);
        var prompt = PromptText(call);
        Assert.Contains("current:photo-message:0", prompt);
        Assert.Contains("\"available\":false", prompt);
        Assert.Empty(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());
        Assert.Equal(1, plane.ReadCalls);
        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.MessageMedia.AsNoTracking()
                .SingleAsync(
                    item => item.TenantId == owner.TenantId && item.ConversationId == conversationId,
                    token),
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
        await SeedConnectedBindingAsync(other.TenantId, foreignBinding, ct);
        var (mismatchedConversationId, mismatchedRevision) = await SeedDmConversationAsync(
            owner.TenantId,
            foreignBinding,
            "customer-mismatch",
            $"mismatch-{Guid.NewGuid():N}",
            "mismatch-message",
            "How much is the haircut?",
            DateTimeOffset.UtcNow,
            transcript: null,
            replyToProviderMessageId: null,
            cancellationToken: ct);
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
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);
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
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);
        await TeachMemoryAsync(
            owner,
            "Public comments do not announce prices; ask customers to send a photo by DM.",
            ct);

        var observedAt = DateTimeOffset.UtcNow;
        const string postId = "post-comment-live";
        const string platformCommentId = "current-comment";
        const string providerCommentId = "account-fixture:post-comment-live:current-comment";
        var customerId = await SeedCustomerAsync(owner.TenantId, "customer-fixture", observedAt, ct);
        var (conversationId, revision) = await SeedCommentConversationAsync(
            owner.TenantId,
            bindingId,
            customerId,
            postId,
            platformCommentId,
            observedAt,
            ct);
        var (noReplyConversationId, noReplyRevision) = await SeedCommentConversationAsync(
            owner.TenantId,
            bindingId,
            customerId,
            postId,
            "no-reply-current",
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
        state.Chats.EnqueueJson(AiChatActions.CommentDecision, new PublicCommentDecision
        {
            Kind = PublicCommentDecisionKinds.Draft,
            Reply = "Please send a clear photo by DM so we can help."
        });
        var coordinator = CreateCoordinator(plane, new StaticHttpClientFactory(postImageBytes, "image/png"));
        var result = await RunCoordinatorAsync(coordinator, owner.TenantId, conversationId, revision, ct);

        Assert.True(result.Sent);
        var write = Assert.Single(plane.Writes);
        var reply = Assert.IsType<ReplyComment>(write.Command);
        Assert.Equal(providerCommentId, reply.CommentId);
        Assert.Equal(postId, reply.PostId);
        Assert.Equal("Please send a clear photo by DM so we can help.", reply.Text);
        var call = Assert.Single(state.Chats.Calls, item => item.Action == AiChatActions.CommentDecision);
        var prompt = PromptText(call);
        Assert.Contains("Winter haircut examples.", prompt);
        Assert.Contains("What is the public price for this?", prompt);
        Assert.Contains("Can you confirm here?", prompt);
        Assert.Contains("Public comments do not announce prices", prompt);
        Assert.DoesNotContain("PRIVATE DM SENTINEL", prompt, StringComparison.Ordinal);
        Assert.Single(call.Messages.SelectMany(item => item.Contents).OfType<DataContent>());

        var stored = await ReadAdminAsync(
            owner.TenantId,
            (db, token) => db.Messages.AsNoTracking()
                .SingleAsync(
                    item => item.TenantId == owner.TenantId &&
                            item.ConversationId == conversationId &&
                            item.Direction == "outbound",
                    token),
            ct);
        Assert.Equal("ai-comment", stored.Source);
        Assert.Equal("Please send a clear photo by DM so we can help.", stored.Text);

        state.Chats.EnqueueJson(AiChatActions.CommentDecision, new PublicCommentDecision
        {
            Kind = PublicCommentDecisionKinds.NoReply,
            Reply = string.Empty
        });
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
        var (lateConversationId, lateRevision) = await SeedCommentConversationAsync(
            owner.TenantId,
            bindingId,
            customerId,
            postId,
            lateCommentId,
            observedAt,
            ct);
        await SeedCommentActivityAsync(
            owner.TenantId,
            bindingId,
            customerId,
            postId,
            lateCommentId,
            "What is the keratin treatment timeline?",
            observedAt,
            ct);
        hideProviderComment = true;
        state.Chats.EnqueueJson(AiChatActions.CommentDecision, new PublicCommentDecision
        {
            Kind = PublicCommentDecisionKinds.Draft,
            Reply = "Please send a photo by DM and we will confirm the timeline."
        });
        var fallback = await RunCoordinatorAsync(coordinator, owner.TenantId, lateConversationId, lateRevision, ct);
        Assert.True(fallback.Sent);
        Assert.Equal(2, plane.Writes.Count);
        var fallbackReply = Assert.IsType<ReplyComment>(plane.Writes[1].Command);
        Assert.Equal(lateCommentId, fallbackReply.CommentId);
        Assert.Equal(postId, fallbackReply.PostId);
        var fallbackPrompt = PromptText(state.Chats.Calls.Last(item => item.Action == AiChatActions.CommentDecision));
        Assert.Contains("What is the keratin treatment timeline?", fallbackPrompt);
        Assert.Contains("Winter haircut examples.", fallbackPrompt);
        Assert.Equal(3, state.Chats.CallCount(AiChatActions.CommentDecision));
    }

    [Fact]
    public async Task CommentIntakeIgnoresOwnNonTextAndUnconnectedBinding()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateOwnerAsync(ct);
        var tenant = GetRequiredService<ICurrentTenant>();
        var bindingId = Guid.NewGuid();
        await SeedConnectedBindingAsync(owner.TenantId, bindingId, ct);
        var observedAt = DateTimeOffset.UtcNow;
        var handler = new AdminSocialActivityHandler(
            GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>(),
            GetRequiredService<ICancellationTokenProvider>(),
            GetRequiredService<IInstagramBindingReader>());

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
                Activities = await db.SocialActivities.AsNoTracking()
                    .CountAsync(item => item.TenantId == owner.TenantId, token)
            },
            ct);
        Assert.Equal(0, counts.Conversations);
        Assert.Equal(2, counts.Activities);
    }

    private async Task<TestOwner> CreateOwnerAsync(CancellationToken cancellationToken)
    {
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var session = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        return new TestOwner(principal.TenantId, principal.UserId, session);
    }

    private async Task TeachMemoryAsync(TestOwner owner, string statement, CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(owner.TenantId);
        var state = GetRequiredService<TestAiState>();
        var store = GetRequiredService<BusinessMemoryStore>();
        var generated = await state.Embeddings.GenerateAsync(
            [statement],
            cancellationToken: cancellationToken);
        await store.CommitTurnAsync(
            new BusinessMemoryCommitRequest(
                owner.TenantId,
                owner.UserId,
                Guid.NewGuid(),
                0,
                0,
                "Teach business memory.",
                [],
                "Saved.",
                null,
                new BusinessMemoryProposal(
                    [new BusinessMemoryVersionWrite(
                        null,
                        null,
                        statement,
                        generated[0].Vector.ToArray(),
                        BusinessMemoryStore.EmbeddingProfile(state.Options),
                        [])],
                    [])),
            cancellationToken);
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
            GetRequiredService<IInstagramBindingReader>(),
            new InstagramChannelEvidenceReader(operations),
            media,
            GetRequiredService<ILogger<AdminConversationCoordinator>>());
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

    private async Task SeedConnectedBindingAsync(
        Guid tenantId,
        Guid bindingId,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
        db.InstagramAccounts.Add(new InstagramAccountBinding(
            bindingId,
            tenantId,
            $"profile-{bindingId:N}",
            $"account-{bindingId:N}",
            $"platform-{bindingId:N}"));
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private async Task<Guid> SeedCustomerAsync(
        Guid tenantId,
        string providerCustomerId,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        var customer = await db.Customers.SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.Provider == "zernio" &&
                    item.ProviderCustomerId == providerCustomerId,
            cancellationToken);
        if (customer is null)
        {
            customer = new AdminCustomer(Guid.NewGuid(), tenantId, "zernio", providerCustomerId, observedAt);
            db.Customers.Add(customer);
            await db.SaveChangesAsync(cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return customer.Id;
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
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        var customer = await db.Customers.SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.Provider == "zernio" &&
                    item.ProviderCustomerId == providerCustomerId,
            cancellationToken);
        if (customer is null)
        {
            customer = new AdminCustomer(Guid.NewGuid(), tenantId, "zernio", providerCustomerId, observedAt);
            db.Customers.Add(customer);
        }

        var conversation = new AdminConversation(
            Guid.NewGuid(),
            tenantId,
            customer.Id,
            providerConversationId,
            observedAt,
            accountBindingId: bindingId,
            channel: "dm");
        var revision = conversation.RecordInbound(observedAt);
        db.Conversations.Add(conversation);
        db.Messages.Add(new AdminMessage(
            Guid.NewGuid(),
            tenantId,
            conversation.Id,
            customer.Id,
            providerMessageId,
            providerEventId: null,
            commandIdentity: null,
            conversationRevision: revision,
            "inbound",
            "customer",
            text,
            observedAt,
            "provider-live",
            transcript,
            replyToProviderMessageId));
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return (conversation.Id, revision);
    }

    private async Task SeedCommentActivityAsync(
        Guid tenantId,
        Guid bindingId,
        Guid customerId,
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
            CustomerId = customerId,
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

    private async Task<(Guid ConversationId, long Revision)> SeedCommentConversationAsync(
        Guid tenantId,
        Guid bindingId,
        Guid customerId,
        string postId,
        string commentId,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        var conversation = new AdminConversation(
            Guid.NewGuid(),
            tenantId,
            customerId,
            $"comment:{Guid.NewGuid():N}",
            observedAt,
            accountBindingId: bindingId,
            channel: "public_comment",
            platformPostId: postId,
            platformCommentId: commentId);
        var revision = conversation.RecordInbound(observedAt);
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return (conversation.Id, revision);
    }

    private static string PromptText(RecordedChatCall call) =>
        string.Join(
            "\n",
            call.Messages
                .SelectMany(item => item.Contents)
                .OfType<TextContent>()
                .Select(item => item.Text));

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

internal sealed class TestAiState
    {
        public TestAiState()
        {
            var model = "test-chat";
            Options = new AiRuntimeOptions(
                AiRuntimeOptions.RequiredProvider,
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
                    [AiChatActions.OwnerDecision + AiChatActions.ImageSuffix] = "vision",
                    [AiChatActions.DmDraft + AiChatActions.ImageSuffix] = "vision",
                    [AiChatActions.CommentDecision + AiChatActions.ImageSuffix] = "vision"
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

        public void EnqueueJson<T>(string action, T value)
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            EnqueueText(action, json);
        }

        public void EnqueueFailure(string action) =>
            Enqueue(action, (_, _) => throw new InvalidOperationException("Scripted provider failure."));

        public int CallCount(string action) => _calls.Count(item => item.Action == action);

        private void Enqueue(
            string action,
            Func<IReadOnlyList<ChatMessage>, ChatOptions?, ChatResponse> response) =>
            _responses.GetOrAdd(action, _ => new()).Enqueue(response);

        private Task<ChatResponse> InvokeAsync(
            string action,
            IEnumerable<ChatMessage> messages,
            ChatOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var materialized = messages.ToArray();
            _calls.Enqueue(new RecordedChatCall(action, materialized, options));
            if (!_responses.TryGetValue(action, out var queue) || !queue.TryDequeue(out var response))
            {
                throw new InvalidOperationException($"No scripted response for action '{action}'.");
            }

            return Task.FromResult(response(materialized, options));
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

    public Task<InstagramWriteResult> ResolveCommandAsync(
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new InstagramWriteResult(resourceId, "confirmed"));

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

        public Task<InstagramWriteResult> ExecuteAsync(
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot write Instagram data.");
        }

        public Task<InstagramWriteResult> ResolveCommandAsync(
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot resolve Instagram writes.");
        }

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

        public Task<InstagramWriteResult> ExecuteAsync(
            string commandIdentity,
            InstagramCommand command,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot write Instagram data.");
        }

        public Task<InstagramWriteResult> ResolveCommandAsync(
            string commandIdentity,
            string resourceId,
            CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            throw new InvalidOperationException("Dry runs cannot resolve Instagram writes.");
        }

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

    public Func<InstagramRead, SocialPageRequest?, CancellationToken, InstagramProviderResult> ReadHandler { get; set; } =
        (_, _, _) => throw new InvalidOperationException("Unexpected read.");

    public IReadOnlyList<LiveChannelWrite> Writes => writes;
    public int ReadCalls { get; private set; }
    public int WriteCalls => writes.Count;

    public Task<InstagramProviderResult> ReadAsync(
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default)
    {
        Assert.Equal(tenantId, currentTenant.Id);
        ReadCalls++;
        return Task.FromResult(ReadHandler(request, page, cancellationToken));
    }

    public Task<InstagramWriteResult> ExecuteAsync(
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default)
    {
        Assert.Equal(tenantId, currentTenant.Id);
        writes.Add(new LiveChannelWrite(commandIdentity, command));
        return Task.FromResult(new InstagramWriteResult($"provider-{writes.Count}", "confirmed"));
    }

    public Task<InstagramWriteResult> ResolveCommandAsync(
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Unexpected resolve.");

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
