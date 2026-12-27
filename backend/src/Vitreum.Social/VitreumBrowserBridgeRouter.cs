using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vitreum.Social;

internal sealed record VitreumBrowserBridgeResponse(int StatusCode, object? Body);

internal static class VitreumBrowserBridgeEnvironment
{
    internal const string DefaultHost = "127.0.0.1";
    internal const int DefaultPort = 1811;

    internal static string ReadListenUrl()
    {
        var host = Read("VITREUM_BROWSER_BRIDGE_HOST").Trim();
        if (host.Length == 0)
        {
            host = DefaultHost;
        }

        if (host is not ("127.0.0.1" or "::1" or "localhost"))
        {
            throw new InvalidOperationException("VITREUM_BROWSER_BRIDGE_HOST must be loopback");
        }

        var port = DefaultPort;
        var portText = Read("VITREUM_BROWSER_BRIDGE_PORT").Trim();
        if (portText.Length > 0 &&
            (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
             port is < 1 or > 65535))
        {
            throw new InvalidOperationException("VITREUM_BROWSER_BRIDGE_PORT must be a valid TCP port");
        }

        var bindHost = host == "::1" ? "[::1]" : "127.0.0.1";
        return $"http://{bindHost}:{port}";
    }

    internal static VitreumBrowserViewerManager CreateManager()
    {
        var profilesRootConfig = Read("VITREUM_BROWSER_PROFILES_ROOT").Trim();
        var profilesRoot = profilesRootConfig.Length > 0
            ? ExpandUser(profilesRootConfig)
            : Path.Combine(AppContext.BaseDirectory, ".state", "vitreum-browser-profiles");

        IVitreumBrowserRuntime RuntimeFactory()
        {
            return new VitreumBrowserRuntime(profilesRoot);
        }

        var probeRuntime = RuntimeFactory();
        var socks5Port = ParseSocks5Port(Read("VITREUM_BROWSER_SOCKS5_PORT").Trim());
        var socks5ProbeTimeout = ReadPositiveSeconds("VITREUM_BROWSER_SOCKS5_PROBE_TIMEOUT_SECONDS", 1.0);
        IVitreumBrowserRoute RouteFactory()
        {
            return new VitreumBrowserLoopbackSocks5Route(socks5Port, TimeSpan.FromSeconds(socks5ProbeTimeout));
        }

        var projectionBaseUrl = Read("VITREUM_PROJECTION_BASE_URL").Trim();
        if (projectionBaseUrl.Length == 0)
        {
            projectionBaseUrl = "http://127.0.0.1:1812";
        }

        var projectionTimeout = ReadPositiveSeconds("VITREUM_BROWSER_PROJECTION_TIMEOUT_SECONDS", 12.0);
        var cdpTimeout = ReadPositiveSeconds("VITREUM_BROWSER_CDP_TIMEOUT_SECONDS", 6.0);
        var cdpReadyTimeout = ReadPositiveSeconds("VITREUM_BROWSER_CDP_READY_TIMEOUT_SECONDS", 12.0);
        var cdpNavigationTimeout = ReadPositiveSeconds("VITREUM_BROWSER_CDP_NAVIGATION_TIMEOUT_SECONDS", 24.0);
        var cdpReadyRetry = ReadPositiveSeconds("VITREUM_BROWSER_CDP_READY_RETRY_SECONDS", 0.08);
        IVitreumBrowserCdpViewer CdpFactory(int port)
        {
            return new VitreumBrowserCdpViewer(
                port,
                timeout: TimeSpan.FromSeconds(cdpTimeout),
                readyTimeout: TimeSpan.FromSeconds(cdpReadyTimeout),
                readyRetry: TimeSpan.FromSeconds(cdpReadyRetry));
        }

        var secret = Read("VITREUM_BROWSER_BRIDGE_SECRET").Trim();
        if (secret.Length == 0)
        {
            throw new InvalidOperationException("VITREUM_BROWSER_BRIDGE_SECRET is required");
        }

        var projectionGateway = new VitreumBrowserProjectionGateway(
            projectionBaseUrl,
            secret,
            TimeSpan.FromSeconds(projectionTimeout),
            TimeSpan.FromSeconds(cdpNavigationTimeout));
        var idleTimeout = ReadPositiveSeconds("VITREUM_BROWSER_IDLE_TIMEOUT_SECONDS", 300.0);
        return new VitreumBrowserViewerManager(
            RouteFactory,
            runtime: probeRuntime,
            runtimeFactory: RuntimeFactory,
            cdpFactory: CdpFactory,
            projectionGateway: projectionGateway,
            idleTimeout: TimeSpan.FromSeconds(idleTimeout));
    }

    private static int ParseSocks5Port(string configured)
    {
        if (configured.Length == 0)
        {
            throw new InvalidOperationException("VITREUM_BROWSER_SOCKS5_PORT is required");
        }

        if (!int.TryParse(configured, NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
            port is < 1 or > 65535)
        {
            throw new InvalidOperationException("VITREUM_BROWSER_SOCKS5_PORT must be a valid TCP port");
        }

        return port;
    }

    private static double ReadPositiveSeconds(string name, double defaultValue)
    {
        var configured = Read(name).Trim();
        if (configured.Length == 0)
        {
            return defaultValue;
        }

        if (!double.TryParse(configured, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !double.IsFinite(value) ||
            value <= 0)
        {
            throw new InvalidOperationException($"{name} must be a positive number of seconds");
        }

        return value;
    }

    private static string ExpandUser(string value)
    {
        if (value == "~" || value.StartsWith("~/", StringComparison.Ordinal))
        {
            var home = Environment.GetEnvironmentVariable("HOME");
            if (!string.IsNullOrEmpty(home))
            {
                return value.Length == 1 ? home : Path.Combine(home, value[2..]);
            }
        }

        return value;
    }

    private static string Read(string name)
    {
        return Environment.GetEnvironmentVariable(name) ?? string.Empty;
    }
}

internal sealed class VitreumBrowserBridgeRouter
{
    private static readonly Regex EpochPattern = new(
        @"\A[0-9a-f]{16,64}\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ProjectionPathPattern = new(
        @"\A/vitreum-browser-projection/[A-Za-z0-9_-]{32,128}\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly object _gate = new();
    private readonly Func<VitreumBrowserViewerManager> _managerFactory;
    private readonly Func<string?> _secretProvider;
    private VitreumBrowserViewerManager? _manager;

    internal VitreumBrowserBridgeRouter(
        Func<VitreumBrowserViewerManager> managerFactory,
        Func<string?>? secretProvider = null)
    {
        ArgumentNullException.ThrowIfNull(managerFactory);
        _managerFactory = managerFactory;
        _secretProvider = secretProvider ??
            (() => Environment.GetEnvironmentVariable("VITREUM_BROWSER_BRIDGE_SECRET")?.Trim());
    }

    internal async Task<VitreumBrowserBridgeResponse> StartAsync(
        string? secret,
        JsonElement? body,
        CancellationToken cancellationToken = default)
    {
        var unauthorized = Authorize(secret);
        if (unauthorized is not null)
        {
            return unauthorized;
        }

        if (!TryParseStartRequest(body, out var request))
        {
            return InvalidRequest();
        }

        var manager = GetManager();
        try
        {
            var status = await manager.StartAsync(
                request.ProfileId,
                request.ExpectedUsername,
                request.ExpectedPlatformUserId,
                request.Mode,
                request.DeviceDescriptor,
                request.SourceId,
                cancellationToken).ConfigureAwait(false);
            return Ok(status);
        }
        catch (VitreumBrowserViewerException exception)
        {
            return ViewerErrorResponse(exception);
        }
    }

    internal async Task<VitreumBrowserBridgeResponse> StatusAsync(
        string? secret,
        string profileId,
        string? expectedPlatformUserId,
        string? sourceId,
        CancellationToken cancellationToken = default)
    {
        var unauthorized = Authorize(secret);
        if (unauthorized is not null)
        {
            return unauthorized;
        }

        var manager = GetManager();
        try
        {
            var status = await manager.StatusAsync(
                profileId,
                expectedPlatformUserId,
                sourceId,
                cancellationToken).ConfigureAwait(false);
            return Ok(status);
        }
        catch (VitreumBrowserViewerException exception)
        {
            return ViewerErrorResponse(exception);
        }
    }

    internal async Task<VitreumBrowserBridgeResponse> StopAsync(
        string? secret,
        string profileId,
        CancellationToken cancellationToken = default)
    {
        var unauthorized = Authorize(secret);
        if (unauthorized is not null)
        {
            return unauthorized;
        }

        var manager = GetManager();
        try
        {
            var status = await manager.StopAsync(profileId, cancellationToken).ConfigureAwait(false);
            return Ok(status);
        }
        catch (VitreumBrowserViewerException exception)
        {
            return ViewerErrorResponse(exception);
        }
    }

    internal async Task<VitreumBrowserBridgeResponse> ViewerStateAsync(
        string? secret,
        string profileId,
        JsonElement? body,
        CancellationToken cancellationToken = default)
    {
        var unauthorized = Authorize(secret);
        if (unauthorized is not null)
        {
            return unauthorized;
        }

        if (!TryParseViewerStateRequest(
                body,
                out var viewerCount,
                out var revision,
                out var epoch,
                out var projectionPath))
        {
            return InvalidRequest();
        }

        var manager = GetManager();
        try
        {
            var state = await manager.SetViewerStateAsync(
                profileId,
                viewerCount,
                revision,
                epoch,
                projectionPath,
                cancellationToken).ConfigureAwait(false);
            return Ok(state);
        }
        catch (VitreumBrowserViewerException exception)
        {
            return ViewerErrorResponse(exception);
        }
    }

    internal async Task<VitreumBrowserBridgeResponse> DisconnectAsync(
        string? secret,
        string profileId,
        JsonElement? body,
        CancellationToken cancellationToken = default)
    {
        var unauthorized = Authorize(secret);
        if (unauthorized is not null)
        {
            return unauthorized;
        }

        if (!TryParseDisconnectRequest(body, out var expectedPlatformUserId))
        {
            return InvalidRequest();
        }

        var manager = GetManager();
        try
        {
            var status = await manager.DisconnectAsync(profileId, expectedPlatformUserId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(status);
        }
        catch (VitreumBrowserViewerException exception)
        {
            return ViewerErrorResponse(exception);
        }
    }

    internal async Task ShutdownAsync()
    {
        VitreumBrowserViewerManager? manager;
        lock (_gate)
        {
            manager = _manager;
            _manager = null;
        }

        if (manager is not null)
        {
            await manager.ShutdownAsync().ConfigureAwait(false);
        }
    }

    private VitreumBrowserViewerManager GetManager()
    {
        lock (_gate)
        {
            _manager ??= _managerFactory();
            return _manager;
        }
    }

    private VitreumBrowserBridgeResponse? Authorize(string? provided)
    {
        var secret = (_secretProvider() ?? string.Empty).Trim();
        if (secret.Length == 0)
        {
            return Error(503, "bridge_unconfigured");
        }

        if (provided is null || !SecretsEqual(provided, secret))
        {
            return Error(401, "bridge_unauthorized");
        }

        return null;
    }

    private static bool SecretsEqual(string provided, string expected)
    {
        Span<byte> providedHash = stackalloc byte[32];
        Span<byte> expectedHash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(provided), providedHash);
        SHA256.HashData(Encoding.UTF8.GetBytes(expected), expectedHash);
        return CryptographicOperations.FixedTimeEquals(providedHash, expectedHash);
    }

    private static bool TryParseStartRequest(JsonElement? body, out StartRequestValues values)
    {
        values = default;
        if (body is not { ValueKind: JsonValueKind.Object } element)
        {
            return false;
        }

        if (!TryGetRequiredString(element, "profileId", 1, 96, out var profileId) ||
            !TryGetOptionalString(element, "expectedUsername", 128, out var expectedUsername) ||
            !TryGetOptionalString(element, "expectedPlatformUserId", 256, out var expectedPlatformUserId) ||
            !TryGetOptionalString(element, "sourceId", 128, out var sourceId))
        {
            return false;
        }

        values = new StartRequestValues(
            profileId,
            expectedUsername,
            expectedPlatformUserId,
            GetOptionalClone(element, "mode"),
            GetOptionalClone(element, "deviceDescriptor"),
            sourceId);
        return true;
    }

    private static bool TryParseViewerStateRequest(
        JsonElement? body,
        out int viewerCount,
        out int revision,
        out string epoch,
        out string projectionPath)
    {
        viewerCount = 0;
        revision = 0;
        epoch = string.Empty;
        projectionPath = string.Empty;
        if (body is not { ValueKind: JsonValueKind.Object } element)
        {
            return false;
        }

        if (!TryGetStrictInt(element, "viewerCount", 0, int.MaxValue, out viewerCount) ||
            !TryGetStrictInt(element, "revision", 1, int.MaxValue, out revision))
        {
            return false;
        }

        if (!element.TryGetProperty("epoch", out var epochElement) ||
            epochElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        epoch = epochElement.GetString() ?? string.Empty;
        if (epoch.Length is < 16 or > 64 || !EpochPattern.IsMatch(epoch))
        {
            return false;
        }

        if (!element.TryGetProperty("projectionPath", out var pathElement) ||
            pathElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        projectionPath = pathElement.GetString() ?? string.Empty;
        if (projectionPath.Length is < 1 or > 256 || !ProjectionPathPattern.IsMatch(projectionPath))
        {
            return false;
        }

        return true;
    }

    private static bool TryParseDisconnectRequest(JsonElement? body, out string expectedPlatformUserId)
    {
        expectedPlatformUserId = string.Empty;
        if (body is not { ValueKind: JsonValueKind.Object } element)
        {
            return false;
        }

        return TryGetRequiredString(element, "expectedPlatformUserId", 1, 256, out expectedPlatformUserId);
    }

    private static bool TryGetRequiredString(
        JsonElement element,
        string name,
        int minLength,
        int maxLength,
        out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return value.Length >= minLength && value.Length <= maxLength;
    }

    private static bool TryGetOptionalString(
        JsonElement element,
        string name,
        int maxLength,
        out string? value)
    {
        value = null;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return value.Length <= maxLength;
    }

    private static bool TryGetStrictInt(
        JsonElement element,
        string name,
        int minimum,
        int maximum,
        out int value)
    {
        value = 0;
        if (!element.TryGetProperty(name, out var property) ||
            property.ValueKind != JsonValueKind.Number ||
            !property.TryGetInt32(out value))
        {
            return false;
        }

        return value >= minimum && value <= maximum;
    }

    private static JsonElement? GetOptionalClone(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) ? value.Clone() : null;
    }

    private static VitreumBrowserBridgeResponse Ok(object body)
    {
        return new VitreumBrowserBridgeResponse(200, body);
    }

    private static VitreumBrowserBridgeResponse Error(int status, string code)
    {
        return new VitreumBrowserBridgeResponse(
            status,
            new Dictionary<string, object?>
            {
                ["detail"] = new Dictionary<string, object?> { ["code"] = code },
            });
    }

    private static VitreumBrowserBridgeResponse ViewerErrorResponse(VitreumBrowserViewerException exception)
    {
        return new VitreumBrowserBridgeResponse(
            exception.Status,
            new Dictionary<string, object?>
            {
                ["detail"] = new Dictionary<string, object?>
                {
                    ["code"] = exception.Code,
                    ["message"] = exception.Message,
                },
            });
    }

    private static VitreumBrowserBridgeResponse InvalidRequest()
    {
        return new VitreumBrowserBridgeResponse(
            422,
            new Dictionary<string, object?>
            {
                ["detail"] = new[]
                {
                    new Dictionary<string, object?> { ["type"] = "request_validation_error" },
                },
            });
    }

    private readonly record struct StartRequestValues(
        string ProfileId,
        string? ExpectedUsername,
        string? ExpectedPlatformUserId,
        JsonElement? Mode,
        JsonElement? DeviceDescriptor,
        string? SourceId);
}
