using System.Net.Http.Headers;
using System.Text.Json;

namespace Vitreum.AI;

public interface IAiTranscriptionService
{
    Task<string> TranscribeAsync(
        ReadOnlyMemory<byte> audio,
        string contentType,
        CancellationToken cancellationToken = default);
}

internal sealed class CloudflareWorkersTranscriptionService(
    AiRuntimeOptions options) : IAiTranscriptionService
{
    private static readonly HttpClient HttpClient = new();
    public async Task<string> TranscribeAsync(
        ReadOnlyMemory<byte> audio,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (audio.IsEmpty)
        {
            throw new ArgumentException("Audio payload is required.", nameof(audio));
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            options.RunEndpoint(options.TranscriptionModel));

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
        request.Content = new ByteArrayContent(audio.ToArray());
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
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
            return text.GetString()!;
        }

        throw new InvalidOperationException("Workers AI transcription response did not contain result.text.");
    }
}
