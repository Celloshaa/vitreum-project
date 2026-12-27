using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Vitreum.AI;

internal interface IOpenRouterGenerationUsageClient
{
    Task<long?> ReadNativePromptTokensAsync(
        string responseId,
        CancellationToken cancellationToken = default);
}

internal sealed class OpenRouterGenerationUsageClient(
    IHttpClientFactory httpClientFactory,
    AiRuntimeOptions options,
    ILogger<OpenRouterGenerationUsageClient> logger) : IOpenRouterGenerationUsageClient
{
    internal const string HttpClientName = "openrouter";

    private static readonly Action<ILogger, string, int?, string?, Exception?> LogGenerationUsageFailed =
        LoggerMessage.Define<string, int?, string?>(
            LogLevel.Warning,
            new EventId(2001, nameof(LogGenerationUsageFailed)),
            "OpenRouter generation usage read failed for response {ResponseId} with HTTP {Status} and native code {NativeCode}.");

    public async Task<long?> ReadNativePromptTokensAsync(
        string responseId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(responseId) ||
            string.IsNullOrWhiteSpace(options.OpenRouterApiKey))
        {
            return null;
        }

        var uri = new Uri(
            options.OpenRouterGenerationEndpoint.AbsoluteUri +
            "?id=" + Uri.EscapeDataString(responseId.Trim()));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.OpenRouterApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                LogGenerationUsageFailed(
                    logger,
                    responseId,
                    (int)response.StatusCode,
                    null,
                    null);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Object ||
                !data.TryGetProperty("native_tokens_prompt", out var promptElement))
            {
                LogGenerationUsageFailed(logger, responseId, (int)response.StatusCode, "usage_missing", null);
                return null;
            }

            if (promptElement.ValueKind == JsonValueKind.Number &&
                promptElement.TryGetInt64(out var numeric) && numeric >= 0)
            {
                return numeric;
            }

            if (promptElement.ValueKind == JsonValueKind.String &&
                long.TryParse(promptElement.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                parsed >= 0)
            {
                return parsed;
            }

            LogGenerationUsageFailed(logger, responseId, (int)response.StatusCode, "usage_invalid", null);
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogGenerationUsageFailed(
                logger,
                responseId,
                null,
                exception.GetType().Name,
                null);
            return null;
        }
    }
}
