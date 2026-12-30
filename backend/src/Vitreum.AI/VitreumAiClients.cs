using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;

namespace Vitreum.AI;

internal sealed class AiCacheTraceAccessor
{
    private readonly AsyncLocal<TraceState?> _state = new();
    public IDisposable Begin() { var previous = _state.Value; _state.Value = new TraceState(); return new Scope(this, previous); }
    public void Record(string key, bool hit) { var state = _state.Value; if (state is null) return; if (hit) state.HitCount++; else state.MissCount++; state.CacheKeyHash ??= VstV1Meter.HashCacheKey(key); }
    public AiCacheObservation Snapshot() { var state = _state.Value; return state is null ? AiCacheObservation.None : new AiCacheObservation(state.HitCount, state.MissCount, state.CacheKeyHash); }
    private sealed class TraceState { public int HitCount { get; set; } public int MissCount { get; set; } public string? CacheKeyHash { get; set; } }
    private sealed class Scope : IDisposable
    {
        private readonly AiCacheTraceAccessor _owner; private readonly TraceState? _previous; private int _disposed;
        public Scope(AiCacheTraceAccessor owner, TraceState? previous) { _owner = owner; _previous = previous; }
        public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) _owner._state.Value = _previous; }
    }
}

internal sealed class VitreumDistributedCachingEmbeddingGenerator : DistributedCachingEmbeddingGenerator<string, Embedding<float>>
{
    private readonly AiCacheTraceAccessor _trace;
    public VitreumDistributedCachingEmbeddingGenerator(IEmbeddingGenerator<string, Embedding<float>> innerGenerator, IDistributedCache cache, AiCacheTraceAccessor trace, string providerModel) : base(innerGenerator, cache)
    { _trace = trace; CacheKeyAdditionalValues = ["vitreum-embedding-cache-v1", providerModel, VstV1Meter.Version]; }
    protected override async Task<Embedding<float>?> ReadCacheAsync(string key, CancellationToken cancellationToken) { var value = await base.ReadCacheAsync(key, cancellationToken).ConfigureAwait(false); _trace.Record(key, value is not null); return value; }
}

internal sealed class MeteredChatClient : DelegatingChatClient
{
    private readonly VitreumAiExecutionContextAccessor _context;
    private readonly VstV1Meter _meter;
    private readonly AiUsageRecorder _recorder;
    private readonly string _provider;
    private readonly string? _configuredProviderModel;
    private readonly IOpenRouterGenerationUsageClient? _generationUsage;

    public MeteredChatClient(
        IChatClient innerClient,
        VitreumAiExecutionContextAccessor context,
        VstV1Meter meter,
        AiUsageRecorder recorder,
        string provider,
        string? configuredProviderModel = null,
        IOpenRouterGenerationUsageClient? generationUsage = null) : base(innerClient)
    {
        _context = context;
        _meter = meter;
        _recorder = recorder;
        _provider = provider;
        _configuredProviderModel = configuredProviderModel;
        _generationUsage = generationUsage;
    }

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var materialized = messages.ToArray();
        AiChatRouting.ValidateRequest(materialized, options);
        var context = _context.RequireCurrent();
        var invocationId = await _recorder.BeginAsync(context, AiModality.Chat, _meter.CountChatInput(materialized, options), null, cancellationToken).ConfigureAwait(false);
        ChatResponse response;
        try
        {
            response = await base.GetResponseAsync(materialized, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var failure = AiFailureClassifier.Classify(exception, _provider);
            await _recorder.FailAsync(invocationId, true, failure.Category.ToString(), AiProviderUsageEvidence.ForFailure(_provider, _configuredProviderModel), AiCacheObservation.None, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        response = await ResolveNativeUsageAsync(response, cancellationToken).ConfigureAwait(false);
        await _recorder.CompleteAsync(invocationId, AiExecutionSource.Provider, true, _meter.CountChatOutput(response), AiProviderUsageEvidence.FromChat(_provider, response, _configuredProviderModel), AiCacheObservation.None, cancellationToken).ConfigureAwait(false);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var materialized = messages.ToArray();
        AiChatRouting.ValidateRequest(materialized, options);
        var context = _context.RequireCurrent();
        var invocationId = await _recorder.BeginAsync(context, AiModality.Chat, _meter.CountChatInput(materialized, options), null, cancellationToken).ConfigureAwait(false);
        var updates = new List<ChatResponseUpdate>();
        await using var enumerator = base.GetStreamingResponseAsync(materialized, options, cancellationToken).GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            ChatResponseUpdate update;
            try
            {
                if (!await enumerator.MoveNextAsync().ConfigureAwait(false)) break;
                update = enumerator.Current;
            }
            catch (Exception exception)
            {
                var failure = AiFailureClassifier.Classify(exception, _provider);
                await _recorder.FailAsync(invocationId, true, failure.Category.ToString(), AiProviderUsageEvidence.ForFailure(_provider, _configuredProviderModel), AiCacheObservation.None, CancellationToken.None).ConfigureAwait(false);
                throw;
            }

            updates.Add(update);
            yield return update;
        }

        var response = await ResolveNativeUsageAsync(updates.ToChatResponse(), cancellationToken).ConfigureAwait(false);
        await _recorder.CompleteAsync(invocationId, AiExecutionSource.Provider, true, _meter.CountChatOutput(response), AiProviderUsageEvidence.FromChat(_provider, response, _configuredProviderModel), AiCacheObservation.None, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ChatResponse> ResolveNativeUsageAsync(
        ChatResponse response,
        CancellationToken cancellationToken)
    {
        var selectedProvider = AiProviderUsageEvidence.FromChat(_provider, response, _configuredProviderModel).Provider;
        if (!string.Equals(selectedProvider, AiRuntimeOptions.OpenRouterProvider, StringComparison.Ordinal) ||
            response.Usage?.InputTokenCount is not null ||
            string.IsNullOrWhiteSpace(response.ResponseId) ||
            _generationUsage is null)
        {
            return response;
        }

        var nativeUsage = await _generationUsage
            .ReadNativeUsageAsync(response.ResponseId, cancellationToken)
            .ConfigureAwait(false);
        if (nativeUsage is null)
        {
            return response;
        }

        var usage = response.Usage;
        var inputTokens = usage?.InputTokenCount ?? nativeUsage.PromptTokens;
        var outputTokens = usage?.OutputTokenCount ?? nativeUsage.CompletionTokens;
        response.Usage = new UsageDetails
        {
            InputTokenCount = inputTokens,
            OutputTokenCount = outputTokens,
            TotalTokenCount = usage?.TotalTokenCount ?? (inputTokens is long input && outputTokens is long output ? input + output : null),
            CachedInputTokenCount = usage?.CachedInputTokenCount ?? nativeUsage.CachedTokens,
            ReasoningTokenCount = usage?.ReasoningTokenCount ?? nativeUsage.ReasoningTokens
        };
        if (nativeUsage.Cost is decimal cost)
        {
            response.AdditionalProperties ??= [];
            response.AdditionalProperties[AiChatRouting.CostProperty] = cost;
        }

        return response;
    }
}

internal sealed class MeteredEmbeddingGenerator : DelegatingEmbeddingGenerator<string, Embedding<float>>
{
    private readonly string _providerName; private readonly string _providerModel; private readonly VitreumAiExecutionContextAccessor _context; private readonly AiCacheTraceAccessor _cacheTrace; private readonly VstV1Meter _meter; private readonly AiUsageRecorder _recorder;
    public MeteredEmbeddingGenerator(IEmbeddingGenerator<string, Embedding<float>> innerGenerator, string providerModel, VitreumAiExecutionContextAccessor context, AiCacheTraceAccessor cacheTrace, VstV1Meter meter, AiUsageRecorder recorder, string providerName = AiRuntimeOptions.CloudflareProvider) : base(innerGenerator)
    { _providerName = providerName; _providerModel = providerModel; _context = context; _cacheTrace = cacheTrace; _meter = meter; _recorder = recorder; }
    public override async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var materialized = values.Select(VstV1Meter.NormalizeExactText).ToArray(); var context = _context.RequireCurrent();
        var invocationId = await _recorder.BeginAsync(context, AiModality.Embedding, _meter.CountEmbeddingInput(materialized), null, cancellationToken).ConfigureAwait(false);
        using var cacheScope = _cacheTrace.Begin();
        GeneratedEmbeddings<Embedding<float>> result;
        try
        {
            result = await base.GenerateAsync(materialized, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var cache = _cacheTrace.Snapshot(); var providerInvoked = !(cache.HitCount > 0 && cache.MissCount == 0);
            var failure = AiFailureClassifier.Classify(exception, _providerName);
            await _recorder.FailAsync(invocationId, providerInvoked, failure.Category.ToString(), providerInvoked ? AiProviderUsageEvidence.ForFailure(_providerName, _providerModel) : null, cache, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var completedCache = _cacheTrace.Snapshot(); var cacheOnly = completedCache.HitCount > 0 && completedCache.MissCount == 0;
        await _recorder.CompleteAsync(invocationId, cacheOnly ? AiExecutionSource.VitreumCache : AiExecutionSource.Provider, !cacheOnly, null, cacheOnly ? null : AiProviderUsageEvidence.FromEmbedding(_providerName, _providerModel, result.Usage), completedCache, cancellationToken).ConfigureAwait(false);
        return result;
    }
}
