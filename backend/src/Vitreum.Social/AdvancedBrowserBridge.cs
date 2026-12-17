using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Vitreum.Social;

internal sealed record AdvancedBrowserBridgeContract(Uri? BaseUri, string? Secret)
{
    internal bool IsConfigured => BaseUri is not null && !string.IsNullOrWhiteSpace(Secret);

    internal static AdvancedBrowserBridgeContract FromConfiguration(IConfiguration configuration)
    {
        var baseUrl = (configuration["VITREUM_BROWSER_BRIDGE_BASE_URL"] ?? string.Empty).Trim();
        var secret = (configuration["VITREUM_BROWSER_BRIDGE_SECRET"] ?? string.Empty).Trim();

        if (baseUrl.Length == 0 && secret.Length == 0)
        {
            return new AdvancedBrowserBridgeContract(null, null);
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

        return new AdvancedBrowserBridgeContract(uri, secret);
    }
}

internal sealed class AdvancedBrowserBridgeException : Exception
{
    internal AdvancedBrowserBridgeException(string code, HttpStatusCode? statusCode = null)
        : base(code)
    {
        Code = code;
        StatusCode = statusCode;
    }

    internal string Code { get; }

    internal HttpStatusCode? StatusCode { get; }
}

internal interface IAdvancedBrowserBridge
{
    Task<AdvancedBrowserBridgeStatus> StartAsync(
        string profileId,
        string expectedUsername,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default);

    Task<AdvancedBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default);

    Task<byte[]> GetFrameAsync(
        string profileId,
        CancellationToken cancellationToken = default);

    Task CopyStreamAsync(
        string profileId,
        Stream destination,
        CancellationToken cancellationToken = default);
    Task<AdvancedBrowserBridgeStatus> SendInputAsync(
        string profileId,
        AdvancedViewerInput input,
        CancellationToken cancellationToken = default);

    Task<AdvancedBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default);

    Task<AdvancedBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default);
}

internal sealed class HttpAdvancedBrowserBridge : IAdvancedBrowserBridge
{
    private const string SecretHeader = "X-Vitreum-Browser-Bridge-Secret";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly AdvancedBrowserBridgeContract _contract;

    public HttpAdvancedBrowserBridge(
        HttpClient http,
        AdvancedBrowserBridgeContract contract)
    {
        _http = http;
        _contract = contract;
    }

    public Task<AdvancedBrowserBridgeStatus> StartAsync(
        string profileId,
        string expectedUsername,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(HttpMethod.Post, "v1/viewer/start");
        request.Content = JsonContent.Create(
            new AdvancedBrowserBridgeStart(profileId, expectedUsername, expectedPlatformUserId),
            options: JsonOptions);
        return SendStatusAsync(request, cancellationToken);
    }

    public Task<AdvancedBrowserBridgeStatus> GetStatusAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        return SendStatusAsync(
            CreateRequest(
                HttpMethod.Get,
                $"v1/viewer/{Uri.EscapeDataString(profileId)}/status" +
                $"?expectedPlatformUserId={Uri.EscapeDataString(expectedPlatformUserId)}"),
            cancellationToken);
    }

    public async Task<byte[]> GetFrameAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            $"v1/viewer/{Uri.EscapeDataString(profileId)}/frame");
        using var response = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync(response, cancellationToken);
        }

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public async Task CopyStreamAsync(
        string profileId,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            $"v1/viewer/{Uri.EscapeDataString(profileId)}/stream");
        using var response = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync(response, cancellationToken);
        }

        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    public Task<AdvancedBrowserBridgeStatus> SendInputAsync(
        string profileId,
        AdvancedViewerInput input,
        CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            $"v1/viewer/{Uri.EscapeDataString(profileId)}/input");
        request.Content = JsonContent.Create(input, options: JsonOptions);
        return SendStatusAsync(request, cancellationToken);
    }

    public Task<AdvancedBrowserBridgeStatus> StopAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        return SendStatusAsync(
            CreateRequest(
                HttpMethod.Post,
                $"v1/viewer/{Uri.EscapeDataString(profileId)}/stop"),
            cancellationToken);
    }

    public Task<AdvancedBrowserBridgeStatus> DisconnectAsync(
        string profileId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            $"v1/viewer/{Uri.EscapeDataString(profileId)}/disconnect");
        request.Content = JsonContent.Create(
            new AdvancedBrowserBridgeDisconnect(expectedPlatformUserId),
            options: JsonOptions);
        return SendStatusAsync(request, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        if (!_contract.IsConfigured || _contract.BaseUri is null || _contract.Secret is null)
        {
            throw new AdvancedBrowserBridgeException("bridge_unconfigured");
        }

        var request = new HttpRequestMessage(method, new Uri(_contract.BaseUri, path));
        request.Headers.Add(SecretHeader, _contract.Secret);
        return request;
    }

    private async Task<AdvancedBrowserBridgeStatus> SendStatusAsync(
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

            return await response.Content.ReadFromJsonAsync<AdvancedBrowserBridgeStatus>(
                JsonOptions,
                cancellationToken)
                ?? throw new AdvancedBrowserBridgeException("bridge_empty_response");
        }
    }

    private static async Task<AdvancedBrowserBridgeException> CreateExceptionAsync(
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

        return new AdvancedBrowserBridgeException(code, response.StatusCode);
    }
}
