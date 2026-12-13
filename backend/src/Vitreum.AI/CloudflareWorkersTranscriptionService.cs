using System.Net.Http.Headers;
using System.Text.Json;

namespace Vitreum.AI;

public sealed record AiTranscriptionRequest(
    ReadOnlyMemory<byte> Audio,
    string ContentType,
    TimeSpan Duration);

public interface IAiTranscriptionService
{
    Task<string> TranscribeAsync(
        AiTranscriptionRequest request,
        CancellationToken cancellationToken = default);
}

internal sealed class CloudflareWorkersTranscriptionService(
    AiRuntimeOptions options,
    VitreumAiExecutionContextAccessor executionContext,
    VstV1Meter vstMeter,
    AiUsageRecorder recorder) : IAiTranscriptionService
{
    private const string ProviderName = "cloudflare-workers-ai";
    private static readonly HttpClient HttpClient = new();

    public async Task<string> TranscribeAsync(
        AiTranscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Audio.IsEmpty)
        {
            throw new ArgumentException("Audio payload is required.", nameof(request));
        }

        if (request.Duration <= TimeSpan.Zero)
        {
            throw new ArgumentException("Exact positive audio duration is required.", nameof(request));
        }

        var context = executionContext.RequireCurrent();
        var durationMilliseconds = checked((long)Math.Round(
            request.Duration.TotalMilliseconds,
            MidpointRounding.AwayFromZero));
        var invocationId = await recorder.BeginAsync(
            context,
            AiModality.Transcription,
            null,
            durationMilliseconds,
            cancellationToken);

        try
        {
            using var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                options.RunEndpoint(options.TranscriptionModel));

            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
            httpRequest.Content = new ByteArrayContent(request.Audio.ToArray());
            httpRequest.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(
                string.IsNullOrWhiteSpace(request.ContentType) ? "application/octet-stream" : request.ContentType);

            using var response = await HttpClient.SendAsync(httpRequest, cancellationToken);
            var payload = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Workers AI transcription failed with HTTP {(int)response.StatusCode}.");
            }

            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.TryGetProperty("result", out var result) &&
                result.TryGetProperty("text", out var text) &&
                !string.IsNullOrWhiteSpace(text.GetString()))
            {
                var transcript = text.GetString()!;
                var providerEvidence = new AiProviderUsageEvidence(
                    ProviderName,
                    options.TranscriptionModel,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null);
                await recorder.CompleteAsync(
                    invocationId,
                    AiExecutionSource.Provider,
                    true,
                    vstMeter.CountText(transcript),
                    providerEvidence,
                    AiCacheObservation.None,
                    cancellationToken);
                return transcript;
            }

            throw new InvalidOperationException("Workers AI transcription response did not contain result.text.");
        }
        catch (Exception exception)
        {
            await recorder.FailAsync(
                invocationId,
                true,
                exception.GetType().Name,
                null,
                AiCacheObservation.None,
                CancellationToken.None);
            throw;
        }
    }
}
