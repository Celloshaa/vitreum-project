using System.Net.Http.Headers;
using System.Text.Json;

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
    private static readonly HttpClient SharedHttpClient = new();
    private readonly AiRuntimeOptions _options;
    private readonly VitreumAiExecutionContextAccessor _executionContext;
    private readonly VstV1Meter _vstMeter;
    private readonly AiUsageRecorder _recorder;
    private readonly HttpClient _httpClient;

    public CloudflareWorkersTranscriptionService(
        AiRuntimeOptions options,
        VitreumAiExecutionContextAccessor executionContext,
        VstV1Meter vstMeter,
        AiUsageRecorder recorder)
        : this(options, executionContext, vstMeter, recorder, SharedHttpClient)
    {
    }

    internal CloudflareWorkersTranscriptionService(
        AiRuntimeOptions options,
        VitreumAiExecutionContextAccessor executionContext,
        VstV1Meter vstMeter,
        AiUsageRecorder recorder,
        HttpClient httpClient)
    {
        _options = options;
        _executionContext = executionContext;
        _vstMeter = vstMeter;
        _recorder = recorder;
        _httpClient = httpClient;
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
        var invocationId = await _recorder.BeginAsync(
            context,
            AiModality.Transcription,
            null,
            durationMilliseconds,
            cancellationToken);

        string transcript;
        try
        {
            using var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                _options.RunEndpoint(_options.TranscriptionModel));

            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiToken);
            httpRequest.Content = new ByteArrayContent(request.Audio.ToArray());
            httpRequest.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(
                string.IsNullOrWhiteSpace(request.ContentType) ? "application/octet-stream" : request.ContentType);

            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var payload = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Workers AI transcription failed with HTTP {(int)response.StatusCode}.");
            }

            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("text", out var text) ||
                string.IsNullOrWhiteSpace(text.GetString()))
            {
                throw new InvalidOperationException("Workers AI transcription response did not contain result.text.");
            }

            transcript = text.GetString()!;
        }
        catch (Exception exception)
        {
            await _recorder.FailAsync(
                invocationId,
                true,
                exception.GetType().Name,
                null,
                AiCacheObservation.None,
                CancellationToken.None);
            throw;
        }

        var providerEvidence = new AiProviderUsageEvidence(
            ProviderName,
            _options.TranscriptionModel,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
        await _recorder.CompleteAsync(
            invocationId,
            AiExecutionSource.Provider,
            true,
            _vstMeter.CountText(transcript),
            providerEvidence,
            AiCacheObservation.None,
            cancellationToken);
        return transcript;
    }
}
