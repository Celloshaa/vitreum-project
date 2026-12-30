using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Vitreum.AI;

internal sealed record OpenRouterGenerationUsage(
    long? PromptTokens,
    long? CompletionTokens,
    long? CachedTokens,
    long? ReasoningTokens,
    decimal? Cost);

internal interface IOpenRouterGenerationUsageClient
{
    Task<OpenRouterGenerationUsage?> ReadNativeUsageAsync(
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

    public async Task<OpenRouterGenerationUsage?> ReadNativeUsageAsync(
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
            if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            {
                LogGenerationUsageFailed(logger, responseId, (int)response.StatusCode, "usage_missing", null);
                return null;
            }

            var prompt = ReadNullableLong(data, "native_tokens_prompt");
            var completion = ReadNullableLong(data, "native_tokens_completion");
            var cached = ReadNullableLong(data, "native_tokens_cached");
            var reasoning = ReadNullableLong(data, "native_tokens_reasoning");
            var cost = ReadNullableDecimal(data, "total_cost");
            if (prompt is null && completion is null && cached is null && reasoning is null && cost is null)
            {
                LogGenerationUsageFailed(logger, responseId, (int)response.StatusCode, "usage_missing", null);
                return null;
            }

            return new OpenRouterGenerationUsage(prompt, completion, cached, reasoning, cost);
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

    private static long? ReadNullableLong(JsonElement data, string property)
    {
        if (!data.TryGetProperty(property, out var element))
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var numeric) && numeric >= 0)
        {
            return numeric;
        }

        return element.ValueKind == JsonValueKind.String &&
            long.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
            parsed >= 0
            ? parsed
            : null;
    }

    private static decimal? ReadNullableDecimal(JsonElement data, string property)
    {
        if (!data.TryGetProperty(property, out var element))
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var numeric) && numeric >= 0)
        {
            return numeric;
        }

        return element.ValueKind == JsonValueKind.String &&
            decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) &&
            parsed >= 0
            ? parsed
            : null;
    }
}
