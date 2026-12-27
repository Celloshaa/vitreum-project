using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Vitreum.Social;

internal interface IVitreumBrowserProjectionGateway
{
    Task<string> StartAsync(
        int debuggingPort,
        string targetId,
        string profileId,
        string mode,
        VitreumBrowserDeviceProfile? deviceProfile = null,
        string correlationId = "",
        CancellationToken cancellationToken = default);

    Task NavigateAsync(
        string projectionPath,
        string url,
        CancellationToken cancellationToken = default);

    Task StopAsync(
        string? projectionPath = null,
        CancellationToken cancellationToken = default);
}

internal sealed class VitreumBrowserProjectionGateway : IVitreumBrowserProjectionGateway
{
    private const string SecretHeader = "X-Vitreum-Browser-Bridge-Secret";
    private static readonly HttpClient SharedHttp = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _secret;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _navigationTimeout;

    internal VitreumBrowserProjectionGateway(
        string baseUrl,
        string secret,
        TimeSpan? timeout = null,
        TimeSpan? navigationTimeout = null)
        : this(SharedHttp, baseUrl, secret, timeout, navigationTimeout)
    {
    }

    internal VitreumBrowserProjectionGateway(
        HttpClient http,
        string baseUrl,
        string secret,
        TimeSpan? timeout = null,
        TimeSpan? navigationTimeout = null)
    {
        _http = http;
        _baseUrl = baseUrl.TrimEnd('/');
        _secret = secret;
        _timeout = timeout ?? TimeSpan.FromSeconds(12);
        _navigationTimeout = navigationTimeout ?? TimeSpan.FromSeconds(24);
        if (_timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "timeout must be positive");
        }

        if (_navigationTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(navigationTimeout), "navigation_timeout must be positive");
        }
    }

    public async Task<string> StartAsync(
        int debuggingPort,
        string targetId,
        string profileId,
        string mode,
        VitreumBrowserDeviceProfile? deviceProfile = null,
        string correlationId = "",
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["debuggingPort"] = debuggingPort,
            ["targetId"] = targetId,
            ["profileId"] = profileId,
            ["mode"] = mode,
        };
        if (deviceProfile is not null)
        {
            payload["deviceProfile"] = deviceProfile;
        }

        if (correlationId.Length > 0)
        {
            payload["correlationId"] = correlationId;
        }

        using var document = await RequestAsync("/internal/start", payload, _timeout, cancellationToken)
            .ConfigureAwait(false);
        var projectionPath = string.Empty;
        if (document.RootElement.TryGetProperty("projectionPath", out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            projectionPath = (value.GetString() ?? string.Empty).Trim();
        }

        if (!projectionPath.StartsWith("/vitreum-browser-projection/", StringComparison.Ordinal))
        {
            throw new VitreumBrowserViewerException("projection_unavailable", "Invalid projection lease", 503);
        }

        return projectionPath;
    }

    public async Task NavigateAsync(
        string projectionPath,
        string url,
        CancellationToken cancellationToken = default)
    {
        using var document = await RequestAsync(
            "/internal/navigate",
            new Dictionary<string, object?>
            {
                ["projectionPath"] = projectionPath,
                ["url"] = url,
            },
            _navigationTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("navigated", out var navigated) ||
            navigated.ValueKind != JsonValueKind.True)
        {
            throw new VitreumBrowserViewerException("projection_unavailable", "Invalid projection response", 503);
        }
    }

    public async Task StopAsync(
        string? projectionPath = null,
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object?>();
        if (!string.IsNullOrEmpty(projectionPath))
        {
            payload["projectionPath"] = projectionPath;
        }

        using var document = await RequestAsync("/internal/stop", payload, _timeout, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<JsonDocument> RequestAsync(
        string path,
        IReadOnlyDictionary<string, object?> payload,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            var body = JsonSerializer.Serialize(payload, JsonOptions);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}{path}");
            request.Headers.TryAddWithoutValidation(SecretHeader, _secret);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);
            using var response = await _http.SendAsync(request, timeoutSource.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(timeoutSource.Token).ConfigureAwait(false);
            document = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutSource.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new VitreumBrowserViewerException(
                "projection_unavailable",
                "The Instagram projection is unavailable",
                503,
                exception);
        }

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            document.Dispose();
            throw new VitreumBrowserViewerException("projection_unavailable", "Invalid projection response", 503);
        }

        return document;
    }
}
