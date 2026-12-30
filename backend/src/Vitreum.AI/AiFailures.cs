using System.ClientModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vitreum.AI;

public enum AiFailureCategory
{
    InvalidInput = 1,
    Unauthorized = 2,
    Conflict = 3,
    AllocationExhausted = 4,
    CapacityTransient = 5,
    RateLimited = 6,
    ProviderFailure = 7,
    InputCapacity = 8,
    OutputIncomplete = 9,
    UnknownWrite = 10,
    Internal = 11
}

public enum AiEffectCertainty
{
    NoEffect = 1,
    UnknownEffect = 2
}

public sealed record AiFailureClassification(
    AiFailureCategory Category,
    AiEffectCertainty EffectCertainty,
    string? Provider,
    int? NativeStatus,
    int? NativeCode,
    string? NativeSubcode,
    string? RequestId,
    string? RetryAfter,
    string Recovery)
{
    public bool IsQuotaExhausted => Category == AiFailureCategory.AllocationExhausted;
    public bool IsInputCapacity => Category == AiFailureCategory.InputCapacity;
    public bool IsOutputIncomplete => Category == AiFailureCategory.OutputIncomplete;
    public bool AllowsNativeCapacityRetry =>
        Category == AiFailureCategory.CapacityTransient && !string.IsNullOrWhiteSpace(RetryAfter);
}

public sealed class AiInputCapacityException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public static class AiFailureClassifier
{
    public const string UserMessage = "فعلاً یک مشکلی داریم، لطفاً چند دقیقه بعد مجدداً تلاش کنید";

    public static string? PublicMessageFor(string code) => code is
        "business.configuration_missing" or "business.rate_limited" or "business.quota_exhausted" or
        "business.capability_unavailable" or "business.invalid_model_response" or "business.input_capacity" or
        "business.output_incomplete" or "business.embedding_failed" or "business.transcription_failed" or
        "business.provider_unavailable" or "personalization.configuration_missing" or
        "calendar.provider_unavailable" or "social.provider_unavailable" or "social.provider_billing_required" or
        "social.provider_rate_limited" or "social.provider_not_configured" ? UserMessage : null;

    private static readonly Regex ContextLimitPattern = new(
        "context|maximum context|too many tokens|prompt is too long|input.*length|token limit|max_tokens|" +
        "context_length_exceeded|input capacity|capacity exceeded|context window",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static AiFailureClassification Classify(Exception exception, string? provider = null)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is AiInputCapacityException)
        {
            return new(
                AiFailureCategory.InputCapacity,
                AiEffectCertainty.NoEffect,
                provider,
                null,
                null,
                null,
                null,
                null,
                "compact_or_narrow");
        }

        if (exception is JsonException)
        {
            return new(
                AiFailureCategory.OutputIncomplete,
                AiEffectCertainty.NoEffect,
                provider,
                null,
                null,
                null,
                null,
                null,
                "none");
        }

        if (exception is ClientResultException clientException)
        {
            return ClassifyClientResult(clientException, provider);
        }

        if (exception is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return new(
                AiFailureCategory.ProviderFailure,
                AiEffectCertainty.NoEffect,
                provider,
                null,
                null,
                null,
                null,
                null,
                "retry_after_recovery");
        }

        if (exception is AiChatCapabilityException)
        {
            return new(
                AiFailureCategory.InvalidInput,
                AiEffectCertainty.NoEffect,
                provider,
                null,
                null,
                null,
                null,
                null,
                "configuration_or_input");
        }

        if (exception is OperationCanceledException)
        {
            return new(
                AiFailureCategory.Internal,
                AiEffectCertainty.NoEffect,
                provider,
                null,
                null,
                null,
                null,
                null,
                "cancelled");
        }

        return new(
            AiFailureCategory.Internal,
            AiEffectCertainty.NoEffect,
            provider,
            null,
            null,
            null,
            null,
            null,
            "ordinary_retry");
    }

    private static AiFailureClassification ClassifyClientResult(
        ClientResultException exception,
        string? provider)
    {
        var status = exception.Status;
        var body = TryReadBody(exception);
        var requestId = ExtractRequestId(exception);
        var retryAfter = ExtractRetryAfter(exception);
        return ClassifyResponse(
            provider,
            status,
            body,
            exception.Message,
            requestId,
            retryAfter);
    }

    internal static AiFailureClassification ClassifyResponse(
        string? provider,
        int status,
        string? body,
        string? message = null,
        string? requestId = null,
        string? retryAfter = null)
    {
        var native = ExtractNativeError(body);
        var cloudflareResponseFamily =
            string.Equals(provider, AiRuntimeOptions.CloudflareProvider, StringComparison.Ordinal) ||
            (provider is null && native.IsCloudflareEnvelope);

        AiFailureCategory category;
        var recovery = "ordinary_retry";
        if (cloudflareResponseFamily &&
            (native.Code is 3036 or 4006))
        {
            category = AiFailureCategory.AllocationExhausted;
            recovery = "owner_or_quota_recovery";
        }
        else if (cloudflareResponseFamily && native.Code == 3040)
        {
            category = AiFailureCategory.CapacityTransient;
            recovery = string.IsNullOrWhiteSpace(retryAfter) ? "native_recovery_trigger" : "native_retry_after";
        }
        else if (status == 402)
        {
            category = AiFailureCategory.AllocationExhausted;
            recovery = "owner_or_quota_recovery";
        }
        else if (status == 401 || status == 403)
        {
            category = AiFailureCategory.Unauthorized;
            recovery = "configuration_or_reconnect";
        }
        else if (status == 409)
        {
            category = AiFailureCategory.Conflict;
            recovery = "current_state_recovery";
        }
        else if (status == 429)
        {
            category = AiFailureCategory.RateLimited;
            recovery = string.IsNullOrWhiteSpace(retryAfter) ? "native_recovery_trigger" : "native_retry_after";
        }
        else if (status == 400 &&
                 ContextLimitPattern.IsMatch((message ?? string.Empty) + " " + (body ?? string.Empty)))
        {
            category = AiFailureCategory.InputCapacity;
            recovery = "compact_or_narrow";
        }
        else if (status == 400 &&
                 (native.Code is 400 or 422 || ContextLimitPattern.IsMatch(body ?? string.Empty)))
        {
            category = AiFailureCategory.InvalidInput;
            recovery = "configuration_or_input";
        }
        else if (status >= 500)
        {
            category = AiFailureCategory.ProviderFailure;
            recovery = string.IsNullOrWhiteSpace(retryAfter) ? "ordinary_retry" : "native_retry_after";
        }
        else
        {
            category = status switch
            {
                378 or 379 or 380 => AiFailureCategory.InputCapacity,
                413 => AiFailureCategory.InputCapacity,
                _ => AiFailureCategory.ProviderFailure
            };
            if (category == AiFailureCategory.InputCapacity)
            {
                recovery = "compact_or_narrow";
            }
        }

        return new(
            category,
            AiEffectCertainty.NoEffect,
            provider,
            status,
            native.Code,
            native.Subcode,
            requestId,
            retryAfter,
            recovery);
    }

    private static string TryReadBody(ClientResultException exception)
    {
        try
        {
            return exception.GetRawResponse()?.Content?.ToString() ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static (int? Code, string? Subcode, bool IsCloudflareEnvelope) ExtractNativeError(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return (null, null, false);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var isCloudflareEnvelope = document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("success", out _) &&
                document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array;
            var native = ExtractFromElement(document.RootElement, depth: 0);
            return (native.Code, native.Subcode, isCloudflareEnvelope);
        }
        catch (JsonException)
        {
            return (null, null, false);
        }
    }

    private static (int? Code, string? Subcode) ExtractFromElement(JsonElement element, int depth)
    {
        if (depth > 4)
        {
            return (null, null);
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("code", out var codeElement) &&
                TryReadInt(codeElement, out var code))
            {
                return (code, null);
            }

            if (element.TryGetProperty("code", out var textCode) &&
                textCode.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(textCode.GetString()))
            {
                return (null, textCode.GetString());
            }

            if (element.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in errors.EnumerateArray())
                {
                    var nested = ExtractFromElement(item, depth + 1);
                    if (nested.Code is not null || nested.Subcode is not null)
                    {
                        return nested;
                    }
                }
            }

            foreach (var propertyName in new[] { "error", "details", "metadata" })
            {
                if (element.TryGetProperty(propertyName, out var nested) &&
                    nested.ValueKind == JsonValueKind.Object)
                {
                    var found = ExtractFromElement(nested, depth + 1);
                    if (found.Code is not null || found.Subcode is not null)
                    {
                        return found;
                    }
                }
            }
        }

        return (null, null);
    }

    private static bool TryReadInt(JsonElement element, out int value)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String &&
            int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static string? ExtractRequestId(ClientResultException exception)
    {
        try
        {
            var headers = exception.GetRawResponse()?.Headers;
            if (headers is null)
            {
                return null;
            }

            foreach (var name in new[] { "x-request-id", "request-id", "x-amzn-requestid", "cf-ray" })
            {
                if (headers.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }
        }
        catch (Exception)
        {
            return null;
        }

        return null;
    }

    private static string? ExtractRetryAfter(ClientResultException exception)
    {
        try
        {
            var headers = exception.GetRawResponse()?.Headers;
            return headers is not null && headers.TryGetValue("Retry-After", out var value) &&
                   !string.IsNullOrWhiteSpace(value)
                ? value.Trim()
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
