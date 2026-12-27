using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;
using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

[Collection("Social integration")]
public sealed class ZernioWebhookIngressTests : AbpIntegratedTest<SocialTestModule>
{
    private const string Secret = "test-webhook-secret";

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task ValidSignedEventIsPersistedOnceAndReplayIsStable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedAccountAsync(cancellationToken);
        var payload = BuildMessageEvent("evt-1", principal.AccountId, "hello");
        var signature = Sign(payload);

        var firstIngress = GetRequiredService<IZernioWebhookIngress>();
        var first = await firstIngress.AcceptAsync(payload, signature, cancellationToken);

        Assert.Equal(SocialWebhookDisposition.Accepted, first.Disposition);
        var firstEvent = Assert.IsType<SocialInboundEventReceipt>(first.Event);
        Assert.Equal(principal.TenantId, firstEvent.TenantId);
        Assert.Equal("evt-1", firstEvent.ProviderEventId);
        Assert.Equal("social.message.received", firstEvent.EventType);
        Assert.Equal(principal.AccountId, firstEvent.ProviderAccountId);
        Assert.Equal(64, firstEvent.PayloadSha256.Length);

        using var scope = ServiceProvider.CreateScope();
        var replayIngress = scope.ServiceProvider.GetRequiredService<IZernioWebhookIngress>();
        var replay = await replayIngress.AcceptAsync(payload, signature, cancellationToken);

        Assert.Equal(SocialWebhookDisposition.Duplicate, replay.Disposition);
        Assert.Equal(firstEvent.IngressId, Assert.IsType<SocialInboundEventReceipt>(replay.Event).IngressId);

        using (GetRequiredService<ICurrentTenant>().Change(principal.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            var persisted = Assert.Single(await db.InboundEvents.AsNoTracking().ToListAsync(cancellationToken));
            Assert.Equal(firstEvent.IngressId, persisted.Id);
            Assert.Equal(firstEvent.PayloadSha256, persisted.PayloadSha256);
            Assert.Equal(payload, persisted.PayloadBody);
            Assert.NotNull(persisted.AccountBindingId);
            await uow.CompleteAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task DuplicateProviderEventWithDifferentPayloadFailsClosed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedAccountAsync(cancellationToken);
        var original = BuildMessageEvent("evt-conflict", principal.AccountId, "first");
        var conflicting = BuildMessageEvent("evt-conflict", principal.AccountId, "changed");
        var ingress = GetRequiredService<IZernioWebhookIngress>();

        var accepted = await ingress.AcceptAsync(original, Sign(original), cancellationToken);
        var conflict = await ingress.AcceptAsync(conflicting, Sign(conflicting), cancellationToken);

        Assert.Equal(SocialWebhookDisposition.Accepted, accepted.Disposition);
        Assert.Equal(SocialWebhookDisposition.ConflictingDuplicate, conflict.Disposition);
        Assert.Equal(
            Assert.IsType<SocialInboundEventReceipt>(accepted.Event).IngressId,
            Assert.IsType<SocialInboundEventReceipt>(conflict.Event).IngressId);
    }

    [Fact]
    public async Task InvalidSignatureMalformedUnsupportedAndUnknownAccountCauseNoSideEffects()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedAccountAsync(cancellationToken);
        var ingress = GetRequiredService<IZernioWebhookIngress>();
        var valid = BuildMessageEvent("evt-valid", principal.AccountId, "hello");

        var invalidSignature = await ingress.AcceptAsync(valid, "00", cancellationToken);
        Assert.Equal(SocialWebhookDisposition.InvalidSignature, invalidSignature.Disposition);

        var malformed = Encoding.UTF8.GetBytes("{not-json");
        var malformedResult = await ingress.AcceptAsync(malformed, Sign(malformed), cancellationToken);
        Assert.Equal(SocialWebhookDisposition.InvalidPayload, malformedResult.Disposition);

        var unsupported = BuildMessageEvent("evt-unsupported", principal.AccountId, "hello", eventName: "unsupported.event");
        var unsupportedResult = await ingress.AcceptAsync(unsupported, Sign(unsupported), cancellationToken);
        Assert.Equal(SocialWebhookDisposition.Quarantined, unsupportedResult.Disposition);
        Assert.Null(unsupportedResult.Event!.TenantId);
        var quarantinedReplay = await ingress.AcceptAsync(unsupported, Sign(unsupported), cancellationToken);
        Assert.Equal(SocialWebhookDisposition.Quarantined, quarantinedReplay.Disposition);
        Assert.Equal(unsupportedResult.Event.IngressId, quarantinedReplay.Event!.IngressId);

        var unknown = BuildMessageEvent("evt-unknown", $"unknown-{Guid.NewGuid():N}", "hello");
        var unknownResult = await ingress.AcceptAsync(unknown, Sign(unknown), cancellationToken);
        Assert.Equal(SocialWebhookDisposition.Ignored, unknownResult.Disposition);

        using (GetRequiredService<ICurrentTenant>().Change(principal.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            Assert.Empty(await db.InboundEvents.AsNoTracking().ToListAsync(cancellationToken));
            await uow.CompleteAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task ValidSignedEventWithUnusableAccountShapeIsRetainedWithoutTenantBinding()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await CreateConnectedAccountAsync(ct);
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            id = Guid.NewGuid().ToString(),
            @event = "message.received",
            account = new { platform = "instagram", id = principal.AccountId, accountId = "conflicting-account" }
        });
        var ingress = GetRequiredService<IZernioWebhookIngress>();

        var result = await ingress.AcceptAsync(body, Sign(body), ct);
        var replay = await ingress.AcceptAsync(body, Sign(body), ct);

        Assert.Equal(SocialWebhookDisposition.Quarantined, result.Disposition);
        Assert.Equal(SocialWebhookDisposition.Quarantined, replay.Disposition);
        Assert.Equal(result.Event!.IngressId, replay.Event!.IngressId);
        Assert.Null(result.Event.TenantId);
        using var tenantFilter = GetRequiredService<IDataFilter<IMultiTenant>>().Disable();
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
        var item = await db.InboundEvents.AsNoTracking().SingleAsync(item => item.Id == result.Event.IngressId, ct);
        Assert.Null(item.AccountBindingId);
        Assert.Equal("provider_contract", item.ProcessingErrorStage);
        Assert.Equal("provider_schema_drift", item.ProcessingErrorCode);
        Assert.Equal(body, item.PayloadBody);
        await uow.CompleteAsync(ct);
    }

    [Fact]
    public async Task AliasWebhookUsesOnlyItsKeySecretAndBindingScope()
    {
        var ct = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(ct);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";

        using (GetRequiredService<ICurrentTenant>().Change(principal.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            var connection = new UserProviderConnection(
                Guid.NewGuid(),
                principal.TenantId,
                principal.UserId,
                ProviderApiKeyDefaults.SecondId,
                ProviderApiKeyDefaults.Provider,
                ProviderApiKeyDefaults.Platform);
            db.UserProviderConnections.Add(connection);
            db.AccountBindings.Add(new AccountBinding(
                Guid.NewGuid(),
                principal.TenantId,
                principal.UserId,
                connection.Id,
                profileId,
                accountId,
                $"platform-{Guid.NewGuid():N}"));
            await db.SaveChangesAsync(ct);
            await uow.CompleteAsync(ct);
        }

        var payload = BuildMessageEvent("evt-second-key", accountId, "hello second key");
        var ingress = GetRequiredService<IZernioWebhookIngress>();
        var wrongSecret = await ingress.AcceptAsync(
            ProviderApiKeyDefaults.SecondAlias,
            payload,
            Sign(payload),
            ct);
        Assert.Equal(SocialWebhookDisposition.InvalidSignature, wrongSecret.Disposition);

        var correctSecret = await ingress.AcceptAsync(
            ProviderApiKeyDefaults.SecondAlias,
            payload,
            Sign(payload, "test-webhook-secret-2"),
            ct);
        Assert.Equal(SocialWebhookDisposition.Accepted, correctSecret.Disposition);
        Assert.Equal(principal.TenantId, correctSecret.Event!.TenantId);

        var legacyRoute = await ingress.AcceptAsync(
            payload,
            Sign(payload),
            ct);
        Assert.Equal(SocialWebhookDisposition.Ignored, legacyRoute.Disposition);
    }

    [Fact]
    public async Task RoutingUsesCanonicalProviderBindingNotAmbientTenant()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await CreateConnectedAccountAsync(cancellationToken);
        var second = await CreateConnectedAccountAsync(cancellationToken);
        var payload = BuildMessageEvent("evt-route", first.AccountId, "tenant-one");

        SocialWebhookResult result;
        using (GetRequiredService<ICurrentTenant>().Change(second.TenantId))
        {
            result = await GetRequiredService<IZernioWebhookIngress>()
                .AcceptAsync(payload, Sign(payload), cancellationToken);
        }

        Assert.Equal(SocialWebhookDisposition.Accepted, result.Disposition);
        Assert.Equal(first.TenantId, Assert.IsType<SocialInboundEventReceipt>(result.Event).TenantId);

        using (GetRequiredService<ICurrentTenant>().Change(second.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            Assert.Empty(await db.InboundEvents.AsNoTracking().ToListAsync(cancellationToken));
            await uow.CompleteAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task SocialInboundEventMigrationIsApplied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """SELECT COUNT(*) FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204210000_SocialInboundEvents'""";
        var count = Assert.IsType<long>(await command.ExecuteScalarAsync(cancellationToken));
        Assert.Equal(1L, count);
    }


    [Fact]
    public async Task DurableProcessorNormalizesOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        var payload = BuildMessageEvent(Guid.NewGuid().ToString(), account.AccountId, "hello");
        var accepted = await GetRequiredService<IZernioWebhookIngress>().AcceptAsync(payload,Sign(payload),ct);
        Assert.Equal(SocialWebhookDisposition.Accepted,accepted.Disposition);
        using var scope = ServiceProvider.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
        while (await processor.ProcessOneAsync(ct)) { }
        using (GetRequiredService<ICurrentTenant>().Change(account.TenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew:true,isTransactional:false))
        {
            var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            var item = await db.InboundEvents.AsNoTracking().SingleAsync(x => x.Id == accepted.Event!.IngressId,ct);
            Assert.Equal("processed",item.ProcessingState); Assert.Equal(1,item.ProcessingAttempts);
            Assert.Null(item.PayloadBody);
            Assert.Contains("20261210130000_SocialCommandRecovery",await db.Database.GetAppliedMigrationsAsync(ct));
            await uow.CompleteAsync(ct);
        }
    }
    [Fact]
    public async Task SignedUnroutableAutomationAndTransportEventsAreStrictlyValidatedAndRetained()
    {
        var ct = TestContext.Current.CancellationToken;
        var workflow = $$"""
            {"id":"{{Guid.NewGuid():N}}","event":"workflow.run.started","timestamp":"2026-12-14T02:03:00Z",
             "profiles":[{"id":"profile","externalId":null}],"workflow":{"id":"workflow","name":"Welcome"},
             "execution":{"id":"execution","status":"running"},"conversation":{"id":"conversation"},
             "contact":null,"trigger":{"type":"inbound_message","text":"Hello"}
            }
            """;
        var malformedWorkflow = $$"""
            {"id":"{{Guid.NewGuid():N}}","event":"workflow.run.failed","timestamp":"2026-12-14T02:03:00Z",
             "workflow":{"id":"workflow","name":"Welcome"},"execution":{"id":"execution","status":"failed","unmapped":true},
             "conversation":null,"contact":null,"trigger":{"type":"inbound_message","text":"Hello"}
            }
            """;
        var sequence = $$"""
            {"id":"{{Guid.NewGuid():N}}","event":"sequence.exited","timestamp":"2026-12-14T02:03:00Z",
             "sequence":{"id":"sequence","name":"Onboarding"},"contact":{"id":"customer"},
             "enrollment":{"id":"enrollment"},"exitReason":"replied"}
            """;
        var probe = $$"""
            {"id":"{{Guid.NewGuid():N}}","event":"webhook.test","timestamp":"2026-12-14T02:03:00Z","message":"Provider transport test"}
            """;
        var ingress = GetRequiredService<IZernioWebhookIngress>();
        await AssertQuarantined(workflow, "provider_account_binding_unproven");
        await AssertQuarantined(sequence, "provider_account_binding_unproven");
        await AssertQuarantined(probe, "provider_transport_probe");
        await AssertQuarantined(malformedWorkflow, "provider_schema_drift");

        async Task AssertQuarantined(string json, string reason)
        {
            var body = Encoding.UTF8.GetBytes(json);
            var result = await ingress.AcceptAsync(body, Sign(body), ct);
            Assert.Equal(SocialWebhookDisposition.Quarantined, result.Disposition);
            var receipt = Assert.IsType<SocialInboundEventReceipt>(result.Event);
            Assert.Null(receipt.TenantId);
            Assert.Null(receipt.ProviderAccountId);
            Assert.Equal(receipt, (await ingress.AcceptAsync(body, Sign(body), ct)).Event);
            using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
            var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            var row = await db.InboundEvents.AsNoTracking().SingleAsync(item => item.Id == receipt.IngressId, ct);
            Assert.Equal("failed", row.ProcessingState);
            Assert.Equal(reason, row.ProcessingErrorCode);
            Assert.Equal(body, row.PayloadBody);
            await uow.CompleteAsync(ct);
        }
    }

    [Fact]
    public async Task LedgerSuppressesDuplicateAndAmbiguousWritesAndRejectsChangedIntent()
    {
        var ct = TestContext.Current.CancellationToken; var account = await CreateConnectedAccountAsync(ct);
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(account.TenantId);
        var executor = GetRequiredService<SocialCommandExecutor>(); var identity = Guid.NewGuid().ToString(); var calls = 0;
        var command = new SendMessage("conversation","hello");
        InstagramWriteResult Send(string key) { calls++; return new("message","succeeded"); }
        await executor.ExecuteAsync(account.TenantId,identity,account.AccountId,command,Send,ct);
        await executor.ExecuteAsync(account.TenantId,identity,account.AccountId,command,Send,ct);
        Assert.Equal(1,calls);
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(account.TenantId,identity,account.AccountId,new SendMessage("conversation","changed"),Send,ct));
        var ambiguous = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(account.TenantId,ambiguous,account.AccountId,command,_ => { calls++; throw new SocialProviderException("provider_unavailable"); },ct));
        var replay = await executor.ExecuteAsync(account.TenantId,ambiguous,account.AccountId,command,Send,ct);
        Assert.Equal("ambiguous",replay.State); Assert.Equal(2,calls);
    }

    [Fact]
    public async Task SendMessageReconciliationRequiresOneExactOutgoingProviderMessage()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(account.TenantId);
        var executor = GetRequiredService<SocialCommandExecutor>();
        var conversationId = $"conversation-{Guid.NewGuid():N}";
        const string text = "Exact outgoing message";
        var command = new SendMessage(conversationId, text);
        var identity = Guid.NewGuid().ToString();

        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId,
            identity,
            account.AccountId,
            command,
            _ => throw new SocialProviderException("provider_unavailable"),
            ct));

        var reconciled = await executor.ResolveAsync(
            account.TenantId,
            identity,
            string.Empty,
            (request, _) =>
            {
                var messages = Assert.IsType<Messages>(request);
                Assert.Equal(conversationId, messages.ConversationId);
                return MessagePage(
                    account.AccountId,
                    conversationId,
                    OutgoingMessage("message-match", account.AccountId, conversationId, text));
            },
            ct);
        Assert.Equal("reconciled", reconciled.State);
        Assert.Equal("message-match", reconciled.ResourceId);

        var duplicateIdentity = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId, duplicateIdentity, account.AccountId, command,
            _ => throw new SocialProviderException("provider_unavailable"), ct));
        var duplicate = await Assert.ThrowsAsync<SocialProviderException>(() => executor.ResolveAsync(
            account.TenantId,
            duplicateIdentity,
            string.Empty,
            (_, _) => MessagePage(
                account.AccountId,
                conversationId,
                OutgoingMessage("message-one", account.AccountId, conversationId, text),
                OutgoingMessage("message-two", account.AccountId, conversationId, text)),
            ct));
        Assert.Equal("reconciliation_unproven", duplicate.Code);

        var attachmentCommand = command with { AttachmentUrl = "https://media.example/item.jpg" };
        var attachmentIdentity = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId, attachmentIdentity, account.AccountId, attachmentCommand,
            _ => throw new SocialProviderException("provider_unavailable"), ct));
        var attachment = await Assert.ThrowsAsync<SocialProviderException>(() => executor.ResolveAsync(
            account.TenantId,
            attachmentIdentity,
            string.Empty,
            (_, _) => MessagePage(
                account.AccountId,
                conversationId,
                OutgoingMessage("attachment-match", account.AccountId, conversationId, text)),
            ct));
        Assert.Equal("reconciliation_unproven", attachment.Code);

        var autoIdentity = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId, autoIdentity, account.AccountId, command,
            _ => throw new SocialProviderException("provider_unavailable"), ct));
        var replay = await executor.ExecuteAsync(
            account.TenantId,
            null,
            null,
            autoIdentity,
            account.AccountId,
            command,
            _ => throw new InvalidOperationException("A recoverable command must not send again."),
            ct,
            (_, _) => MessagePage(
                account.AccountId,
                conversationId,
                OutgoingMessage("message-auto", account.AccountId, conversationId, text)));
        Assert.Equal("reconciled", replay.State);
        Assert.Equal("message-auto", replay.ResourceId);
    }

    [Fact]
    public async Task ReplyCommentReconciliationRequiresUniqueOwnedReplyUnderExactParent()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(account.TenantId);
        var executor = GetRequiredService<SocialCommandExecutor>();
        const string postId = "post-reconcile";
        const string parentLeaf = "parent-reconcile";
        var parentId = $"{account.AccountId}:{postId}:{parentLeaf}";
        var command = new ReplyComment(parentId, "Exact public reply");
        var identity = Guid.NewGuid().ToString();

        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId,
            identity,
            account.AccountId,
            command,
            _ => throw new SocialProviderException("provider_unavailable"),
            ct));

        var reconciled = await executor.ResolveAsync(
            account.TenantId,
            identity,
            string.Empty,
            (request, _) =>
            {
                var comments = Assert.IsType<Comments>(request);
                Assert.Equal(postId, comments.PostId);
                Assert.Null(comments.ParentCommentId);
                return CommentPage(
                    postId,
                    CommentNode(
                        account.AccountId,
                        postId,
                        parentLeaf,
                        "Original customer comment",
                        owner: false,
                        CommentNode(account.AccountId, postId, "reply-match", command.Text, owner: true)));
            },
            ct);
        Assert.Equal("reconciled", reconciled.State);
        Assert.Equal($"{account.AccountId}:{postId}:reply-match", reconciled.ResourceId);

        var duplicateIdentity = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId, duplicateIdentity, account.AccountId, command,
            _ => throw new SocialProviderException("provider_unavailable"), ct));
        var duplicate = await Assert.ThrowsAsync<SocialProviderException>(() => executor.ResolveAsync(
            account.TenantId,
            duplicateIdentity,
            string.Empty,
            (_, _) => CommentPage(
                postId,
                CommentNode(
                    account.AccountId,
                    postId,
                    parentLeaf,
                    "Original customer comment",
                    owner: false,
                    CommentNode(account.AccountId, postId, "reply-one", command.Text, owner: true),
                    CommentNode(account.AccountId, postId, "reply-two", command.Text, owner: true))),
            ct));
        Assert.Equal("reconciliation_unproven", duplicate.Code);

        var missingIdentity = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SocialProviderException>(() => executor.ExecuteAsync(
            account.TenantId, missingIdentity, account.AccountId, command,
            _ => throw new SocialProviderException("provider_unavailable"), ct));
        var missing = await Assert.ThrowsAsync<SocialProviderException>(() => executor.ResolveAsync(
            account.TenantId,
            missingIdentity,
            string.Empty,
            (_, _) => CommentPage(
                postId,
                CommentNode(
                    account.AccountId,
                    postId,
                    parentLeaf,
                    "Original customer comment",
                    owner: false,
                    CommentNode(account.AccountId, postId, "reply-other", "Different reply", owner: true))),
            ct));
        Assert.Equal("reconciliation_unproven", missing.Code);
    }

    [Fact]
    public async Task OutboundReceiptsReplayWithoutPayloadAndMediaReferencesStayInTheBoundAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateConnectedAccountAsync(ct);
        var other = await CreateConnectedAccountAsync(ct);
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var executor = GetRequiredService<SocialCommandExecutor>();
        var plane = GetRequiredService<IInstagramOperatingPlane>();
        var media = new InstagramMediaTransfer("https://media.example/item", "https://uploads.example/item",
            new DateTimeOffset(2026, 12, 14, 14, 0, 0, TimeSpan.Zero));
        var linkId = Guid.NewGuid().ToString("N");
        const string uploadId = "upload";
        using (currentTenant.Change(owner.TenantId))
        {
            var command = new BeginUpload("item.jpg", "image/jpeg", 300L);
            await executor.ExecuteAsync(owner.TenantId, "begin", owner.AccountId, command,
                _ => new(uploadId, "succeeded", new("createMediaUpload", new InstagramProviderMediaUpload()), Media: media), ct);
            var replay = await executor.ExecuteAsync(owner.TenantId, "begin", owner.AccountId, command,
                _ => throw new InvalidOperationException("The same command must not create another upload."), ct);
            Assert.Equal(media, replay.Media);
            Assert.Null(replay.Result);
            await executor.ExecuteAsync(owner.TenantId, "link", owner.AccountId, new CreateMediaUploadLink(),
                _ => new(linkId, "succeeded"), ct);
            var typing = new Typing("thread");
            await executor.ExecuteAsync(owner.TenantId, "typing", owner.AccountId, typing, _ => new("thread", "succeeded", Inbox: new(false)), ct);
            var prior = await executor.ExecuteAsync(owner.TenantId, "typing", owner.AccountId, typing,
                _ => throw new InvalidOperationException("The same command must not send another typing indicator."), ct);
            Assert.False(prior.Inbox?.TypingSent);
        }
        using (currentTenant.Change(other.TenantId))
        {
            var foreignUpload = await Assert.ThrowsAsync<SocialProviderException>(() =>
                plane.ExecuteAsync("complete-foreign", new CompleteUpload(uploadId), ct));
            Assert.Equal("instagram_media_upload_not_found", foreignUpload.Code);
            var foreignLink = await Assert.ThrowsAsync<SocialProviderException>(() =>
                plane.ReadAsync(new MediaUploadLink(linkId), cancellationToken: ct));
            Assert.Equal("instagram_media_upload_not_found", foreignLink.Code);
        }
    }

    [Fact]
    public async Task ExternalSyncJobReadsRejectOtherTenantsAccountsAndCommandTypes()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await CreateConnectedAccountAsync(ct);
        var other = await CreateConnectedAccountAsync(ct);
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var executor = GetRequiredService<SocialCommandExecutor>();
        var plane = GetRequiredService<IInstagramOperatingPlane>();
        var jobId = Guid.NewGuid().ToString("N");
        using (currentTenant.Change(owner.TenantId))
        {
            await executor.ExecuteAsync(owner.TenantId, "external-sync", owner.AccountId, new SyncExternalPosts(),
                _ => new(jobId, "succeeded"), ct);
            await executor.ExecuteAsync(owner.TenantId, "preparation", owner.AccountId, new PrepareMedia("https://media.example/image.jpg"),
                _ => new("foreign-preparation", "succeeded"), ct);
            await executor.ExecuteAsync(owner.TenantId, "tracking-import", owner.AccountId, new CreatePostWindow(Url: "https://instagram.com/p/post"),
                _ => new("foreign-tracking-import", "awaiting_post_sync"), ct);
            await executor.ExecuteAsync(owner.TenantId, "tracking-window", owner.AccountId, new CreatePostWindow(Url: "https://instagram.com/p/other"),
                _ => new("tracking-window-not-job", "succeeded"), ct);
            var windowIsNotJob = await Assert.ThrowsAsync<SocialProviderException>(() =>
                plane.ReadAsync(new ExternalPostsSyncStatus("tracking-window-not-job"), cancellationToken: ct));
            Assert.Equal("instagram_external_sync_not_found", windowIsNotJob.Code);
        }
        using (currentTenant.Change(other.TenantId))
        {
            var foreignTenant = await Assert.ThrowsAsync<SocialProviderException>(() =>
                plane.ReadAsync(new ExternalPostsSyncStatus(jobId), cancellationToken: ct));
            Assert.Equal("instagram_external_sync_not_found", foreignTenant.Code);

            await executor.ExecuteAsync(other.TenantId, "older-account", owner.AccountId, new SyncExternalPosts(),
                _ => new("job-for-previous-account", "succeeded"), ct);
            await executor.ExecuteAsync(other.TenantId, "wrong-operation", other.AccountId, new RetryPost("post"),
                _ => new("publishing-job", "succeeded"), ct);
            foreach (var id in new[] { "job-for-previous-account", "publishing-job", "foreign-tracking-import" })
            {
                var foreignJob = await Assert.ThrowsAsync<SocialProviderException>(() =>
                    plane.ReadAsync(new ExternalPostsSyncStatus(id), cancellationToken: ct));
                Assert.Equal("instagram_external_sync_not_found", foreignJob.Code);
            }
            foreach (var id in new[] { jobId, "job-for-previous-account", "publishing-job", "foreign-preparation", "tracking-window-not-job" })
            {
                var invalidJob = await Assert.ThrowsAsync<SocialProviderException>(() =>
                    plane.ReadAsync(new Job(id), cancellationToken: ct));
                Assert.Equal("instagram_job_not_found", invalidJob.Code);
            }
            foreach (var id in new[] { "foreign-preparation", "publishing-job" })
            {
                var invalidPreparation = await Assert.ThrowsAsync<SocialProviderException>(() =>
                    plane.ReadAsync(new MediaPreparationStatus(id), cancellationToken: ct));
                Assert.Equal("instagram_media_preparation_not_found", invalidPreparation.Code);
            }
        }
    }

    [Fact]
    public async Task CommittedReceiptNotifiesAndDispatchesWithIngressCorrelation()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        var eventId = Guid.NewGuid().ToString();
        var correlationId = Guid.NewGuid().ToString();
        var body = BuildMessageEvent(eventId, account.AccountId, "hello");
        var correlation = GetRequiredService<ICorrelationIdProvider>();
        var observed = new List<(SocialMessageReceivedEto Message, string? Correlation)>();
        using var subscription = GetRequiredService<IDistributedEventBus>()
            .Subscribe<SocialMessageReceivedEto>(message =>
            {
                if (message.ProviderEventId == eventId)
                {
                    observed.Add((message, correlation.Get()));
                }
                return Task.CompletedTask;
            });

        await using var listener = new Npgsql.NpgsqlConnection(
            Environment.GetEnvironmentVariable("ConnectionStrings__Default"));
        await listener.OpenAsync(ct);
        await using var subscribe = listener.CreateCommand();
        subscribe.CommandText = "LISTEN vitreum_social_receipts";
        await subscribe.ExecuteNonQueryAsync(ct);

        var ingress = GetRequiredService<IZernioWebhookIngress>();
        using (correlation.Change(correlationId))
        {
            var result = await ingress.AcceptAsync(body, Sign(body), ct);
            Assert.Equal(SocialWebhookDisposition.Accepted, result.Disposition);
        }
        Assert.True(await listener.WaitAsync(TimeSpan.FromSeconds(5), ct));

        using var scope = ServiceProvider.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
        while (await processor.ProcessOneAsync(ct)) { }

        var (message, dispatchedCorrelation) = Assert.Single(observed);
        Assert.Equal(account.TenantId, message.TenantId);
        Assert.NotNull(message.AccountBindingId);
        Assert.Equal("ig-message-1", message.ProviderMessageId);
        Assert.Equal(correlationId, dispatchedCorrelation);
    }

    [Fact]
    public async Task CurrentEngagementAndLifecycleDeliveriesDispatchTypedEvents()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        var bus = GetRequiredService<IDistributedEventBus>();
        var comments = new List<SocialCommentReceivedEto>();
        var mentions = new List<SocialMentionReceivedEto>();
        var reactions = new List<SocialReactionReceivedEto>();
        var referrals = new List<SocialReferralReceivedEto>();
        var controls = new List<SocialConversationEventEto>();
        var accounts = new List<SocialAccountEventEto>();
        using var comment = Listen(comments);
        using var mention = Listen(mentions);
        using var reaction = Listen(reactions);
        using var referral = Listen(referrals);
        using var control = Listen(controls);
        using var lifecycle = Listen(accounts);

        const string at = "2026-12-13T10:00:00Z";
        var author = new { id = "actor-ig" };
        var conversation = new { id = "inbox-1", platformConversationId = "actor-ig", status = "active" };
        var ingress = GetRequiredService<IZernioWebhookIngress>();
        await Send("comment.received", new
        {
            comment = new { id = "comment-1", postId = (string?)null, platformPostId = "post-1",
                platform = "instagram", text = "comment", author, createdAt = at, isReply = false, parentCommentId = (string?)null },
            post = new { id = (string?)null, platformPostId = "post-1", content = (string?)null,
                imageUrl = (string?)null, permalink = (string?)null }
        });
        await Send("mention.received", new
        {
            mention = new { id = "mention-1", platform = "instagram", type = "caption",
                mediaId = "post-2", postId = (string?)null, commentId = (string?)null,
                content = "mention", permalink = (string?)null, authorUrn = (string?)null,
                authorName = (string?)null, authorUsername = "creator", authorPicture = (string?)null,
                organizationalEntity = "owned-instagram", publishedAt = at }
        });
        await Send("reaction.received", new
        {
            reaction = new { emoji = "♥", action = "removed", platformMessageId = "msg-1", sender = author, reactedAt = at },
            conversation
        });
        await Send("referral.received", new
        {
            referral = new { @ref = "campaign", source = "IGME-SOURCE-LINK" }, sender = author, conversation
        });
        await Send("conversation.control_changed", new
        {
            conversation = new { id = "actor-ig", platform = "instagram", platformConversationId = "actor-ig",
                participantId = "actor-ig", participantName = "Customer", status = "active" },
            control = new { owner = "other", previousOwner = "app" }, changedAt = at
        });

        await Send("account.connected", new { }, new
        {
            accountId = account.AccountId, profileId = "provider-profile",
            platform = "instagram", username = "owned", reconnected = true
        });

        using var contextScope = ServiceProvider.CreateScope();
        var processor = contextScope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
        while (await processor.ProcessOneAsync(ct)) { }

        var commentEvent = Assert.Single(comments);
        Assert.Equal(account.TenantId, commentEvent.Context.TenantId);
        Assert.Equal("actor-ig", commentEvent.ActorId);
        Assert.Equal("post-1", commentEvent.PlatformPostId);
        Assert.Null(Assert.Single(mentions).ActorId);
        Assert.True(Assert.Single(reactions).Removed);
        Assert.Equal("campaign", Assert.Single(referrals).Reference);
        Assert.Equal("other", Assert.Single(controls).ControlOwner);
        Assert.Equal(SocialAccountChange.Reconnected, Assert.Single(accounts).Change);

        IDisposable Listen<T>(List<T> events) where T : class =>
            bus.Subscribe<T>(item => { events.Add(item); return Task.CompletedTask; });

        async Task Send(string eventName, object data, object? providerAccount = null)
        {
            var json = JsonSerializer.SerializeToNode(data)!.AsObject();
            json["id"] = Guid.NewGuid().ToString();
            json["event"] = eventName;
            json["timestamp"] = at;
            json["account"] = JsonSerializer.SerializeToNode(providerAccount ?? new { id = account.AccountId, platform = "instagram", username = "owned" });
            var body = JsonSerializer.SerializeToUtf8Bytes(json);
            Assert.Equal(SocialWebhookDisposition.Accepted, (await ingress.AcceptAsync(body, Sign(body), ct)).Disposition);
        }
    }

    [Fact]
    public async Task InvalidPersistedShapeBecomesFailed()
    {
        var ct = TestContext.Current.CancellationToken; var account = await CreateConnectedAccountAsync(ct);
        var payload = JsonSerializer.SerializeToUtf8Bytes(new { id = Guid.NewGuid().ToString(), @event = "message.received", account = new { id = account.AccountId, platform = "instagram" }, unknownField = true });
        var receipt = await GetRequiredService<IZernioWebhookIngress>().AcceptAsync(payload,Sign(payload),ct);
        Assert.Equal(SocialWebhookDisposition.Accepted,receipt.Disposition);
        using var scope = ServiceProvider.CreateScope();
        while (await scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>().ProcessOneAsync(ct)) { }
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(account.TenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew:true,isTransactional:false);
        var db = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
        var item = await db.InboundEvents.AsNoTracking().SingleAsync(x => x.Id == receipt.Event!.IngressId,ct);
        Assert.Equal("failed",item.ProcessingState); Assert.Equal("provider_schema_drift",item.ProcessingErrorCode);
        Assert.Equal(payload, item.PayloadBody);
        await uow.CompleteAsync(ct);
    }

    [Fact]
    public async Task VoiceTranscriptAndQuotedMessageSurviveCanonicalDispatch()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        var eventId = Guid.NewGuid().ToString();
        var body = BuildMessageEvent(
            eventId,
            account.AccountId,
            string.Empty,
            metadata: new
            {
                transcript = "I would like the short haircut.",
                quotedMessage = new { platformMessageId = "provider-message-prior" }
            });
        var observed = new TaskCompletionSource<SocialMessageReceivedEto>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = GetRequiredService<IDistributedEventBus>()
            .Subscribe<SocialMessageReceivedEto>(message =>
            {
                if (message.ProviderEventId == eventId)
                {
                    observed.TrySetResult(message);
                }

                return Task.CompletedTask;
            });

        var ingress = GetRequiredService<IZernioWebhookIngress>();
        var result = await ingress.AcceptAsync(body, Sign(body), ct);
        Assert.Equal(SocialWebhookDisposition.Accepted, result.Disposition);
        using (var scope = ServiceProvider.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
            while (await processor.ProcessOneAsync(ct)) { }
        }

        var message = await observed.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal("I would like the short haircut.", message.Transcript);
        Assert.Equal("provider-message-prior", message.QuotedMessageId);
    }

    [Fact]
    public async Task ImageAttachmentPayloadWithUrlSurvivesCanonicalDispatch()
    {
        var ct = TestContext.Current.CancellationToken;
        var account = await CreateConnectedAccountAsync(ct);
        var eventId = Guid.NewGuid().ToString();
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            id = eventId,
            @event = "message.received",
            account = new { id = account.AccountId, platform = "instagram", username = "connected-account" },
            timestamp = "2026-12-24T01:34:00+00:00",
            conversation = new { id = "conv-image", platformConversationId = "customer-1", status = "active" },
            message = new
            {
                id = "provider-message-image",
                conversationId = "conv-image",
                platform = "instagram",
                platformMessageId = "ig-message-image",
                direction = "incoming",
                text = (string?)null,
                attachments = new[]
                {
                    new
                    {
                        type = "image",
                        url = "https://example.test/attachment",
                        payload = new { url = "https://example.test/attachment" }
                    }
                },
                isRead = false,
                sender = new { id = "customer-1" },
                sentAt = "2026-12-24T01:34:00+00:00"
            }
        });
        var observed = new TaskCompletionSource<SocialMessageReceivedEto>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = GetRequiredService<IDistributedEventBus>()
            .Subscribe<SocialMessageReceivedEto>(message =>
            {
                if (message.ProviderEventId == eventId)
                {
                    observed.TrySetResult(message);
                }

                return Task.CompletedTask;
            });

        var result = await GetRequiredService<IZernioWebhookIngress>().AcceptAsync(body, Sign(body), ct);
        Assert.Equal(SocialWebhookDisposition.Accepted, result.Disposition);
        using (var scope = ServiceProvider.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<SocialInboundProcessor>();
            while (await processor.ProcessOneAsync(ct)) { }
        }

        var message = await observed.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal("ig-message-image", message.ProviderMessageId);
        Assert.Null(message.Text);
    }

    private async Task<ConnectedAccount> CreateConnectedAccountAsync(CancellationToken cancellationToken)
    {
        var identity = GetRequiredService<VitreumIdentityService>();
        var connections = GetRequiredService<IInstagramConnectionService>();
        var fake = Assert.IsType<FakeInstagramProvider>(GetRequiredService<IInstagramProviderConnectionPort>());
        var principal = await identity.CreateUserAsync(cancellationToken);
        var profileId = $"profile-{Guid.NewGuid():N}";
        var accountId = $"account-{Guid.NewGuid():N}";
        var platformUserId = $"instagram-{Guid.NewGuid():N}";
        fake.ProfileIdToCreate = profileId;

        await connections.PrepareAsync(principal, cancellationToken);
        fake.Accounts[(profileId, accountId)] =
            new InstagramConnectedAccount(accountId, platformUserId, "connected", true);
        await connections.CompleteAsync(principal, profileId, accountId, cancellationToken);

        return new ConnectedAccount(principal.TenantId, accountId);
    }

    private static byte[] BuildMessageEvent(
        string eventId,
        string accountId,
        string text,
        string eventName = "message.received",
        object? metadata = null)
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            id = eventId,
            @event = eventName,
            account = new
            {
                id = accountId,
                accountId,
                platform = "instagram",
                username = "connected-account"
            },
            timestamp = "2026-11-20T18:00:00+00:00",
            conversation = new { id = "conv-1", platformConversationId = "sender-1", status = "active" },
            message = new
            {
                id = "provider-message-1",
                conversationId = "conv-1",
                platform = "instagram",
                platformMessageId = "ig-message-1",
                direction = "incoming",
                text,
                attachments = Array.Empty<string>(),
                isRead = false,
                sender = new { id = "sender-1" },
                sentAt = "2026-11-20T18:00:00+00:00"
            },
            metadata
        });
    }

    private static string Sign(ReadOnlySpan<byte> payload, string secret = Secret)
    {
        return Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload));
    }

    private static InstagramProviderResult MessagePage(
        string accountId,
        string conversationId,
        params InstagramProviderMessageOutput[] messages) =>
        new(
            "listConversationMessages",
            new InstagramProviderListConversationMessagesResponse
            {
                Data = [.. messages],
                Pagination = new() { HasMore = false, NextCursor = null },
                SortApplied = InstagramProviderListConversationMessagesResponseSortAppliedValue.SentAsc
            });

    private static InstagramProviderMessageOutput OutgoingMessage(
        string id,
        string accountId,
        string conversationId,
        string text) => new()
    {
        Id = id,
        AccountId = accountId,
        ConversationId = conversationId,
        Platform = "instagram",
        Direction = InstagramProviderMessageOutputDirectionValue.Outgoing,
        Message = text,
        SentVia = InstagramProviderMessageOutputSentViaValue.Api,
        CreatedAt = "2026-12-27T10:00:00Z"
    };

    private static InstagramProviderResult CommentPage(
        string postId,
        params InstagramProviderComment[] comments) =>
        new(
            "listPostComments",
            new InstagramProviderListPostCommentsResponse
            {
                Data = [.. comments],
                Pagination = new() { HasMore = false, NextCursor = null },
                Meta = new() { Platform = "instagram", PostId = postId }
            });

    private static InstagramProviderComment CommentNode(
        string accountId,
        string postId,
        string leafId,
        string text,
        bool owner,
        params InstagramProviderComment[] replies) => new()
    {
        Id = $"{accountId}:{postId}:{leafId}",
        PlatformCommentId = leafId,
        Platform = "instagram",
        Message = text,
        CreatedTime = "2026-12-27T10:00:00Z",
        FromValue = new InstagramProviderCommentFromValue
        {
            Id = owner ? accountId : "customer-comment-author",
            IsOwner = owner
        },
        Replies = replies.Length == 0 ? null : [.. replies],
        RepliesHasMore = false
    };

    private sealed record ConnectedAccount(Guid TenantId, string AccountId);
}
