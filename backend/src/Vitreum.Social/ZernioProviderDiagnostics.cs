using System.Text.Json;

namespace Vitreum.Social;

internal static class ZernioProviderDiagnostics
{
    private const string Redacted = "[REDACTED]";

    internal static JsonElement? Sanitize(JsonElement? providerError)
    {
        if (providerError is null)
        {
            return null;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteSanitized(writer, providerError.Value);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    internal static string? ReadScalar(JsonElement? value, params string[] propertyNames)
    {
        if (value is null || value.Value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in value.Value.EnumerateObject())
        {
            if (!propertyNames.Any(
                    candidate => string.Equals(
                        property.Name,
                        candidate,
                        StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            return property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False =>
                    property.Value.GetRawText(),
                _ => null
            };
        }

        return null;
    }

    internal static SocialProviderException ToSocial(
        ZernioGatewayException exception,
        bool refusedBeforeExecution = false)
    {
        var details = new ProviderErrorDetails(
            exception.Code,
            exception.ProviderRequestId,
            exception.RetryAfter,
            refusedBeforeExecution,
            exception.StatusCode is { } statusCode ? (int)statusCode : null,
            exception.ProviderCode,
            exception.ProviderSubcode,
            exception.ProviderType,
            exception.ProviderMessage,
            exception.Retryable,
            exception.OperationId,
            exception.ProviderError);

        var social = new SocialProviderException(exception.Code, details);
        Attach(social, details);
        return social;
    }

    internal static void Attach(Exception target, ProviderErrorDetails details)
    {
        Put(target, "provider.neutral_code", details.Code);
        Put(target, "provider.http_status", details.HttpStatusCode);
        Put(target, "provider.code", details.ProviderCode);
        Put(target, "provider.subcode", details.ProviderSubcode);
        Put(target, "provider.type", details.ProviderType);
        Put(target, "provider.message", details.ProviderMessage);
        Put(target, "provider.request_id", details.RequestId);
        Put(target, "provider.retryable", details.Retryable);
        Put(
            target,
            "provider.retry_after_ms",
            details.RetryAfter?.TotalMilliseconds);
        Put(target, "provider.refused_before_execution", details.RefusedBeforeExecution);
        Put(target, "provider.operation_id", details.OperationId);
        if (details.ProviderError is { } providerError)
        {
            Put(target, "provider.error", providerError.GetRawText());
        }
    }

    private static void Put(Exception target, string key, object? value)
    {
        if (value is not null)
        {
            target.Data[key] = value;
        }
    }

    private static void WriteSanitized(Utf8JsonWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in value.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    if (IsSensitive(property.Name))
                    {
                        writer.WriteStringValue(Redacted);
                    }
                    else
                    {
                        WriteSanitized(writer, property.Value);
                    }
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in value.EnumerateArray())
                {
                    WriteSanitized(writer, item);
                }
                writer.WriteEndArray();
                break;
            default:
                value.WriteTo(writer);
                break;
        }
    }

    private static bool IsSensitive(string propertyName)
    {
        var normalized = new string(
            propertyName
                .Where(char.IsLetterOrDigit)
                .Select(char.ToLowerInvariant)
                .ToArray());

        return normalized is "token" or "authorization" or "apikey" or "password" or "cookie" or "setcookie" or "clientsecret"
            || normalized.Contains("accesstoken", StringComparison.Ordinal)
            || normalized.Contains("refreshtoken", StringComparison.Ordinal)
            || normalized.Contains("clientsecret", StringComparison.Ordinal)
            || normalized.EndsWith("secret", StringComparison.Ordinal);
    }
}
