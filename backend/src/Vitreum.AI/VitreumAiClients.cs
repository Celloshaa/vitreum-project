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

internal sealed class VitreumDistributedCachingChatClient : DistributedCachingChatClient
{
    private readonly VitreumAiExecutionContextAccessor _context; private readonly AiCacheTraceAccessor _trace;
    public VitreumDistributedCachingChatClient(IChatClient innerClient, IDistributedCache cache, VitreumAiExecutionContextAccessor context, AiCacheTraceAccessor trace, string? providerModel = null) : base(innerClient, cache)
    { _context = context; _trace = trace; CacheKeyAdditionalValues = ["vitreum-chat-cache-v1", providerModel ?? string.Empty, VstV1Meter.Version]; }
    protected override bool EnableCaching(IEnumerable<ChatMessage> messages, ChatOptions? options) => _context.Current?.CachePolicy == AiCachePolicy.Exact && base.EnableCaching(messages, options);
    protected override async Task<ChatResponse?> ReadCacheAsync(string key, CancellationToken cancellationToken) { var value = await base.ReadCacheAsync(key, cancellationToken).ConfigureAwait(false); _trace.Record(key, value is not null); return value; }
    protected override async Task<IReadOnlyList<ChatResponseUpdate>?> ReadCacheStreamingAsync(string key, CancellationToken cancellationToken) { var value = await base.ReadCacheStreamingAsync(key, cancellationToken).ConfigureAwait(false); _trace.Record(key, value is not null); return value; }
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
    private const string ProviderName = "cloudflare-workers-ai";
    private readonly VitreumAiExecutionContextAccessor _context; private readonly AiCacheTraceAccessor _cacheTrace; private readonly VstV1Meter _meter; private readonly AiUsageRecorder _recorder; private readonly string? _configuredProviderModel;
    public MeteredChatClient(IChatClient innerClient, VitreumAiExecutionContextAccessor context, AiCacheTraceAccessor cacheTrace, VstV1Meter meter, AiUsageRecorder recorder, string? configuredProviderModel = null) : base(innerClient)
    { _context = context; _cacheTrace = cacheTrace; _meter = meter; _recorder = recorder; _configuredProviderModel = configuredProviderModel; }

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var materialized = messages.ToArray(); var context = _context.RequireCurrent();
        var invocationId = await _recorder.BeginAsync(context, AiModality.Chat, _meter.CountChatInput(materialized, options), null, cancellationToken).ConfigureAwait(false);
        using var cacheScope = _cacheTrace.Begin();
        ChatResponse response;
        try
        {
            response = await base.GetResponseAsync(materialized, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var cache = _cacheTrace.Snapshot(); var providerInvoked = !(cache.HitCount > 0 && cache.MissCount == 0);
            await _recorder.FailAsync(invocationId, providerInvoked, exception.GetType().Name, null, cache, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var completedCache = _cacheTrace.Snapshot(); var cacheOnly = completedCache.HitCount > 0 && completedCache.MissCount == 0;
        await _recorder.CompleteAsync(invocationId, cacheOnly ? AiExecutionSource.VitreumCache : AiExecutionSource.Provider, !cacheOnly, _meter.CountChatOutput(response), cacheOnly ? null : AiProviderUsageEvidence.FromChat(ProviderName, response, _configuredProviderModel), completedCache, cancellationToken).ConfigureAwait(false);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var materialized = messages.ToArray(); var context = _context.RequireCurrent();
        var invocationId = await _recorder.BeginAsync(context, AiModality.Chat, _meter.CountChatInput(materialized, options), null, cancellationToken).ConfigureAwait(false);
        using var cacheScope = _cacheTrace.Begin(); var updates = new List<ChatResponseUpdate>();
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
                var cache = _cacheTrace.Snapshot(); var providerInvoked = !(cache.HitCount > 0 && cache.MissCount == 0);
                await _recorder.FailAsync(invocationId, providerInvoked, exception.GetType().Name, null, cache, CancellationToken.None).ConfigureAwait(false);
                throw;
            }

            updates.Add(update);
            yield return update;
        }

        var completedCache = _cacheTrace.Snapshot(); var cacheOnly = completedCache.HitCount > 0 && completedCache.MissCount == 0; var response = updates.ToChatResponse();
        await _recorder.CompleteAsync(invocationId, cacheOnly ? AiExecutionSource.VitreumCache : AiExecutionSource.Provider, !cacheOnly, _meter.CountChatOutput(response), cacheOnly ? null : AiProviderUsageEvidence.FromChat(ProviderName, response, _configuredProviderModel), completedCache, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class MeteredEmbeddingGenerator : DelegatingEmbeddingGenerator<string, Embedding<float>>
{
    private const string ProviderName = "cloudflare-workers-ai";
    private readonly string _providerModel; private readonly VitreumAiExecutionContextAccessor _context; private readonly AiCacheTraceAccessor _cacheTrace; private readonly VstV1Meter _meter; private readonly AiUsageRecorder _recorder;
    public MeteredEmbeddingGenerator(IEmbeddingGenerator<string, Embedding<float>> innerGenerator, string providerModel, VitreumAiExecutionContextAccessor context, AiCacheTraceAccessor cacheTrace, VstV1Meter meter, AiUsageRecorder recorder) : base(innerGenerator)
    { _providerModel = providerModel; _context = context; _cacheTrace = cacheTrace; _meter = meter; _recorder = recorder; }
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
            await _recorder.FailAsync(invocationId, providerInvoked, exception.GetType().Name, null, cache, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var completedCache = _cacheTrace.Snapshot(); var cacheOnly = completedCache.HitCount > 0 && completedCache.MissCount == 0;
        await _recorder.CompleteAsync(invocationId, cacheOnly ? AiExecutionSource.VitreumCache : AiExecutionSource.Provider, !cacheOnly, null, cacheOnly ? null : AiProviderUsageEvidence.FromEmbedding(ProviderName, _providerModel, result.Usage), completedCache, cancellationToken).ConfigureAwait(false);
        return result;
    }
}
