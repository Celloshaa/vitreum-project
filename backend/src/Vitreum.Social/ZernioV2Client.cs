using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Vitreum.Social;

internal sealed record ZernioV2Contract(
    string BaseUrl,
    string? ApiKey,
    string InstagramLoginMethod,
    string? ConnectDomainHost,
    ZernioConnectionBranding Branding)
{
    internal TimeSpan HttpTimeout { get; init; } = TimeSpan.FromSeconds(30);

    internal static ZernioV2Contract FromConfiguration(IConfiguration configuration)
    {
        var baseUrl = (configuration["ZERNIO_API_BASE"] ?? "https://api.zernio.com/v2").TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) ||
            !string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("ZERNIO_API_BASE must be an absolute HTTPS URL.");
        }

        var loginMethod = (configuration["ZERNIO_INSTAGRAM_LOGIN_METHOD"] ?? "instagram_login")
            .Trim()
            .ToLowerInvariant();
        if (loginMethod is not ("instagram_login" or "facebook_login"))
        {
            throw new InvalidOperationException(
                "ZERNIO_INSTAGRAM_LOGIN_METHOD must be instagram_login or facebook_login.");
        }

        if (NullIfBlank(configuration["ZERNIO_INSTAGRAM_OAUTH_APP_ID"]) is not null)
        {
            throw new InvalidOperationException(
                "ZERNIO_INSTAGRAM_OAUTH_APP_ID is not permitted by the current Vitreum product connection policy. " +
                "The product flow uses Zernio's managed OAuth app; custom provider OAuth apps remain available through Zernio administration.");
        }

        return new ZernioV2Contract(
            baseUrl,
            NullIfBlank(configuration["ZERNIO_API_KEY"]),
            loginMethod,
            ReadHostname(configuration, "ZERNIO_CONNECT_DOMAIN"),
            ZernioConnectionBranding.FromConfiguration(configuration))
        {
            HttpTimeout = HttpTimeoutConfiguration.ReadPositiveSeconds(
                configuration,
                "ZERNIO_HTTP_TIMEOUT_SECONDS",
                30)
        };
    }

    private static string? ReadHostname(IConfiguration configuration, string key)
    {
        var value = NullIfBlank(configuration[key]);
        if (value is null)
        {
            return null;
        }

        var host = value.TrimEnd('.').ToLowerInvariant();
        if (host.Contains("://", StringComparison.Ordinal) ||
            Uri.CheckHostName(host) != UriHostNameType.Dns)
        {
            throw new InvalidOperationException(
                $"{key} must be a DNS hostname such as connect.example.com, not a URL.");
        }

        return host;
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal sealed record ZernioConnectionBranding(
    bool ShowByDefault,
    string BrandName,
    string? LogoUrl,
    string Heading,
    string TrustLine,
    string ConsentLine,
    string StatusLine,
    string ButtonLabel,
    string SuccessHeading,
    string SuccessBody,
    string ErrorHeading,
    string ErrorBody,
    string? PrimaryColor,
    string? AccentColor,
    string? PageColor,
    string? CardColor,
    string? TextColor,
    string? TermsUrl,
    string? PrivacyUrl)
{
    internal static ZernioConnectionBranding FromConfiguration(IConfiguration configuration)
    {
        return new ZernioConnectionBranding(
            ParseBoolean(configuration["ZERNIO_CONNECT_SHOW_WELCOME"], defaultValue: false),
            Read(configuration, "ZERNIO_CONNECT_BRAND_NAME", "Vitreum"),
            ReadHttpsUrl(configuration, "ZERNIO_CONNECT_LOGO_URL"),
            Read(configuration, "ZERNIO_CONNECT_HEADING", "Connect Instagram to Vitreum"),
            Read(configuration, "ZERNIO_CONNECT_TRUST_LINE", "Securely connect your professional Instagram account."),
            Read(configuration, "ZERNIO_CONNECT_CONSENT_LINE", "Vitreum never receives your Instagram password."),
            Read(configuration, "ZERNIO_CONNECT_STATUS_LINE", "Continue to Instagram or Facebook to approve access."),
            Read(configuration, "ZERNIO_CONNECT_BUTTON_LABEL", "Connect Instagram"),
            Read(configuration, "ZERNIO_CONNECT_SUCCESS_HEADING", "Instagram connected"),
            Read(configuration, "ZERNIO_CONNECT_SUCCESS_BODY", "Return to Vitreum to continue."),
            Read(configuration, "ZERNIO_CONNECT_ERROR_HEADING", "Instagram connection failed"),
            Read(configuration, "ZERNIO_CONNECT_ERROR_BODY", "Return to Vitreum and try again."),
            ReadHex(configuration, "ZERNIO_CONNECT_PRIMARY_COLOR"),
            ReadHex(configuration, "ZERNIO_CONNECT_ACCENT_COLOR"),
            ReadHex(configuration, "ZERNIO_CONNECT_PAGE_COLOR"),
            ReadHex(configuration, "ZERNIO_CONNECT_CARD_COLOR"),
            ReadHex(configuration, "ZERNIO_CONNECT_TEXT_COLOR"),
            ReadHttpsUrl(configuration, "ZERNIO_CONNECT_TERMS_URL"),
            ReadHttpsUrl(configuration, "ZERNIO_CONNECT_PRIVACY_URL"));
    }

    private static string Read(IConfiguration configuration, string key, string fallback) =>
        string.IsNullOrWhiteSpace(configuration[key]) ? fallback : configuration[key]!.Trim();

    private static bool ParseBoolean(string? value, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return bool.TryParse(value, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"Invalid boolean configuration value: {value}");
    }

    private static string? ReadHttpsUrl(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"{key} must be an absolute HTTPS URL.");
        }

        return uri.AbsoluteUri;
    }

    private static string? ReadHex(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        value = value.Trim();
        if (value.Length != 7 || value[0] != '#' ||
            !value[1..].All(static c => Uri.IsHexDigit(c)))
        {
            throw new InvalidOperationException($"{key} must be a #RRGGBB color.");
        }

        return value.ToUpperInvariant();
    }
}

internal sealed record ZernioCsvExport(byte[] Content, bool Truncated) : IInstagramProviderPayload;

internal sealed class ZernioV2Client
{
    internal const string HttpClientName = "ZernioV2";

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ZernioV2Contract _contract;

    private readonly SocialRequestBudget? _budget;

    public ZernioV2Client(IHttpClientFactory httpClientFactory, ZernioV2Contract contract, SocialRequestBudget? budget = null)
    {
        _httpClientFactory = httpClientFactory;
        _contract = contract;
        _budget = budget;
    }

    internal T Send<T>(
        HttpMethod method,
        string relativePath,
        string operationId,
        object? body = null,
        string? idempotencyKey = null,
        string? expectedVersion = null)
    {
        SocialProviderCallContext.RequestId = null;
        RequireConfigured();
        _budget?.Acquire(SocialProviderCallContext.TenantId, ZernioOperationCosts.Get(operationId), DateTimeOffset.UtcNow);

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(method, $"{_contract.BaseUrl}{relativePath}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _contract.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(typeof(T) == typeof(ZernioCsvExport) ? "text/csv" : "application/json"));
        request.Headers.TryAddWithoutValidation("User-Agent", "Vitreum-Zernio-v2/1.0");
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        if (expectedVersion is not null)
        {
            if (string.IsNullOrWhiteSpace(expectedVersion) || expectedVersion.Length > 255 || expectedVersion.Any(char.IsControl))
                throw new ArgumentException("Invalid provider automation version.");
            // Zernio versions are opaque strings, not necessarily quoted HTTP entity tags.
            request.Headers.TryAddWithoutValidation("If-Match", expectedVersion);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        HttpResponseMessage response;
        try
        {
            response = client.Send(request, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (HttpRequestException exception)
        {
            throw new ZernioGatewayException(
                "provider_unavailable",
                providerCode: "network_error",
                retryable: true,
                innerException: exception);
        }
        catch (TaskCanceledException exception)
        {
            throw new ZernioGatewayException(
                "provider_unavailable",
                providerCode: "timeout",
                retryable: true,
                innerException: exception);
        }

        using (response)
        {
            _budget?.Observe(response.Headers, DateTimeOffset.UtcNow);
            SocialProviderCallContext.RequestId = response.Headers.TryGetValues("X-Request-Id", out var requestIds) ? requestIds.FirstOrDefault() : response.Headers.TryGetValues("Request-Id", out var requestIdFallback) ? requestIdFallback.FirstOrDefault() : null;
            if (response.IsSuccessStatusCode && typeof(T) == typeof(ZernioCsvExport))
            {
                if (response.Content.Headers.ContentType?.MediaType != "text/csv")
                    throw new ZernioGatewayException("provider_contract", providerCode: "invalid_export_content_type");
                var bytes = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                var truncated = response.Headers.TryGetValues("X-Export-Truncated", out var flags) && flags.Contains("1");
                return (T)(object)new ZernioCsvExport(bytes, truncated);
            }
            var payload = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode)
            {
                throw Translate(response.StatusCode, payload, operationId, response.Headers);
            }

            if (typeof(T) == typeof(ZernioNoContent))
            {
                return (T)(object)new ZernioNoContent();
            }

            if (string.IsNullOrWhiteSpace(payload) && typeof(T) == typeof(JsonElement)) return (T)(object)default(JsonElement);
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new ZernioGatewayException("provider_contract", providerCode: "empty_response");
            }

            try
            {
                return JsonSerializer.Deserialize<T>(payload, JsonOptions)
                    ?? throw new ZernioGatewayException("provider_contract", providerCode: "invalid_response");
            }
            catch (JsonException exception)
            {
                throw new ZernioGatewayException(
                    "provider_contract",
                    providerCode: "invalid_response",
                    innerException: exception);
            }
        }
    }

    internal T? TryGet<T>(string relativePath, string operationId) where T : class
    {
        try
        {
            return Send<T>(HttpMethod.Get, relativePath, operationId);
        }
        catch (ZernioGatewayException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    internal void SendNoContent(
        HttpMethod method,
        string relativePath,
        string operationId,
        object? body = null,
        string? idempotencyKey = null)
    {
        _ = Send<ZernioNoContent>(method, relativePath, operationId, body, idempotencyKey);
    }

    private void RequireConfigured()
    {
        if (string.IsNullOrWhiteSpace(_contract.ApiKey))
        {
            throw new ZernioGatewayException("provider_not_configured");
        }
    }

    private static ZernioGatewayException Translate(
        HttpStatusCode statusCode,
        string payload,
        string operationId, System.Net.Http.Headers.HttpResponseHeaders headers)
    {
        ZernioErrorEnvelope? envelope = null;
        try
        {
            envelope = JsonSerializer.Deserialize<ZernioErrorEnvelope>(payload, JsonOptions);
        }
        catch (JsonException)
        {
            // Keep the typed fallback below. Never include the raw provider body in the exception.
        }

        var providerCode = envelope?.Error?.Code;
        var code = statusCode switch
        {
            HttpStatusCode.PaymentRequired => "provider_billing_required",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "provider_credentials_invalid",
            HttpStatusCode.NotFound => "provider_not_found",
            HttpStatusCode.Conflict => "provider_conflict",
            (HttpStatusCode)429 => "provider_rate_limited",
            _ when (int)statusCode >= 500 => "provider_unavailable",
            _ => "provider_rejected"
        };

        var providerError = ZernioProviderDiagnostics.Sanitize(
            envelope?.Error?.ProviderError);
        var providerSubcode = ZernioProviderDiagnostics.ReadScalar(
            providerError,
            "subcode",
            "error_subcode",
            "errorSubcode");
        var providerType = envelope?.Error?.Type
            ?? ZernioProviderDiagnostics.ReadScalar(
                providerError,
                "type",
                "error");
        var providerMessage = envelope?.Error?.Message
            ?? ZernioProviderDiagnostics.ReadScalar(
                providerError,
                "message");

        return new ZernioGatewayException(
            code,
            statusCode,
            providerCode,
            envelope?.Error?.RequestId ?? (headers.TryGetValues("X-Request-Id", out var ids) ? ids.FirstOrDefault() : headers.TryGetValues("Request-Id", out var fallbackIds) ? fallbackIds.FirstOrDefault() : null),
            envelope?.Error?.Retryable ?? false,
            providerError,
            operationId: operationId,
            retryAfter: headers.RetryAfter?.Delta ?? (headers.RetryAfter?.Date - DateTimeOffset.UtcNow),
            providerSubcode: providerSubcode,
            providerType: providerType,
            providerMessage: providerMessage);
    }

    private sealed record ZernioErrorEnvelope(ZernioError? Error);

    private sealed record ZernioError(
        string? Code,
        string? Type,
        string? Message,
        bool Retryable,
        string? RequestId,
        JsonElement? ProviderError);

    internal sealed record ZernioNoContent;
}
