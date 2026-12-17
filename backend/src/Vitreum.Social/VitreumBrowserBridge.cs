using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Vitreum.Social;

internal static class HttpTimeoutConfiguration
{
    internal static TimeSpan ReadPositiveSeconds(
        IConfiguration configuration,
        string key,
        int fallbackSeconds)
    {
        var raw = (configuration[key] ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return TimeSpan.FromSeconds(fallbackSeconds);
        }

        if (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            seconds <= 0 ||
            seconds > (long)TimeSpan.MaxValue.TotalSeconds)
        {
            throw new InvalidOperationException(
                $"{key} must be a positive integer number of seconds.");
        }

        return TimeSpan.FromSeconds(seconds);
    }
}

internal sealed record VitreumBrowserBridgeContract(Uri? BaseUri, string? Secret)
{
    internal TimeSpan HttpTimeout { get; init; } = TimeSpan.FromSeconds(45);

    internal bool IsConfigured => BaseUri is not null && !string.IsNullOrWhiteSpace(Secret);

    internal static VitreumBrowserBridgeContract FromConfiguration(IConfiguration configuration)
    {
        var baseUrl = (configuration["VITREUM_BROWSER_BRIDGE_BASE_URL"] ?? string.Empty).Trim();
        var secret = (configuration["VITREUM_BROWSER_BRIDGE_SECRET"] ?? string.Empty).Trim();
        var httpTimeout = HttpTimeoutConfiguration.ReadPositiveSeconds(
            configuration,
            "VITREUM_BROWSER_BRIDGE_TIMEOUT_SECONDS",
            45);

        if (baseUrl.Length == 0 && secret.Length == 0)
        {
            return new VitreumBrowserBridgeContract(null, null)
            {
                HttpTimeout = httpTimeout
            };
        }

        if (baseUrl.Length == 0 || secret.Length == 0)
        {
            throw new InvalidOperationException(
                "VITREUM_BROWSER_BRIDGE_BASE_URL and VITREUM_BROWSER_BRIDGE_SECRET must be configured together.");
        }

        if (!Uri.TryCreate($"{baseUrl.TrimEnd('/')}/", UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !uri.IsLoopback ||
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidOperationException(
                "VITREUM_BROWSER_BRIDGE_BASE_URL must be an absolute loopback HTTP(S) URL without credentials.");
        }

        return new VitreumBrowserBridgeContract(uri, secret)
        {
            HttpTimeout = httpTimeout
        };
    }
}

internal sealed class VitreumBrowserBridgeException : Exception
{
    internal VitreumBrowserBridgeException(string code)
        : base(code)
    {
        Code = code;
    }

    internal string Code { get; }
}

internal interface IVitreumBrowserBridge
{
    Task<VitreumBrowserBridgeStatus> StartAsync(
        string profileId,
        string expectedUsername,
        string expectedPlatformUserId,
        int width,
        int height,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default);

    Task<VitreumBrowserBridgeStatus> SetVisibilityAsync(
        string profileId,
        string expectedPlatformUserId,
        string visibility,
        CancellationToken cancellationToken = default);
}

internal sealed class HttpVitreumBrowserBridge : IVitreumBrowserBridge
{
    private const string SecretHeader = "X-Vitreum-Browser-Bridge-Secret";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly VitreumBrowserBridgeContract _contract;

    public HttpVitreumBrowserBridge(
        HttpClient http,
        VitreumBrowserBridgeContract contract)
    {
        _http = http;
        _contract = contract;
    }

    public Task<VitreumBrowserBridgeStatus> StartAsync(
        string profileId,
        string expectedUsername,
        string expectedPlatformUserId,
        int width,
        int height,
        CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(HttpMethod.Post, "v1/browser/start");
        request.Content = JsonContent.Create(
            new VitreumBrowserBridgeStart(profileId, expectedUsername, expectedPlatformUserId, width, height),
            options: JsonOptions);
        return SendStatusAsync(request, cancellationToken);
    }

    public Task<VitreumBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        return SendStatusAsync(
            CreateRequest(
                HttpMethod.Get,
                $"v1/browser/{Uri.EscapeDataString(profileId)}/status" +
                $"?expectedPlatformUserId={Uri.EscapeDataString(expectedPlatformUserId)}"),
            cancellationToken);
    }

    public Task<VitreumBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        return SendStatusAsync(
            CreateRequest(
                HttpMethod.Post,
                $"v1/browser/{Uri.EscapeDataString(profileId)}/stop"),
            cancellationToken);
    }

    public Task<VitreumBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            $"v1/browser/{Uri.EscapeDataString(profileId)}/disconnect");
        request.Content = JsonContent.Create(
            new VitreumBrowserBridgeDisconnect(expectedPlatformUserId),
            options: JsonOptions);
        return SendStatusAsync(request, cancellationToken);
    }

    public Task<VitreumBrowserBridgeStatus> SetVisibilityAsync(
        string profileId,
        string expectedPlatformUserId,
        string visibility,
        CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            $"v1/browser/{Uri.EscapeDataString(profileId)}/visibility");
        request.Content = JsonContent.Create(
            new VitreumBrowserBridgeVisibility(expectedPlatformUserId, visibility),
            options: JsonOptions);
        return SendStatusAsync(request, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        if (!_contract.IsConfigured || _contract.BaseUri is null || _contract.Secret is null)
        {
            throw new VitreumBrowserBridgeException("bridge_unconfigured");
        }

        var request = new HttpRequestMessage(method, new Uri(_contract.BaseUri, path));
        request.Headers.Add(SecretHeader, _contract.Secret);
        return request;
    }

    private async Task<VitreumBrowserBridgeStatus> SendStatusAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using (request)
        using (var response = await _http.SendAsync(request, cancellationToken))
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateExceptionAsync(response, cancellationToken);
            }

            return await response.Content.ReadFromJsonAsync<VitreumBrowserBridgeStatus>(
                JsonOptions,
                cancellationToken)
                ?? throw new VitreumBrowserBridgeException("bridge_empty_response");
        }
    }

    private static async Task<VitreumBrowserBridgeException> CreateExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var code = $"http_{(int)response.StatusCode}";
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("detail", out var detail) &&
                detail.ValueKind == JsonValueKind.Object &&
                detail.TryGetProperty("code", out var value) &&
                value.ValueKind == JsonValueKind.String)
            {
                code = value.GetString() ?? code;
            }
        }
        catch (JsonException)
        {
            // Do not surface or log bridge response bodies.
        }

        return new VitreumBrowserBridgeException(code);
    }
}
