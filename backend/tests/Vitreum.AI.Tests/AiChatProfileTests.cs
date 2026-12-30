using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenAI;
using System.ClientModel;
using Xunit;

namespace Vitreum.AI.Tests;

public sealed class AiChatProfileTests
{
    private static readonly float[] DiagnosticVector = [1f, 2f];

    [Fact]
    public void ConfigurationRetainsRequestPinsAndCloudflareAfterTheFreeTail()
    {
        var values = new Dictionary<string, string?>
        {
            ["AI:Provider"] = AiRuntimeOptions.OpenRouterProvider,
            ["AI:OpenRouter:ApiKey"] = "test-only",
            ["AI:Cloudflare:AccountId"] = "account",
            ["AI:Cloudflare:ApiToken"] = "test-only",
            ["AI:Models:Chat"] = "deepseek/deepseek-v4.1-flash-20261214",
            ["AI:EmbeddingProvider"] = AiRuntimeOptions.OpenRouterProvider,
            ["AI:Models:Embedding"] = "baai/bge-m3",
            ["AI:Models:EmbeddingDimensions"] = "1024",
            ["AI:Models:Transcription"] = "@cf/openai/whisper-large-v3-turbo",
            ["AI:ChatProfiles:cloudflare:Provider"] = AiRuntimeOptions.CloudflareProvider,
            ["AI:ChatProfiles:cloudflare:Model"] = "@cf/qwen/qwen3.8-27b"
        };
        var defaults = AiRuntimeOptions.From(BuildConfiguration(values));
        Assert.Equal("deepseek-flex", defaults.ChatCandidates[0].Name);
        Assert.Equal("deepseek-standard", defaults.ChatCandidates[1].Name);
        Assert.All(defaults.ChatCandidates.Skip(2).SkipLast(1), candidate => Assert.EndsWith(":free", candidate.Model));
        Assert.Equal(AiRuntimeOptions.CloudflareProvider, defaults.ChatCandidates[^1].Provider);
        values["AI:ChatCandidates:0:Provider"] = AiRuntimeOptions.OpenRouterProvider;
        values["AI:ChatCandidates:0:Model"] = defaults.ChatModel;
        values["AI:ChatCandidates:0:ServiceTier"] = "flex";
        values["AI:ChatCandidates:0:ProviderEndpoints:0"] = "fireworks/flex";
        var explicitCandidates = AiRuntimeOptions.From(BuildConfiguration(values));
        Assert.Equal("flex", explicitCandidates.ChatCandidates[0].ServiceTier);
        Assert.Equal("fireworks/flex", Assert.Single(explicitCandidates.ChatCandidates[0].ProviderEndpoints));
        values["AI:Provider"] = "unsupported";
        Assert.Throws<InvalidOperationException>(() => AiRuntimeOptions.From(BuildConfiguration(values)));
    }

    [Fact]
    public void ConfigurationBuildsDefaultProfileAndValidatedRoutes()
    {
        var options = AiRuntimeOptions.From(BuildConfiguration(new Dictionary<string, string?>
        {
            ["AI:Provider"] = AiRuntimeOptions.CloudflareProvider,
            ["AI:Cloudflare:AccountId"] = "account",
            ["AI:Cloudflare:ApiToken"] = "token",
            ["AI:Models:Chat"] = "chat-default",
            ["AI:Models:Embedding"] = "embedding-default",
            ["AI:Models:EmbeddingDimensions"] = "1024",
            ["AI:Models:Transcription"] = "speech-default",
            ["AI:ChatProfiles:default:Input:Text"] = "true",
            ["AI:ChatProfiles:default:Input:Images"] = "true",
            ["AI:ChatProfiles:default:Output:StructuredJson"] = "true",
            ["AI:ChatProfiles:default:ContextWindowTokens"] = "262144",
            ["AI:ChatProfiles:strong:Model"] = "chat-strong",
            ["AI:ChatProfiles:strong:Input:Text"] = "true",
            ["AI:ChatProfiles:strong:Input:Images"] = "true",
            ["AI:ChatProfiles:strong:Output:StructuredJson"] = "true",
            ["AI:ChatRoutes:ownerDecision"] = "default",
            ["AI:ChatRoutes:ownerDecision.image"] = "strong"
        }));

        var defaultProfile = Assert.Single(options.ChatProfiles.Values, item => item.Name == "default");
        Assert.Equal("chat-default", defaultProfile.Model);
        Assert.True(defaultProfile.Input.Text);
        Assert.True(defaultProfile.Input.Images);
        Assert.Null(defaultProfile.Input.MaxImages);
        Assert.True(defaultProfile.Output.StructuredJson);
        Assert.Equal(262144L, defaultProfile.ContextWindowTokens);
        Assert.Equal("strong", options.ChatRoutes["ownerDecision.image"]);
    }

    [Fact]
    public void DefaultProfileCannotDisagreeWithConfiguredChatModel()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AiRuntimeOptions.From(
            BuildConfiguration(new Dictionary<string, string?>
            {
                ["AI:Provider"] = AiRuntimeOptions.CloudflareProvider,
                ["AI:Cloudflare:AccountId"] = "account",
                ["AI:Cloudflare:ApiToken"] = "token",
                ["AI:Models:Chat"] = "chat-default",
                ["AI:Models:Embedding"] = "embedding-default",
                ["AI:Models:EmbeddingDimensions"] = "1024",
                ["AI:Models:Transcription"] = "speech-default",
                ["AI:ChatProfiles:default:Model"] = "chat-other"
            })));

        Assert.Contains("AI:ChatProfiles:default:Model", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ProfileParsesConfiguredReasoningEffort()
    {
        var options = AiRuntimeOptions.From(BuildConfiguration(new Dictionary<string, string?>
        {
            ["AI:Provider"] = AiRuntimeOptions.CloudflareProvider,
            ["AI:Cloudflare:AccountId"] = "account",
            ["AI:Cloudflare:ApiToken"] = "token",
            ["AI:Models:Chat"] = "chat-default",
            ["AI:Models:Embedding"] = "embedding-default",
            ["AI:Models:EmbeddingDimensions"] = "1024",
            ["AI:Models:Transcription"] = "speech-default",
            ["AI:ChatProfiles:default:ReasoningEffort"] = "none"
        }));

        Assert.Equal(ReasoningEffort.None, options.ChatProfiles["default"].ReasoningEffort);
    }

    [Fact]
    public void RouteToUnknownProfileFailsConfiguration()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AiRuntimeOptions.From(
            BuildConfiguration(new Dictionary<string, string?>
            {
                ["AI:Provider"] = AiRuntimeOptions.CloudflareProvider,
                ["AI:Cloudflare:AccountId"] = "account",
                ["AI:Cloudflare:ApiToken"] = "token",
                ["AI:Models:Chat"] = "chat-default",
                ["AI:Models:Embedding"] = "embedding-default",
                ["AI:Models:EmbeddingDimensions"] = "1024",
                ["AI:Models:Transcription"] = "speech-default",
                ["AI:ChatRoutes:dmDraft"] = "missing"
            })));

        Assert.Contains("unknown chat profile", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FactoryResolvesImageRouteThenBaseRouteThenDefault()
    {
        var options = CreateOptions();
        var factory = CreateFactory(options);

        Assert.Equal(
            "vision",
            factory.Resolve(AiChatActions.KnowledgeRead, new AiChatRequirements(ImageCount: 1)).Profile.Name);
        Assert.Equal(
            "owner",
            factory.Resolve(AiChatActions.KnowledgeRead).Profile.Name);
        Assert.Equal(
            "default",
            factory.Resolve("unmappedAction").Profile.Name);
    }

    [Fact]
    public void FactoryRejectsMissingImageStructuredAndConfiguredAllowanceCapabilities()
    {
        var options = CreateOptions();
        var factory = CreateFactory(options);

        var imageFailure = Assert.Throws<AiChatCapabilityException>(() =>
            factory.Resolve(AiChatActions.ActionNeed, new AiChatRequirements(ImageCount: 1)));
        Assert.Contains("image input", imageFailure.Message, StringComparison.Ordinal);

        var structuredFailure = Assert.Throws<AiChatCapabilityException>(() =>
            factory.Resolve(AiChatActions.ActionNeed, new AiChatRequirements(RequiresStructuredJson: true)));
        Assert.Contains("structured JSON", structuredFailure.Message, StringComparison.Ordinal);

        var allowanceFailure = Assert.Throws<AiChatCapabilityException>(() =>
            factory.Resolve(AiChatActions.KnowledgeUpdate, new AiChatRequirements(ImageCount: 3)));
        Assert.Contains("at most 2 images", allowanceFailure.Message, StringComparison.Ordinal);

        var contextFailure = Assert.Throws<AiInputCapacityException>(() =>
            factory.Resolve(AiChatActions.KnowledgeUpdate, new AiChatRequirements(InputTokens: 262144)));
        Assert.Contains("context window", contextFailure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MeteredChatFallsBackToConfiguredProviderModelWhenResponseOmitsIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.chat.configured-model.{Guid.NewGuid():N}";
        var accessor = new VitreumAiExecutionContextAccessor();
        var trace = new AiCacheTraceAccessor();
        var meter = new VstV1Meter();
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        using var provider = new CallbackChatClient((_, _, _) => Task.FromResult(
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok"))
            {
                ResponseId = "request-shaped"
            }));
        using var metered = new MeteredChatClient(
            provider,
            accessor,
            meter,
            recorder,
            AiRuntimeOptions.CloudflareProvider,
            "configured-model");
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            flow,
            AiLogicalModels.ChatPrimary));

        await metered.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "hello")],
            cancellationToken: cancellationToken);

        var ledger = Assert.Single(store.Ledgers.Values);
        Assert.Equal("cloudflare-workers-ai", ledger.Provider);
        Assert.Equal("configured-model", ledger.ProviderModel);
    }

    [Fact]
    public async Task OpenRouterMeteredChatUsesNativeUsageWithoutRecovery()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.chat.openrouter-native-usage.{Guid.NewGuid():N}";
        var accessor = new VitreumAiExecutionContextAccessor();
        var meter = new VstV1Meter();
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        var generation = new RecordingGenerationUsageClient(99);
        using var provider = new CallbackChatClient((_, _, _) => Task.FromResult(
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok"))
            {
                ResponseId = "gen-native",
                ModelId = "nvidia/nemotron-3.5-super-vl:free",
                Usage = new UsageDetails
                {
                    InputTokenCount = 11,
                    OutputTokenCount = 4,
                    TotalTokenCount = 15
                }
            }));
        using var metered = new MeteredChatClient(
            provider,
            accessor,
            meter,
            recorder,
            AiRuntimeOptions.OpenRouterProvider,
            "nvidia/nemotron-3.5-super-vl:free",
            generation);
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            flow,
            AiLogicalModels.ChatPrimary));

        var response = await metered.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "hello")],
            cancellationToken: cancellationToken);

        Assert.Empty(generation.ResponseIds);
        Assert.Equal(11L, response.Usage?.InputTokenCount);
        var ledger = Assert.Single(store.Ledgers.Values);
        Assert.Equal(AiRuntimeOptions.OpenRouterProvider, ledger.Provider);
        Assert.Equal("nvidia/nemotron-3.5-super-vl:free", ledger.ProviderModel);
        Assert.Equal("gen-native", ledger.ProviderRequestId);
        Assert.Equal(11L, ledger.ProviderInputTokens);
    }

    [Fact]
    public async Task OpenRouterMeteredChatRecoversMissingUsageOnceByResponseId()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.chat.openrouter-usage-recovery.{Guid.NewGuid():N}";
        var accessor = new VitreumAiExecutionContextAccessor();
        var meter = new VstV1Meter();
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        var generation = new RecordingGenerationUsageClient(42);
        using var provider = new CallbackChatClient((_, _, _) => Task.FromResult(
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok"))
            {
                ResponseId = "gen-recover",
                ModelId = "nvidia/nemotron-3.5-super-vl:free"
            }));
        using var metered = new MeteredChatClient(
            provider,
            accessor,
            meter,
            recorder,
            AiRuntimeOptions.OpenRouterProvider,
            "nvidia/nemotron-3.5-super-vl:free",
            generation);
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            flow,
            AiLogicalModels.ChatPrimary));

        var response = await metered.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "hello")],
            cancellationToken: cancellationToken);

        Assert.Equal("gen-recover", Assert.Single(generation.ResponseIds));
        Assert.Equal(42L, response.Usage?.InputTokenCount);
        var ledger = Assert.Single(store.Ledgers.Values);
        Assert.Equal(AiRuntimeOptions.OpenRouterProvider, ledger.Provider);
        Assert.Equal("gen-recover", ledger.ProviderRequestId);
        Assert.Equal(42L, ledger.ProviderInputTokens);
    }

    [Fact]
    public async Task RawEmbeddingServiceNeverPersistsExactCacheHits()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.embedding.transient.{Guid.NewGuid():N}";
        var accessor = new VitreumAiExecutionContextAccessor();
        var trace = new AiCacheTraceAccessor();
        var meter = new VstV1Meter();
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        var calls = 0;
        using var provider = new CallbackEmbeddingGenerator((_, _, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
                [new Embedding<float>(DiagnosticVector.AsMemory())]));
        });
        using var metered = new MeteredEmbeddingGenerator(
            provider,
            "embedding-model",
            accessor,
            trace,
            meter,
            recorder);
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            flow,
            AiLogicalModels.EmbeddingPrimary,
            cachePolicy: AiCachePolicy.Exact));

        await metered.GenerateAsync(["query"], cancellationToken: cancellationToken);
        await metered.GenerateAsync(["query"], cancellationToken: cancellationToken);

        Assert.Equal(2, calls);
        Assert.All(store.Ledgers.Values, ledger =>
        {
            Assert.True(ledger.ProviderInvoked);
            Assert.Equal(0, ledger.CacheHitCount);
            Assert.Equal(0, ledger.CacheMissCount);
        });
    }

    [Fact]
    public async Task MeteredChatFailureRecordsProviderAndConfiguredModel()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.chat.failure-attribution.{Guid.NewGuid():N}";
        var accessor = new VitreumAiExecutionContextAccessor();
        var meter = new VstV1Meter();
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        using var provider = new CallbackChatClient((_, _, _) =>
            Task.FromException<ChatResponse>(new HttpRequestException("provider down")));
        using var metered = new MeteredChatClient(
            provider,
            accessor,
            meter,
            recorder,
            AiRuntimeOptions.CloudflareProvider,
            "configured-model");
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            flow,
            AiLogicalModels.ChatPrimary));

        await Assert.ThrowsAsync<HttpRequestException>(() => metered.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "hello")],
            cancellationToken: cancellationToken));

        var ledger = Assert.Single(store.Ledgers.Values);
        Assert.Equal(AiLedgerStatus.Failed, ledger.Status);
        Assert.Equal("cloudflare-workers-ai", ledger.Provider);
        Assert.Equal("configured-model", ledger.ProviderModel);
        Assert.Equal(AiFailureCategory.ProviderFailure.ToString(), ledger.FailureCode);
        Assert.Null(ledger.ProviderInputTokens);
    }

    [Fact]
    public async Task MeteredEmbeddingFailureRecordsProviderModelAndMappedFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var flow = $"test.embedding.failure-attribution.{Guid.NewGuid():N}";
        var accessor = new VitreumAiExecutionContextAccessor();
        var trace = new AiCacheTraceAccessor();
        var meter = new VstV1Meter();
        var store = new RecordingLedgerStore();
        var recorder = new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance);
        using var provider = new CallbackEmbeddingGenerator((_, _, _) =>
            Task.FromException<GeneratedEmbeddings<Embedding<float>>>(new HttpRequestException("provider down")));
        using var metered = new MeteredEmbeddingGenerator(
            provider,
            "embedding-model",
            accessor,
            trace,
            meter,
            recorder);
        using var execution = accessor.Begin(VitreumAiExecutionContext.System(
            Guid.NewGuid(),
            flow,
            AiLogicalModels.EmbeddingPrimary,
            cachePolicy: AiCachePolicy.Exact));

        await Assert.ThrowsAsync<HttpRequestException>(() => metered.GenerateAsync(["query"], cancellationToken: cancellationToken));

        var ledger = Assert.Single(store.Ledgers.Values);
        Assert.Equal(AiLedgerStatus.Failed, ledger.Status);
        Assert.Equal("cloudflare-workers-ai", ledger.Provider);
        Assert.Equal("embedding-model", ledger.ProviderModel);
        Assert.Equal(AiFailureCategory.ProviderFailure.ToString(), ledger.FailureCode);
    }

    private static AiRuntimeOptions CreateOptions() =>
        new(
            AiRuntimeOptions.CloudflareProvider,
            "account",
            "token",
            "chat-default",
            "embedding-default",
            1024,
            "speech-default")
        {
            ChatProfiles = new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase)
            {
                ["default"] = AiChatProfile.Default("chat-default"),
                ["owner"] = new(
                    "owner",
                    "chat-owner",
                    new AiChatInputCapabilities(Text: true, Images: true, MaxImages: 2),
                    new AiChatOutputCapabilities(Text: true, StructuredJson: true),
                    ContextWindowTokens: 262144),
                ["vision"] = new(
                    "vision",
                    "chat-vision",
                    new AiChatInputCapabilities(Text: true, Images: true, MaxImages: 2),
                    new AiChatOutputCapabilities(Text: true, StructuredJson: true),
                    ContextWindowTokens: 262144)
            },
            ChatRoutes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [AiChatActions.KnowledgeRead] = "owner",
                [AiChatActions.KnowledgeUpdate] = "owner",
                [AiChatActions.KnowledgeRead + AiChatActions.ImageSuffix] = "vision"
            }
        };

    private static AiChatClientFactory CreateFactory(AiRuntimeOptions options) =>
        new(
            options,
            new OpenAIClient(
                new ApiKeyCredential("test-only"),
                new OpenAIClientOptions { Endpoint = new Uri("https://example.invalid/v1") }),
            new VitreumAiExecutionContextAccessor(),
            new VstV1Meter(),
            new AiUsageRecorder(new RecordingLedgerStore(), NullLogger<AiUsageRecorder>.Instance),
            new StubGenerationUsageClient());

    private sealed class StubGenerationUsageClient : IOpenRouterGenerationUsageClient
    {
        public Task<OpenRouterGenerationUsage?> ReadNativeUsageAsync(
            string responseId,
            CancellationToken cancellationToken = default) => Task.FromResult<OpenRouterGenerationUsage?>(null);
    }

    private sealed class RecordingGenerationUsageClient(long? promptTokens, long? completionTokens = null, decimal? cost = null) : IOpenRouterGenerationUsageClient
    {
        public List<string> ResponseIds { get; } = [];

        public Task<OpenRouterGenerationUsage?> ReadNativeUsageAsync(
            string responseId,
            CancellationToken cancellationToken = default)
        {
            ResponseIds.Add(responseId);
            return Task.FromResult<OpenRouterGenerationUsage?>(new OpenRouterGenerationUsage(promptTokens, completionTokens, null, null, cost));
        }
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class CallbackChatClient(
        Func<IEnumerable<ChatMessage>, ChatOptions?, CancellationToken, Task<ChatResponse>> callback)
        : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) => callback(messages, options, cancellationToken);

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

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose() { }
    }

    private sealed class NullDistributedCache : IDistributedCache
    {
        public byte[]? Get(string key) => null;
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult<byte[]?>(null);
        public void Refresh(string key) { }
        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;
        public void Remove(string key) { }
        public Task RemoveAsync(string key, CancellationToken token = default) => Task.CompletedTask;
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) { }
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) => Task.CompletedTask;
    }

    private sealed class RecordingLedgerStore : IAiUsageLedgerStore
    {
        public ConcurrentDictionary<Guid, AiUsageLedger> Ledgers { get; } = new();

        public Task<Guid> BeginAsync(
            VitreumAiExecutionContext context,
            AiModality modality,
            long? vstInputUnits,
            long? audioInputMilliseconds,
            CancellationToken cancellationToken)
        {
            context.Validate();
            var id = Guid.NewGuid();
            Ledgers[id] = new AiUsageLedger(
                id,
                context,
                modality,
                vstInputUnits,
                audioInputMilliseconds,
                DateTimeOffset.UtcNow);
            return Task.FromResult(id);
        }

        public Task UpdateAsync(
            Guid invocationId,
            Action<AiUsageLedger> update,
            CancellationToken cancellationToken)
        {
            update(Ledgers[invocationId]);
            return Task.CompletedTask;
        }
    }
}
