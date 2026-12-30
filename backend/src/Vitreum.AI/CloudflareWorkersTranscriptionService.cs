using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

#pragma warning disable MEAI001 // Installed MEAI 11.1 speech contracts/usage are experimental and owner-approved.

namespace Vitreum.AI;

public sealed record AiTranscriptionRequest(
    ReadOnlyMemory<byte> Audio,
    string ContentType,
    TimeSpan? Duration = null);

public interface IAiTranscriptionService
{
    Task<string> TranscribeAsync(
        AiTranscriptionRequest request,
        CancellationToken cancellationToken = default);
}

internal sealed class CloudflareWorkersTranscriptionService : IAiTranscriptionService
{
    private const string ProviderName = "cloudflare-workers-ai";
    internal const string HttpClientName = "WorkersAiTranscription";
    private readonly AiRuntimeOptions _options;
    private readonly VitreumAiExecutionContextAccessor _executionContext;
    private readonly VstV1Meter _vstMeter;
    private readonly AiUsageRecorder _recorder;
    private readonly HttpClient? _httpClient;
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly Lazy<OpenAIClient> _audioClient;

    public CloudflareWorkersTranscriptionService(
        AiRuntimeOptions options,
        VitreumAiExecutionContextAccessor executionContext,
        VstV1Meter vstMeter,
        AiUsageRecorder recorder,
        IHttpClientFactory httpClientFactory)
        : this(options, executionContext, vstMeter, recorder, httpClient: null)
    {
        _httpClientFactory = httpClientFactory;
    }

    internal CloudflareWorkersTranscriptionService(
        AiRuntimeOptions options,
        VitreumAiExecutionContextAccessor executionContext,
        VstV1Meter vstMeter,
        AiUsageRecorder recorder,
        HttpClient? httpClient,
        OpenAIClient? audioClient = null)
    {
        _options = options;
        _executionContext = executionContext;
        _vstMeter = vstMeter;
        _recorder = recorder;
        _httpClient = httpClient;
        _audioClient = new Lazy<OpenAIClient>(() => audioClient ?? CreateAudioClient(options));
    }

    public async Task<string> TranscribeAsync(
        AiTranscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Audio.IsEmpty)
        {
            throw new ArgumentException("Audio payload is required.", nameof(request));
        }

        if (request.Duration is TimeSpan duration && duration <= TimeSpan.Zero)
        {
            throw new ArgumentException("Exact positive audio duration is required.", nameof(request));
        }

        var context = _executionContext.RequireCurrent();
        var durationMilliseconds = request.Duration is TimeSpan measuredDuration
            ? checked((long)Math.Round(
                measuredDuration.TotalMilliseconds,
                MidpointRounding.AwayFromZero))
            : (long?)null;
        // No installed MEAI 11.x ordered STT client exists. This finite, invocation-local wrapper
        // covers only that gap; Fish transport and response mapping remain in the official SDK.
        const string FishModel = "fish-audio/transcribe-2-pro:free";
        var candidates = new List<(string Provider, string Model, Func<CancellationToken, Task<SpeechToTextResponse>> Run, bool UsesOpenRouterAudio)>();
        foreach (var (accountId, token) in CloudflareAccounts())
        {
            var selectedAccountId = accountId;
            var selectedToken = token;
            candidates.Add((ProviderName, _options.TranscriptionModel, async ct =>
                new SpeechToTextResponse(await TranscribeCloudflareAsync(request, selectedAccountId, selectedToken, ct)), false));
        }

        candidates.Add((AiRuntimeOptions.OpenRouterProvider, FishModel, async ct =>
        {
            // A fresh seekable stream per candidate; MEAI infers the multipart filename from magic bytes.
            using var audio = new MemoryStream(request.Audio.ToArray(), writable: false);
            using var client = _audioClient.Value.GetAudioClient(FishModel).AsISpeechToTextClient();
            return await client.GetTextAsync(audio, cancellationToken: ct);
        }, true));

        for (var index = 0; index < candidates.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (provider, model, run, usesOpenRouterAudio) = candidates[index];
            // Resolve/validate OpenRouter credentials before recording or entering an OpenRouter attempt.
            if (usesOpenRouterAudio)
            {
                _ = _audioClient.Value;
            }

            var invocationId = await _recorder.BeginAsync(context, AiModality.Transcription, null, durationMilliseconds, cancellationToken);
            SpeechToTextResponse response;
            try
            {
                response = await run(cancellationToken);
            }
            catch (Exception exception)
            {
                await _recorder.FailAsync(invocationId, true, exception.GetType().Name,
                    AiProviderUsageEvidence.ForFailure(provider, model), AiCacheObservation.None, CancellationToken.None);
                if (cancellationToken.IsCancellationRequested || index == candidates.Count - 1 ||
                    exception is not (ClientResultException or HttpRequestException or TimeoutException) &&
                    exception is not OperationCanceledException { InnerException: TimeoutException })
                {
                    throw;
                }

                continue;
            }

            var usage = response.Usage;
            var evidence = new AiProviderUsageEvidence(provider, model, null,
                usage?.InputTokenCount, usage?.OutputTokenCount, usage?.TotalTokenCount,
                usage?.CachedInputTokenCount, usage?.ReasoningTokenCount,
                usage?.InputAudioTokenCount, usage?.OutputAudioTokenCount);
            // Ledger completion is outside the transport catch: a DB failure cannot trigger another paid call.
            await _recorder.CompleteAsync(invocationId, AiExecutionSource.Provider, true,
                _vstMeter.CountText(response.Text), evidence, AiCacheObservation.None, cancellationToken);
            return response.Text;
        }

        throw new InvalidOperationException("No transcription candidate was configured.");
    }

    private List<(string AccountId, string Token)> CloudflareAccounts()
    {
        var accounts = new List<(string AccountId, string Token)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string? accountId, string? token)
        {
            if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(token) || !seen.Add(accountId))
            {
                return;
            }

            accounts.Add((accountId, token));
        }

        Add(_options.AccountId, _options.ApiToken);
        foreach (var profile in _options.ChatCandidates.Concat(_options.ChatProfiles.Values))
        {
            if (profile.Provider != AiRuntimeOptions.CloudflareProvider || string.IsNullOrWhiteSpace(profile.CloudflareAccountId))
            {
                continue;
            }

            var token = profile.CloudflareApiTokenFile is { } file && File.Exists(file)
                ? File.ReadAllText(file).Trim()
                : null;
            Add(profile.CloudflareAccountId, token);
        }

        return accounts;
    }

    private async Task<string> TranscribeCloudflareAsync(
        AiTranscriptionRequest request,
        string accountId,
        string token,
        CancellationToken cancellationToken)
    {
        var endpoint = new Uri($"https://api.cloudflare.com/client/v4/accounts/{accountId}/ai/run/{_options.TranscriptionModel}");
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(new
        {
            audio = Convert.ToBase64String(request.Audio.Span)
        }), Encoding.UTF8, "application/json");
        using var factoryClient = _httpClient is null ? _httpClientFactory!.CreateClient(HttpClientName) : null;

        var client = _httpClient ?? factoryClient!;
        using var response = await client.SendAsync(httpRequest, cancellationToken);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadAsStreamAsync(cancellationToken);
        var envelope = await JsonSerializer.DeserializeAsync<CloudflareTranscript>(payload, cancellationToken: cancellationToken);
        return envelope?.Result?.Text ?? throw new JsonException("Workers AI transcription response is missing result.text.");
    }

    private static OpenAIClient CreateAudioClient(AiRuntimeOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.OpenRouterApiKey))
        {
            throw new InvalidOperationException("Speech fallback requires the configured OpenRouter credential.");
        }

        return new OpenAIClient(new ApiKeyCredential(options.OpenRouterApiKey),
            new OpenAIClientOptions { Endpoint = options.OpenRouterEndpoint, RetryPolicy = new System.ClientModel.Primitives.ClientRetryPolicy(0) });
    }

    private sealed record CloudflareTranscript([property: JsonPropertyName("result")] CloudflareTranscriptText? Result);
    private sealed record CloudflareTranscriptText([property: JsonPropertyName("text")] string? Text);
}
#pragma warning restore MEAI001
