using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Xunit;

namespace Vitreum.AI.Tests;

[DependsOn(typeof(VitreumAiModule), typeof(AbpAutofacModule))]
public sealed class AiTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings__Default is required for AI integration tests.");
        }

        Configure<AbpDbConnectionOptions>(options =>
        {
            options.ConnectionStrings.Default = connectionString;
        });
    }
}

public sealed class AiMeteringTests : AbpIntegratedTest<AiTestModule>
{
    private static readonly float[] TestEmbeddingVector = [1f, 2f];
    private static readonly Embedding<float>[] TestEmbeddings = [new Embedding<float>(TestEmbeddingVector.AsMemory())];
    private static readonly string[] SameEmbeddingInput = ["same embedding"];

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public void VstV1IsDeterministicAndCanonicalizesExactText()
    {
        var meter = new VstV1Meter();
        var decomposed = "Cafe\u0301\r\nline";
        var canonical = "Caf\u00e9\nline";

        var first = meter.CountText(decomposed);
        var second = meter.CountText(canonical);

        Assert.True(first > 0);
        Assert.Equal(first, second);
        Assert.Equal(VstV1Meter.Version, "VST-v1");
    }

    [Fact]
    public async Task ChatWritesDurablePendingBeforeProviderAndCapturesProviderUsage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.chat.pending.{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var accessor = GetRequiredService<VitreumAiExecutionContextAccessor>();
        var recorder = GetRequiredService<AiUsageRecorder>();
        var meter = GetRequiredService<VstV1Meter>();
        var trace = GetRequiredService<AiCacheTraceAccessor>();

        using var provider = new CallbackChatClient(async (_, _, ct) =>
        {
            var pending = await GetSingleLedgerAsync(flow, ct);
            Assert.Equal(AiLedgerStatus.Pending, pending.Status);
            Assert.Null(pending.ProviderInvoked);
            return ChatResponseWithUsage();
        });
        using var metered = new MeteredChatClient(provider, accessor, trace, meter, recorder);
        using var execution = accessor.Begin(VitreumAiExecutionContext.User(
            tenantId, userId, flow, AiLogicalModels.ChatPrimary, cachePolicy: AiCachePolicy.None));

        await metered.GetResponseAsync(
            new[] { new ChatMessage(ChatRole.User, "hello") },
            cancellationToken: cancellationToken);

        var ledger = await GetSingleLedgerAsync(flow, cancellationToken);
        Assert.Equal(AiLedgerStatus.Succeeded, ledger.Status);
        Assert.Equal(AiExecutionSource.Provider, ledger.ExecutionSource);
        Assert.True(ledger.ProviderInvoked == true);
        Assert.Equal("cloudflare-workers-ai", ledger.Provider);
        Assert.Equal("provider-chat", ledger.ProviderModel);
        Assert.Equal("request-1", ledger.ProviderRequestId);
        Assert.Equal(11L, ledger.ProviderInputTokens);
        Assert.Equal(7L, ledger.ProviderOutputTokens);
        Assert.Equal(18L, ledger.ProviderTotalTokens);
        Assert.Equal(3L, ledger.ProviderCachedInputTokens);
        Assert.True(ledger.VstInputUnits > 0);
        Assert.True(ledger.VstOutputUnits > 0);
        Assert.Null(ledger.ProviderCost);
    }

    [Fact]
    public async Task ChatWithoutProviderUsageLeavesProviderEvidenceUnavailable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.chat.no-provider-usage.{Guid.NewGuid():N}";
        var accessor = GetRequiredService<VitreumAiExecutionContextAccessor>();
        var recorder = GetRequiredService<AiUsageRecorder>();
        var meter = GetRequiredService<VstV1Meter>();
        var trace = GetRequiredService<AiCacheTraceAccessor>();

        using var provider = new CallbackChatClient((_, _, _) => Task.FromResult(
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok"))
            {
                ModelId = "provider-chat",
                ResponseId = "request-no-usage"
            }));
        using var metered = new MeteredChatClient(provider, accessor, trace, meter, recorder);
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(), flow, AiLogicalModels.ChatPrimary));

        await metered.GetResponseAsync(
            new[] { new ChatMessage(ChatRole.User, "hello") },
            cancellationToken: cancellationToken);

        var ledger = await GetSingleLedgerAsync(flow, cancellationToken);
        Assert.True(ledger.ProviderInvoked == true);
        Assert.Equal("cloudflare-workers-ai", ledger.Provider);
        Assert.Null(ledger.ProviderInputTokens);
        Assert.Null(ledger.ProviderOutputTokens);
        Assert.Null(ledger.ProviderTotalTokens);
        Assert.Null(ledger.ProviderCost);
    }

    [Fact]
    public async Task ExactChatCacheHitsAndNonePolicyBypassesCache()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var exactFlow = $"test.chat.cache.exact.{Guid.NewGuid():N}";
        var bypassFlow = $"test.chat.cache.none.{Guid.NewGuid():N}";
        var accessor = GetRequiredService<VitreumAiExecutionContextAccessor>();
        var recorder = GetRequiredService<AiUsageRecorder>();
        var meter = GetRequiredService<VstV1Meter>();
        var trace = GetRequiredService<AiCacheTraceAccessor>();
        var cache = new DictionaryDistributedCache();
        var providerCalls = 0;

        using var provider = new CallbackChatClient((_, _, _) =>
        {
            Interlocked.Increment(ref providerCalls);
            return Task.FromResult(ChatResponseWithUsage());
        });
        using var cached = new VitreumDistributedCachingChatClient(provider, cache, accessor, trace);
        using var metered = new MeteredChatClient(cached, accessor, trace, meter, recorder);
        var messages = new[] { new ChatMessage(ChatRole.User, "cache me") };
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        using (accessor.Begin(VitreumAiExecutionContext.User(
                   tenantId, userId, exactFlow, AiLogicalModels.ChatPrimary, cachePolicy: AiCachePolicy.Exact)))
        {
            await metered.GetResponseAsync(messages, cancellationToken: cancellationToken);
        }

        using (accessor.Begin(VitreumAiExecutionContext.User(
                   tenantId, userId, exactFlow, AiLogicalModels.ChatPrimary, cachePolicy: AiCachePolicy.Exact)))
        {
            await metered.GetResponseAsync(messages, cancellationToken: cancellationToken);
        }

        Assert.Equal(1, providerCalls);
        var exactLedgers = await GetLedgersAsync(exactFlow, cancellationToken);
        Assert.Equal(2, exactLedgers.Count);
        Assert.Contains(exactLedgers, item => item.ExecutionSource == AiExecutionSource.Provider && item.ProviderInvoked == true && item.CacheMissCount > 0);
        Assert.Contains(exactLedgers, item => item.ExecutionSource == AiExecutionSource.VitreumCache && item.ProviderInvoked == false && item.CacheHitCount > 0);

        using (accessor.Begin(VitreumAiExecutionContext.User(
                   tenantId, userId, bypassFlow, AiLogicalModels.ChatPrimary, cachePolicy: AiCachePolicy.None)))
        {
            await metered.GetResponseAsync(messages, cancellationToken: cancellationToken);
        }

        Assert.Equal(2, providerCalls);
        var bypass = await GetSingleLedgerAsync(bypassFlow, cancellationToken);
        Assert.True(bypass.ProviderInvoked == true);
        Assert.Equal(0, bypass.CacheHitCount);
        Assert.Equal(0, bypass.CacheMissCount);
    }

    [Fact]
    public async Task EmbeddingExactCacheUsesTheSameCentralLedger()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.embedding.cache.{Guid.NewGuid():N}";
        var accessor = GetRequiredService<VitreumAiExecutionContextAccessor>();
        var recorder = GetRequiredService<AiUsageRecorder>();
        var meter = GetRequiredService<VstV1Meter>();
        var trace = GetRequiredService<AiCacheTraceAccessor>();
        var cache = new DictionaryDistributedCache();
        var providerCalls = 0;

        using var provider = new CallbackEmbeddingGenerator((_, _, _) =>
        {
            Interlocked.Increment(ref providerCalls);
            return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
                TestEmbeddings)
            {
                Usage = new UsageDetails { InputTokenCount = 4, TotalTokenCount = 4 }
            });
        });
        using var cached = new VitreumDistributedCachingEmbeddingGenerator(provider, cache, trace, "provider-embedding");
        using var metered = new MeteredEmbeddingGenerator(cached, "provider-embedding", accessor, trace, meter, recorder);
        var tenantId = Guid.NewGuid();

        using (accessor.Begin(VitreumAiExecutionContext.System(
                   tenantId, flow, AiLogicalModels.EmbeddingPrimary, cachePolicy: AiCachePolicy.Exact)))
        {
            await metered.GenerateAsync(SameEmbeddingInput, cancellationToken: cancellationToken);
            await metered.GenerateAsync(SameEmbeddingInput, cancellationToken: cancellationToken);
        }

        Assert.Equal(1, providerCalls);
        var ledgers = await GetLedgersAsync(flow, cancellationToken);
        Assert.Equal(2, ledgers.Count);
        Assert.Contains(ledgers, item => item.ExecutionSource == AiExecutionSource.Provider && item.ProviderInputTokens == 4);
        Assert.Contains(ledgers, item => item.ExecutionSource == AiExecutionSource.VitreumCache && item.ProviderInvoked == false && item.ProviderInputTokens == null);
    }

    [Fact]
    public async Task TranscriptionUsesExactDurationAndPersistsPendingBeforeHttpDispatch()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.transcription.pending.{Guid.NewGuid():N}";
        var accessor = GetRequiredService<VitreumAiExecutionContextAccessor>();
        var recorder = GetRequiredService<AiUsageRecorder>();
        var meter = GetRequiredService<VstV1Meter>();
        var options = new AiRuntimeOptions(
            AiRuntimeOptions.RequiredProvider,
            "account",
            "token",
            "chat-model",
            "embedding-model",
            2,
            "transcription-model");
        string? requestBody = null;
        string? requestContentType = null;
        using var httpClient = new HttpClient(new CallbackHttpHandler(async (request, ct) =>
        {
            var pending = await GetSingleLedgerAsync(flow, ct);
            Assert.Equal(AiLedgerStatus.Pending, pending.Status);
            Assert.Equal(1235L, pending.AudioInputMilliseconds);
            requestContentType = request.Content?.Headers.ContentType?.MediaType;
            requestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"result\":{\"text\":\"hello transcript\"}}", Encoding.UTF8, "application/json")
            };
        }));
        var service = new CloudflareWorkersTranscriptionService(options, accessor, meter, recorder, httpClient);

        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(), flow, AiLogicalModels.TranscriptionPrimary));
        var transcript = await service.TranscribeAsync(
            new AiTranscriptionRequest(new byte[] { 1, 2, 3 }, "audio/webm", TimeSpan.FromMilliseconds(1234.5)),
            cancellationToken);

        Assert.Equal("hello transcript", transcript);
        Assert.Equal("application/json", requestContentType);
        Assert.NotNull(requestBody);
        using (var requestDocument = JsonDocument.Parse(requestBody))
        {
            Assert.Equal(
                Convert.ToBase64String(new byte[] { 1, 2, 3 }),
                requestDocument.RootElement.GetProperty("audio").GetString());
        }
        var ledger = await GetSingleLedgerAsync(flow, cancellationToken);
        Assert.Equal(AiLedgerStatus.Succeeded, ledger.Status);
        Assert.Equal(AiExecutionSource.Provider, ledger.ExecutionSource);
        Assert.True(ledger.ProviderInvoked == true);
        Assert.Equal(1235L, ledger.AudioInputMilliseconds);
        Assert.Equal("cloudflare-workers-ai", ledger.Provider);
        Assert.Equal("transcription-model", ledger.ProviderModel);
        Assert.True(ledger.VstOutputUnits > 0);
        Assert.Null(ledger.ProviderInputTokens);
        Assert.Null(ledger.ProviderCost);
    }

    [Fact]
    public async Task FinalizationFailureLeavesInvocationPendingReconciliation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        var context = VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            $"test.reconciliation.{Guid.NewGuid():N}",
            AiLogicalModels.ChatPrimary);
        var invocationId = await recorder.BeginAsync(context, AiModality.Chat, 5, null, cancellationToken);
        store.FailNextUpdate = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => recorder.CompleteAsync(
            invocationId,
            AiExecutionSource.Provider,
            true,
            3,
            new AiProviderUsageEvidence("cloudflare-workers-ai", "model", "req", 2, 1, 3, null, null, null, null),
            AiCacheObservation.None,
            cancellationToken));

        var ledger = store.Ledgers[invocationId];
        Assert.Equal(AiLedgerStatus.PendingReconciliation, ledger.Status);
        Assert.Equal("finalize_failed", ledger.FailureCode);
        Assert.Null(ledger.CompletedAt);
    }

    [Fact]
    public async Task OwnerTenantAndUserAggregatesStayDistinctAndPreserveUnavailableEvidence()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var recorder = GetRequiredService<AiUsageRecorder>();
        var reads = GetRequiredService<AiUsageReadService>();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var from = DateTimeOffset.UtcNow.AddMinutes(-5);
        var to = DateTimeOffset.UtcNow.AddMinutes(5);
        var ownerBefore = await reads.GetOwnerTotalsAsync(from, to, cancellationToken);

        var userContext = VitreumAiExecutionContext.User(
            tenantId, userId, $"test.aggregate.user.{Guid.NewGuid():N}", AiLogicalModels.ChatPrimary);
        var userInvocation = await recorder.BeginAsync(userContext, AiModality.Chat, 10, null, cancellationToken);
        await recorder.CompleteAsync(
            userInvocation,
            AiExecutionSource.Provider,
            true,
            5,
            new AiProviderUsageEvidence("cloudflare-workers-ai", "model", "req", 2, 3, 5, 1, null, null, null),
            new AiCacheObservation(0, 1, "hash"),
            cancellationToken);

        var systemContext = VitreumAiExecutionContext.System(
            tenantId, $"test.aggregate.system.{Guid.NewGuid():N}", AiLogicalModels.EmbeddingPrimary);
        var systemInvocation = await recorder.BeginAsync(systemContext, AiModality.Embedding, 7, null, cancellationToken);
        await recorder.CompleteAsync(
            systemInvocation,
            AiExecutionSource.VitreumCache,
            false,
            null,
            null,
            new AiCacheObservation(1, 0, "hash2"),
            cancellationToken);

        var ownerAfter = await reads.GetOwnerTotalsAsync(from, to, cancellationToken);
        var tenant = await reads.GetTenantTotalsAsync(tenantId, from, to, cancellationToken);
        var user = await reads.GetUserTotalsAsync(tenantId, userId, from, to, cancellationToken);

        Assert.Equal(ownerBefore.InvocationCount + 2L, ownerAfter.InvocationCount);
        Assert.Equal(2L, tenant.InvocationCount);
        Assert.Equal(1L, tenant.ProviderInvocationCount);
        Assert.Equal(1L, tenant.VitreumCacheInvocationCount);
        Assert.Equal(22L, tenant.VstTotalUnits);
        Assert.Equal(1L, tenant.CacheHitCount);
        Assert.Equal(1L, tenant.CacheMissCount);
        Assert.Equal(5L, tenant.ProviderTotalTokens);
        Assert.Equal(1L, tenant.ProviderCachedInputTokens);
        Assert.Null(tenant.ProviderCost);

        Assert.Equal(1L, user.InvocationCount);
        Assert.Equal(1L, user.ProviderInvocationCount);
        Assert.Equal(15L, user.VstTotalUnits);
        Assert.Equal(5L, user.ProviderTotalTokens);
    }

    [Fact]
    public async Task OwnerSnapshotExposesUsageDimensionsAndPendingReconciliationEvidence()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var recorder = GetRequiredService<AiUsageRecorder>();
        var reads = GetRequiredService<AiUsageReadService>();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var flow = $"test.owner.dimension.{Guid.NewGuid():N}";
        var reconciliationFlow = $"test.owner.reconciliation.{Guid.NewGuid():N}";
        var from = DateTimeOffset.UtcNow.AddMinutes(-5);
        var to = DateTimeOffset.UtcNow.AddMinutes(5);

        var context = VitreumAiExecutionContext.User(tenantId, userId, flow, AiLogicalModels.ChatPrimary);
        var invocationId = await recorder.BeginAsync(context, AiModality.Chat, 12, null, cancellationToken);
        await recorder.CompleteAsync(
            invocationId,
            AiExecutionSource.Provider,
            true,
            4,
            new AiProviderUsageEvidence("cloudflare-workers-ai", "provider-chat", "req-owner", 6, 2, 8, 1, null, null, null),
            new AiCacheObservation(0, 1, "owner-hash"),
            cancellationToken);

        var reconciliationId = Guid.NewGuid();
        await using (var scope = GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
            var reconciliation = new AiUsageLedger(
                reconciliationId,
                VitreumAiExecutionContext.System(tenantId, reconciliationFlow, AiLogicalModels.ChatPrimary),
                AiModality.Chat,
                3,
                null,
                DateTimeOffset.UtcNow);
            reconciliation.MarkPendingReconciliation("finalize_failed");
            db.UsageLedger.Add(reconciliation);
            await db.SaveChangesAsync(cancellationToken);
        }

        var snapshot = await reads.GetOwnerSnapshotAsync(from, to, 500, cancellationToken);
        var dimension = Assert.Single(snapshot.Dimensions, item => item.Flow == flow);
        Assert.Equal(tenantId, dimension.TenantId);
        Assert.Equal(userId, dimension.VitreumUserId);
        Assert.Equal(16L, dimension.Totals.VstTotalUnits);
        Assert.Equal(8L, dimension.Totals.ProviderTotalTokens);
        Assert.Equal(1L, dimension.Totals.CacheMissCount);

        var attention = Assert.Single(snapshot.Attention, item => item.InvocationId == reconciliationId);
        Assert.Equal(AiLedgerStatus.PendingReconciliation, attention.Status);
        Assert.Equal(reconciliationFlow, attention.Flow);
        Assert.Equal("finalize_failed", attention.FailureCode);
    }

    [Fact]
    public async Task AiUsageLedgerMigrationIsApplied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        var migrations = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        Assert.Contains("20261213190000_AddAiUsageLedger", migrations);
    }

    private async Task<AiUsageLedger> GetSingleLedgerAsync(string flow, CancellationToken cancellationToken)
    {
        await using var scope = GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        return await db.UsageLedger.AsNoTracking().SingleAsync(item => item.Flow == flow, cancellationToken);
    }

    private async Task<List<AiUsageLedger>> GetLedgersAsync(string flow, CancellationToken cancellationToken)
    {
        await using var scope = GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        return await db.UsageLedger.AsNoTracking().Where(item => item.Flow == flow).ToListAsync(cancellationToken);
    }

    private static ChatResponse ChatResponseWithUsage() =>
        new(new ChatMessage(ChatRole.Assistant, "ok"))
        {
            ModelId = "provider-chat",
            ResponseId = "request-1",
            Usage = new UsageDetails
            {
                InputTokenCount = 11,
                OutputTokenCount = 7,
                TotalTokenCount = 18,
                CachedInputTokenCount = 3
            }
        };

    private sealed class CallbackChatClient(
        Func<IEnumerable<ChatMessage>, ChatOptions?, CancellationToken, Task<ChatResponse>> callback) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            callback(messages, options, cancellationToken);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;
        public void Dispose() { }
    }

    private sealed class CallbackEmbeddingGenerator(
        Func<IEnumerable<string>, EmbeddingGenerationOptions?, CancellationToken, Task<GeneratedEmbeddings<Embedding<float>>>> callback)
        : IEmbeddingGenerator<string, Embedding<float>>
    {
        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values,
            EmbeddingGenerationOptions? options = null,
            CancellationToken cancellationToken = default) => callback(values, options, cancellationToken);

        public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;
        public void Dispose() { }
    }

    private sealed class DictionaryDistributedCache : IDistributedCache
    {
        private readonly ConcurrentDictionary<string, byte[]> _values = new(StringComparer.Ordinal);

        public byte[]? Get(string key) => _values.TryGetValue(key, out var value) ? value.ToArray() : null;
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));
        public void Refresh(string key) { }
        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;
        public void Remove(string key) => _values.TryRemove(key, out _);
        public Task RemoveAsync(string key, CancellationToken token = default) { Remove(key); return Task.CompletedTask; }
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => _values[key] = value.ToArray();
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) { Set(key, value, options); return Task.CompletedTask; }
    }

    private sealed class CallbackHttpHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            callback(request, cancellationToken);
    }

    private sealed class RecordingLedgerStore : IAiUsageLedgerStore
    {
        public Dictionary<Guid, AiUsageLedger> Ledgers { get; } = [];
        public bool FailNextUpdate { get; set; }

        public Task<Guid> BeginAsync(
            VitreumAiExecutionContext context,
            AiModality modality,
            long? vstInputUnits,
            long? audioInputMilliseconds,
            CancellationToken cancellationToken)
        {
            context.Validate();
            var id = Guid.NewGuid();
            Ledgers[id] = new AiUsageLedger(id, context, modality, vstInputUnits, audioInputMilliseconds, DateTimeOffset.UtcNow);
            return Task.FromResult(id);
        }

        public Task UpdateAsync(Guid invocationId, Action<AiUsageLedger> update, CancellationToken cancellationToken)
        {
            if (FailNextUpdate)
            {
                FailNextUpdate = false;
                throw new InvalidOperationException("simulated-ledger-finalization-failure");
            }

            update(Ledgers[invocationId]);
            return Task.CompletedTask;
        }
    }
}
