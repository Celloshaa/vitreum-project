using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.ML.Tokenizers;
using Volo.Abp.Domain.Entities;

namespace Vitreum.AI;

public enum AiActorKind { User = 1, System = 2 }
public enum AiCachePolicy { None = 0, Exact = 1 }
public enum AiLedgerStatus { Pending = 1, Succeeded = 2, Failed = 3, PendingReconciliation = 4 }
public enum AiExecutionSource { Provider = 1, VitreumCache = 2 }
public enum AiModality { Chat = 1, Embedding = 2, Transcription = 3 }

public static class AiLogicalModels
{
    public const string ChatPrimary = "chat.primary";
    public const string EmbeddingPrimary = "embedding.primary";
    public const string TranscriptionPrimary = "transcription.primary";
}

public sealed record VitreumAiExecutionContext(
    Guid? TenantId,
    Guid? VitreumUserId,
    AiActorKind ActorKind,
    string Flow,
    string? ResourceId,
    string LogicalModel,
    string? CorrelationId,
    AiCachePolicy CachePolicy = AiCachePolicy.None)
{
    public static VitreumAiExecutionContext System(Guid? tenantId, string flow, string logicalModel, string? resourceId = null, string? correlationId = null, AiCachePolicy cachePolicy = AiCachePolicy.None) =>
        new(tenantId, null, AiActorKind.System, flow, resourceId, logicalModel, correlationId, cachePolicy);

    public static VitreumAiExecutionContext User(Guid tenantId, Guid userId, string flow, string logicalModel, string? resourceId = null, string? correlationId = null, AiCachePolicy cachePolicy = AiCachePolicy.None) =>
        new(tenantId, userId, AiActorKind.User, flow, resourceId, logicalModel, correlationId, cachePolicy);

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Flow)) throw new InvalidOperationException("AI flow attribution is required before provider dispatch.");
        if (string.IsNullOrWhiteSpace(LogicalModel)) throw new InvalidOperationException("AI logical model attribution is required before provider dispatch.");
        if (ActorKind == AiActorKind.User && VitreumUserId is null) throw new InvalidOperationException("USER AI attribution requires a stable VitreumUserId.");
    }
}

public sealed class VitreumAiExecutionContextAccessor
{
    private readonly AsyncLocal<ScopeNode?> _current = new();
    public VitreumAiExecutionContext? Current => _current.Value?.Context;

    public IDisposable Begin(VitreumAiExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Validate();
        var previous = _current.Value;
        _current.Value = new ScopeNode(context);
        return new Scope(this, previous);
    }

    public VitreumAiExecutionContext RequireCurrent() => Current ?? throw new InvalidOperationException("All AI usage must establish a VitreumAiExecutionContext before dispatch.");

    private sealed record ScopeNode(VitreumAiExecutionContext Context);
    private sealed class Scope : IDisposable
    {
        private readonly VitreumAiExecutionContextAccessor _owner;
        private readonly ScopeNode? _previous;
        private int _disposed;
        public Scope(VitreumAiExecutionContextAccessor owner, ScopeNode? previous) { _owner = owner; _previous = previous; }
        public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) _owner._current.Value = _previous; }
    }
}

public sealed class AiUsageLedger : Entity<Guid>
{
    public override Guid Id { get; protected set; }
    public Guid? TenantId { get; private set; }
    public Guid? VitreumUserId { get; private set; }
    public AiActorKind ActorKind { get; private set; }
    public string Flow { get; private set; } = string.Empty;
    public string? ResourceId { get; private set; }
    public string LogicalModel { get; private set; } = string.Empty;
    public string? CorrelationId { get; private set; }
    public AiModality Modality { get; private set; }
    public AiLedgerStatus Status { get; private set; }
    public AiExecutionSource? ExecutionSource { get; private set; }
    public bool? ProviderInvoked { get; private set; }
    public string? Provider { get; private set; }
    public string? ProviderModel { get; private set; }
    public string? ProviderRequestId { get; private set; }
    public long? VstInputUnits { get; private set; }
    public long? VstOutputUnits { get; private set; }
    public long? VstTotalUnits { get; private set; }
    public long? AudioInputMilliseconds { get; private set; }
    public long? ProviderInputTokens { get; private set; }
    public long? ProviderOutputTokens { get; private set; }
    public long? ProviderTotalTokens { get; private set; }
    public long? ProviderCachedInputTokens { get; private set; }
    public long? ProviderReasoningTokens { get; private set; }
    public long? ProviderInputAudioTokens { get; private set; }
    public long? ProviderOutputAudioTokens { get; private set; }
    public decimal? ProviderCost { get; private set; }
    public int CacheHitCount { get; private set; }
    public int CacheMissCount { get; private set; }
    public string? CacheKeyHash { get; private set; }
    public string MeterVersion { get; private set; } = "VST-v1";
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? FailureCode { get; private set; }

    private AiUsageLedger() { }

    internal AiUsageLedger(Guid invocationId, VitreumAiExecutionContext context, AiModality modality, long? vstInputUnits, long? audioInputMilliseconds, DateTimeOffset startedAt)
    {
        Id = invocationId; TenantId = context.TenantId; VitreumUserId = context.VitreumUserId; ActorKind = context.ActorKind; Flow = context.Flow;
        ResourceId = context.ResourceId; LogicalModel = context.LogicalModel; CorrelationId = context.CorrelationId; Modality = modality;
        Status = AiLedgerStatus.Pending; VstInputUnits = vstInputUnits; AudioInputMilliseconds = audioInputMilliseconds; StartedAt = startedAt;
    }

    internal void Complete(AiExecutionSource source, bool providerInvoked, long? vstOutputUnits, AiProviderUsageEvidence? providerUsage, AiCacheObservation cache, DateTimeOffset completedAt)
    {
        Status = AiLedgerStatus.Succeeded; ExecutionSource = source; ProviderInvoked = providerInvoked; VstOutputUnits = vstOutputUnits;
        VstTotalUnits = (VstInputUnits ?? 0) + (vstOutputUnits ?? 0); CacheHitCount = cache.HitCount; CacheMissCount = cache.MissCount; CacheKeyHash = cache.CacheKeyHash;
        ApplyProviderUsage(providerUsage); CompletedAt = completedAt; FailureCode = null;
    }

    internal void Fail(bool providerInvoked, string failureCode, AiProviderUsageEvidence? providerUsage, AiCacheObservation cache, DateTimeOffset completedAt)
    {
        Status = AiLedgerStatus.Failed; ExecutionSource = providerInvoked ? AiExecutionSource.Provider : null; ProviderInvoked = providerInvoked;
        CacheHitCount = cache.HitCount; CacheMissCount = cache.MissCount; CacheKeyHash = cache.CacheKeyHash; ApplyProviderUsage(providerUsage); CompletedAt = completedAt; FailureCode = failureCode;
    }

    internal void MarkPendingReconciliation(string failureCode) { Status = AiLedgerStatus.PendingReconciliation; FailureCode = failureCode; }

    private void ApplyProviderUsage(AiProviderUsageEvidence? evidence)
    {
        if (evidence is null) return;
        Provider = evidence.Provider; ProviderModel = evidence.ProviderModel; ProviderRequestId = evidence.ProviderRequestId;
        ProviderInputTokens = evidence.InputTokens; ProviderOutputTokens = evidence.OutputTokens; ProviderTotalTokens = evidence.TotalTokens;
        ProviderCachedInputTokens = evidence.CachedInputTokens; ProviderReasoningTokens = evidence.ReasoningTokens;
        ProviderInputAudioTokens = evidence.InputAudioTokens; ProviderOutputAudioTokens = evidence.OutputAudioTokens; ProviderCost = evidence.ProviderCost;
    }
}

public sealed record AiProviderUsageEvidence(string Provider, string? ProviderModel, string? ProviderRequestId, long? InputTokens, long? OutputTokens, long? TotalTokens, long? CachedInputTokens, long? ReasoningTokens, long? InputAudioTokens, long? OutputAudioTokens, decimal? ProviderCost = null)
{
    public static AiProviderUsageEvidence FromChat(
        string provider,
        ChatResponse response,
        string? configuredProviderModel = null)
    {
        var usage = response.Usage;
        var cost = response.AdditionalProperties?.TryGetValue(AiChatRouting.CostProperty, out var costValue) == true && costValue is decimal nativeCost
            ? nativeCost
            : (decimal?)null;
        return new(
            response.AdditionalProperties?.TryGetValue(AiChatRouting.ProviderProperty, out var selectedProvider) == true && selectedProvider is string name ? name : provider,
            response.ModelId ?? (response.AdditionalProperties?.TryGetValue(AiChatRouting.ModelProperty, out var selectedModel) == true ? selectedModel as string : null) ?? configuredProviderModel,
            response.ResponseId,
            usage?.InputTokenCount,
            usage?.OutputTokenCount,
            usage?.TotalTokenCount,
            usage?.CachedInputTokenCount,
            usage?.ReasoningTokenCount,
            null,
            null,
            cost);
    }

    public static AiProviderUsageEvidence FromEmbedding(string provider, string providerModel, UsageDetails? usage) =>
        new(provider, providerModel, null, usage?.InputTokenCount, usage?.OutputTokenCount, usage?.TotalTokenCount, usage?.CachedInputTokenCount, usage?.ReasoningTokenCount, null, null);

    public static AiProviderUsageEvidence ForFailure(string provider, string? configuredProviderModel = null) =>
        new(provider, configuredProviderModel, null, null, null, null, null, null, null, null);
}

public sealed record AiCacheObservation(int HitCount, int MissCount, string? CacheKeyHash)
{
    public static readonly AiCacheObservation None = new(0, 0, null);
}

public sealed class VstV1Meter
{
    public const string Version = "VST-v1";
    private readonly Tokenizer _tokenizer = TiktokenTokenizer.CreateForEncoding("o200k_base");
    public long CountText(string? value) => string.IsNullOrEmpty(value) ? 0 : _tokenizer.CountTokens(NormalizeExactText(value));
    public long CountEmbeddingInput(IEnumerable<string> values) => values.Sum(value => CountText(NormalizeExactText(value)));

    public long CountChatInput(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        var builder = new StringBuilder();
        foreach (var message in messages)
        {
            builder.Append("role:").Append(message.Role).Append('\n');
            foreach (var content in message.Contents)
            {
                switch (content)
                {
                    case TextContent text: builder.Append("text:").Append(text.Text).Append('\n'); break;
                    case FunctionCallContent call: builder.Append("tool-call:").Append(call.Name).Append('\n').Append("args:").Append(JsonSerializer.Serialize(call.Arguments)).Append('\n'); break;
                    case FunctionResultContent result: builder.Append("tool-result:").Append(JsonSerializer.Serialize(result.Result)).Append('\n'); break;
                }
            }
        }
        if (options?.Tools is not null)
        {
            foreach (var tool in options.Tools)
            {
                builder.Append("tool:").Append(tool.Name).Append('\n').Append("description:").Append(tool.Description).Append('\n');
                if (tool is AIFunctionDeclaration function) builder.Append("schema:").Append(function.JsonSchema.GetRawText()).Append('\n');
            }
        }
        return CountText(builder.ToString());
    }

    public long CountChatOutput(ChatResponse response)
    {
        var builder = new StringBuilder();
        foreach (var message in response.Messages)
        foreach (var content in message.Contents)
        {
            switch (content)
            {
                case TextContent text: builder.Append(text.Text).Append('\n'); break;
                case FunctionCallContent call: builder.Append(call.Name).Append('\n').Append(JsonSerializer.Serialize(call.Arguments)).Append('\n'); break;
            }
        }
        return CountText(builder.ToString());
    }

    public static string NormalizeExactText(string value) => value.Replace("\r\n", "\n", StringComparison.Ordinal).Normalize(NormalizationForm.FormC);
    public static string HashCacheKey(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
}

internal interface IAiUsageLedgerStore
{
    Task<Guid> BeginAsync(VitreumAiExecutionContext context, AiModality modality, long? vstInputUnits, long? audioInputMilliseconds, CancellationToken cancellationToken);
    Task UpdateAsync(Guid invocationId, Action<AiUsageLedger> update, CancellationToken cancellationToken);
}

internal sealed class EfAiUsageLedgerStore(IServiceScopeFactory scopeFactory) : IAiUsageLedgerStore
{
    public async Task<Guid> BeginAsync(VitreumAiExecutionContext context, AiModality modality, long? vstInputUnits, long? audioInputMilliseconds, CancellationToken cancellationToken)
    {
        context.Validate();
        var invocationId = Guid.NewGuid();
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        db.UsageLedger.Add(new AiUsageLedger(invocationId, context, modality, vstInputUnits, audioInputMilliseconds, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(cancellationToken);
        return invocationId;
    }

    public async Task UpdateAsync(Guid invocationId, Action<AiUsageLedger> update, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
        var ledger = await db.UsageLedger.SingleAsync(item => item.Id == invocationId, cancellationToken);
        update(ledger);
        await db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class AiUsageRecorder
{
    private static readonly Action<ILogger, Guid, Exception?> LogFinalizeFailure = LoggerMessage.Define<Guid>(
        LogLevel.Error,
        new EventId(1001, nameof(LogFinalizeFailure)),
        "Failed to finalize AI usage ledger {InvocationId}.");
    private static readonly Action<ILogger, Guid, Exception?> LogFailureFinalizeFailure = LoggerMessage.Define<Guid>(
        LogLevel.Error,
        new EventId(1002, nameof(LogFailureFinalizeFailure)),
        "Failed to record AI failure for {InvocationId}.");
    private static readonly Action<ILogger, Guid, Exception?> LogReconciliationMarkFailure = LoggerMessage.Define<Guid>(
        LogLevel.Critical,
        new EventId(1003, nameof(LogReconciliationMarkFailure)),
        "AI usage ledger {InvocationId} could not be marked for reconciliation.");

    private readonly IAiUsageLedgerStore _store;
    private readonly ILogger<AiUsageRecorder> _logger;
    internal AiUsageRecorder(IAiUsageLedgerStore store, ILogger<AiUsageRecorder> logger) { _store = store; _logger = logger; }

    public Task<Guid> BeginAsync(VitreumAiExecutionContext context, AiModality modality, long? vstInputUnits, long? audioInputMilliseconds, CancellationToken cancellationToken) =>
        _store.BeginAsync(context, modality, vstInputUnits, audioInputMilliseconds, cancellationToken);

    public async Task CompleteAsync(Guid invocationId, AiExecutionSource source, bool providerInvoked, long? vstOutputUnits, AiProviderUsageEvidence? providerUsage, AiCacheObservation cache, CancellationToken cancellationToken)
    {
        try { await _store.UpdateAsync(invocationId, ledger => ledger.Complete(source, providerInvoked, vstOutputUnits, providerUsage, cache, DateTimeOffset.UtcNow), cancellationToken); }
        catch (Exception exception) { LogFinalizeFailure(_logger, invocationId, exception); await TryMarkReconciliationAsync(invocationId, "finalize_failed"); throw; }
    }

    public async Task FailAsync(Guid invocationId, bool providerInvoked, string failureCode, AiProviderUsageEvidence? providerUsage, AiCacheObservation cache, CancellationToken cancellationToken)
    {
        try { await _store.UpdateAsync(invocationId, ledger => ledger.Fail(providerInvoked, failureCode, providerUsage, cache, DateTimeOffset.UtcNow), cancellationToken); }
        catch (Exception exception) { LogFailureFinalizeFailure(_logger, invocationId, exception); await TryMarkReconciliationAsync(invocationId, "failure_finalize_failed"); }
    }

    private async Task TryMarkReconciliationAsync(Guid invocationId, string failureCode)
    {
        try { await _store.UpdateAsync(invocationId, ledger => ledger.MarkPendingReconciliation(failureCode), CancellationToken.None); }
        catch (Exception exception) { LogReconciliationMarkFailure(_logger, invocationId, exception); }
    }
}
