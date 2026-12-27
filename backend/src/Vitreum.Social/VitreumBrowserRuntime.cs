using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitreum.Social;

internal sealed class VitreumBrowserRuntimeException : Exception
{
    internal VitreumBrowserRuntimeException(string message)
        : base(message)
    {
    }
}

internal sealed class VitreumBrowserControlException : Exception
{
    internal VitreumBrowserControlException(string message)
        : base(message)
    {
    }

    internal VitreumBrowserControlException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

internal sealed class VitreumBrowserProxyBinding : IEquatable<VitreumBrowserProxyBinding>
{
    private static readonly string[] DefaultBypass = ["localhost", "127.0.0.1", "[::1]"];

    internal VitreumBrowserProxyBinding(string server, IReadOnlyList<string>? bypass = null)
    {
        var normalized = server.Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("proxy server must not be empty", nameof(server));
        }

        if (normalized.IndexOfAny(['\n', '\r', '\0']) >= 0)
        {
            throw new ArgumentException("proxy server contains invalid control characters", nameof(server));
        }

        if (normalized.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("proxy credentials must not be embedded in Chrome arguments", nameof(server));
        }

        Server = normalized;
        Bypass = bypass?.ToArray() ?? DefaultBypass.ToArray();
    }

    internal string Server { get; }

    internal IReadOnlyList<string> Bypass { get; }

    internal IReadOnlyList<string> ChromeArgs()
    {
        var arguments = new List<string> { $"--proxy-server={Server}" };
        if (Bypass.Count > 0)
        {
            arguments.Add($"--proxy-bypass-list={string.Join(';', Bypass)}");
        }

        arguments.Add("--force-webrtc-ip-handling-policy=disable_non_proxied_udp");
        return arguments;
    }

    public bool Equals(VitreumBrowserProxyBinding? other)
    {
        return other is not null &&
            string.Equals(Server, other.Server, StringComparison.Ordinal) &&
            Bypass.SequenceEqual(other.Bypass, StringComparer.Ordinal);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as VitreumBrowserProxyBinding);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Server, StringComparer.Ordinal);
        foreach (var entry in Bypass)
        {
            hash.Add(entry, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}

internal sealed record VitreumBrowserChromeLaunchRequest(
    string ProfileId,
    string UserDataDir,
    int DebuggingPort,
    VitreumBrowserProxyBinding? Proxy = null,
    string StartUrl = "about:blank");

internal sealed record VitreumBrowserState(
    string ProfileId,
    string UserDataDir,
    int DebuggingPort,
    bool ProxyEnabled,
    string? ProxyServer,
    string StartedAt);

internal interface IVitreumBrowserBackendHandle : IDisposable
{
    bool IsAlive { get; }
}

internal interface IVitreumBrowserRuntimeBackend
{
    Task<IVitreumBrowserBackendHandle> StartAsync(
        VitreumBrowserChromeLaunchRequest request,
        CancellationToken cancellationToken = default);

    Task StopAsync(
        IVitreumBrowserBackendHandle handle,
        CancellationToken cancellationToken = default);

    Task<bool> GracefulCloseAsync(
        IVitreumBrowserBackendHandle handle,
        int debuggingPort,
        CancellationToken cancellationToken = default);
}

internal sealed class VitreumBrowserNativeChromeHandle : IVitreumBrowserBackendHandle
{
    private readonly Process _process;

    internal VitreumBrowserNativeChromeHandle(Process process, bool isProcessGroupLeader)
    {
        _process = process;
        IsProcessGroupLeader = isProcessGroupLeader;
    }

    internal bool IsProcessGroupLeader { get; }

    public bool IsAlive
    {
        get
        {
            try
            {
                return !_process.HasExited;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    internal Process Process => _process;

    public void Dispose()
    {
        _process.Dispose();
    }
}

internal static class VitreumBrowserExecutableResolver
{
    private static readonly string[] DefaultExecutables =
    [
        "google-chrome-stable",
        "google-chrome",
        "chromium",
        "chromium-browser",
        "chrome",
    ];

    internal static string ResolveChromiumExecutable(
        string? executable = null,
        IReadOnlyDictionary<string, string>? environment = null,
        Func<string, string?>? which = null)
    {
        var configured = executable?.Trim() ?? string.Empty;
        if (configured.Length == 0)
        {
            configured = GetEnvironmentValue(environment, "VITREUM_CHROME_EXECUTABLE")?.Trim() ?? string.Empty;
        }

        if (configured.Length > 0)
        {
            var path = ExpandUser(configured);
            var fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                throw new VitreumBrowserRuntimeException(
                    $"configured Chromium-compatible executable does not exist: {path}");
            }

            return ResolveSymlink(fullPath);
        }

        foreach (var command in DefaultExecutables)
        {
            var found = which is not null ? which(command) : FindOnPath(command, environment);
            if (!string.IsNullOrEmpty(found))
            {
                return ResolveSymlink(Path.GetFullPath(found));
            }
        }

        throw new VitreumBrowserRuntimeException(
            "no Chromium-compatible browser executable was found; set VITREUM_CHROME_EXECUTABLE");
    }

    private static string? GetEnvironmentValue(IReadOnlyDictionary<string, string>? environment, string name)
    {
        if (environment is not null)
        {
            return environment.TryGetValue(name, out var value) ? value : null;
        }

        return Environment.GetEnvironmentVariable(name);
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

    private static string ResolveSymlink(string path)
    {
        try
        {
            var info = new FileInfo(path);
            var target = info.ResolveLinkTarget(returnFinalTarget: true);
            return target is not null ? Path.GetFullPath(target.FullName) : info.FullName;
        }
        catch (IOException)
        {
            return Path.GetFullPath(path);
        }
    }

    private static string? FindOnPath(string command, IReadOnlyDictionary<string, string>? environment)
    {
        var pathValue = GetEnvironmentValue(environment, "PATH") ?? string.Empty;
        foreach (var directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(directory, command);
            if (OperatingSystem.IsWindows())
            {
                candidate += ".exe";
            }

            if (File.Exists(candidate) && (OperatingSystem.IsWindows() || IsExecutable(candidate)))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsExecutable(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            var mode = File.GetUnixFileMode(path);
            return (mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}

internal static class VitreumBrowserProfileNetworkPreferences
{
    internal const string WebRtcIpHandlingValue = "disable_non_proxied_udp";

    internal static void Configure(string userDataDir, bool proxied)
    {
        var preferencesPath = Path.Combine(userDataDir, "Default", "Preferences");
        var preferencesExists = File.Exists(preferencesPath);
        if (!preferencesExists && !proxied)
        {
            return;
        }

        JsonObject preferences;
        if (preferencesExists)
        {
            string content;
            try
            {
                content = File.ReadAllText(preferencesPath, Encoding.UTF8);
            }
            catch (IOException ex)
            {
                throw new VitreumBrowserControlException("Chrome profile Preferences are unreadable", ex);
            }

            JsonNode? loaded;
            try
            {
                loaded = JsonNode.Parse(content);
            }
            catch (JsonException ex)
            {
                throw new VitreumBrowserControlException("Chrome profile Preferences are unreadable", ex);
            }

            if (loaded is not JsonObject loadedObject)
            {
                throw new VitreumBrowserControlException("Chrome profile Preferences must be a JSON object");
            }

            preferences = loadedObject;
        }
        else
        {
            preferences = new JsonObject();
        }

        JsonObject webrtc;
        var existingWebrtc = preferences["webrtc"];
        if (existingWebrtc is null)
        {
            webrtc = new JsonObject();
        }
        else if (existingWebrtc is JsonObject existingWebrtcObject)
        {
            webrtc = (JsonObject)existingWebrtcObject.DeepClone();
        }
        else
        {
            throw new VitreumBrowserControlException("Chrome profile WebRTC preferences are malformed");
        }

        if (proxied)
        {
            webrtc["ip_handling_policy"] = WebRtcIpHandlingValue;
            preferences["webrtc"] = webrtc;
        }
        else
        {
            webrtc.Remove("ip_handling_policy");
            if (webrtc.Count > 0)
            {
                preferences["webrtc"] = webrtc;
            }
            else
            {
                preferences.Remove("webrtc");
            }
        }

        var directory = Path.GetDirectoryName(preferencesPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = Path.Combine(
            string.IsNullOrEmpty(directory) ? "." : directory,
            "Preferences.vitreum.tmp");
        var serialized = preferences.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
        File.WriteAllText(temporaryPath, serialized, Encoding.UTF8);
        File.Move(temporaryPath, preferencesPath, overwrite: true);
    }
}

internal sealed class VitreumBrowserNativeChromeBackend : IVitreumBrowserRuntimeBackend
{
    private const int SignalTerminate = 15;
    private const int SignalKill = 9;
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan GracefulCloseWait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CdpVersionTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CdpCloseTimeout = TimeSpan.FromSeconds(2);

    private readonly string _executable;
    private readonly string[] _commandPrefix;
    private readonly string[] _extraArgs;
    private readonly Dictionary<string, string>? _environment;

    internal VitreumBrowserNativeChromeBackend(
        string executable,
        IReadOnlyList<string>? commandPrefix = null,
        IReadOnlyList<string>? extraArgs = null,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        _executable = executable;
        _commandPrefix = commandPrefix?.ToArray() ?? [];
        _extraArgs = extraArgs?.ToArray() ?? [];
        _environment = environment is null ? null : new Dictionary<string, string>(environment, StringComparer.Ordinal);
    }

    internal IReadOnlyList<string> Command(VitreumBrowserChromeLaunchRequest request)
    {
        var command = new List<string>();
        command.AddRange(_commandPrefix);
        command.Add(_executable);
        command.Add($"--user-data-dir={request.UserDataDir}");
        command.Add("--profile-directory=Default");
        command.Add("--remote-debugging-address=127.0.0.1");
        command.Add($"--remote-debugging-port={request.DebuggingPort}");
        command.Add("--no-first-run");
        command.Add("--no-default-browser-check");
        if (request.Proxy is not null)
        {
            command.AddRange(request.Proxy.ChromeArgs());
        }

        command.AddRange(_extraArgs);
        command.Add(request.StartUrl);
        return command;
    }

    public Task<IVitreumBrowserBackendHandle> StartAsync(
        VitreumBrowserChromeLaunchRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(request.UserDataDir);
        VitreumBrowserProfileNetworkPreferences.Configure(request.UserDataDir, request.Proxy is not null);

        var command = new List<string>(Command(request));
        var isProcessGroupLeader = false;
        if (!OperatingSystem.IsWindows())
        {
            var setsid = ResolveSetsid();
            if (setsid is not null)
            {
                command.Insert(0, setsid);
                isProcessGroupLeader = true;
            }
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = command[0],
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        for (var index = 1; index < command.Count; index++)
        {
            startInfo.ArgumentList.Add(command[index]);
        }

        if (_environment is not null)
        {
            foreach (var pair in _environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                process.Dispose();
                throw new VitreumBrowserControlException("Chrome process could not be started");
            }

            process.StandardInput.Close();
            _ = DrainAsync(process.StandardOutput.BaseStream);
            _ = DrainAsync(process.StandardError.BaseStream);
            return Task.FromResult<IVitreumBrowserBackendHandle>(
                new VitreumBrowserNativeChromeHandle(process, isProcessGroupLeader));
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    public async Task StopAsync(
        IVitreumBrowserBackendHandle handle,
        CancellationToken cancellationToken = default)
    {
        if (handle is not VitreumBrowserNativeChromeHandle nativeHandle)
        {
            throw new InvalidOperationException("native Chrome backend received an unknown runtime handle");
        }

        var process = nativeHandle.Process;
        if (process.HasExited)
        {
            return;
        }

        if (OperatingSystem.IsWindows())
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException)
            {
                return;
            }

            await WaitForExitAsync(process, StopTimeout, cancellationToken).ConfigureAwait(false);
            return;
        }

        var target = nativeHandle.IsProcessGroupLeader ? -process.Id : process.Id;
        SendSignal(target, SignalTerminate);
        if (await WaitForExitAsync(process, StopTimeout, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (nativeHandle.IsProcessGroupLeader)
        {
            SendSignal(-process.Id, SignalKill);
        }
        else
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                return;
            }
        }

        if (!await WaitForExitAsync(process, StopTimeout, cancellationToken).ConfigureAwait(false))
        {
            throw new VitreumBrowserControlException("Chrome process did not stop");
        }
    }

    public async Task<bool> GracefulCloseAsync(
        IVitreumBrowserBackendHandle handle,
        int debuggingPort,
        CancellationToken cancellationToken = default)
    {
        if (handle is not VitreumBrowserNativeChromeHandle nativeHandle)
        {
            return false;
        }

        var process = nativeHandle.Process;
        if (process.HasExited)
        {
            return true;
        }

        var port = debuggingPort;
        try
        {
            var wsUrl = await DiscoverBrowserWebSocketAsync(port, cancellationToken).ConfigureAwait(false);
            if (!Uri.TryCreate(wsUrl, UriKind.Absolute, out var parsed) ||
                !string.Equals(parsed.Scheme, "ws", StringComparison.Ordinal) ||
                !IsLoopbackHost(parsed.Host) ||
                parsed.Port != port)
            {
                return false;
            }

            using var socket = new ClientWebSocket();
            using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                connectTimeout.CancelAfter(CdpCloseTimeout);
                await socket.ConnectAsync(parsed, connectTimeout.Token).ConfigureAwait(false);
            }

            try
            {
                var payload = Encoding.UTF8.GetBytes("{\"id\":1,\"method\":\"Browser.close\"}");
                using (var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    sendTimeout.CancelAfter(CdpCloseTimeout);
                    await socket.SendAsync(
                        payload.AsMemory(),
                        WebSocketMessageType.Text,
                        endOfMessage: true,
                        sendTimeout.Token).ConfigureAwait(false);
                }

                using var receiveTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                receiveTimeout.CancelAfter(CdpCloseTimeout);
                var buffer = new byte[1024];
                try
                {
                    await socket.ReceiveAsync(buffer.AsMemory(), receiveTimeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                catch (WebSocketException)
                {
                }
            }
            finally
            {
                try
                {
                    using var closeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    closeTimeout.CancelAfter(CdpCloseTimeout);
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        statusDescription: null,
                        closeTimeout.Token).ConfigureAwait(false);
                }
                catch (Exception)
                {
                }
            }

            return await WaitForExitAsync(process, GracefulCloseWait, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static async Task<string> DiscoverBrowserWebSocketAsync(
        int port,
        CancellationToken cancellationToken)
    {
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CdpVersionTimeout);
        using var response = await http.GetAsync(
            $"http://127.0.0.1:{port}/json/version",
            timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("webSocketDebuggerUrl", out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            return string.Empty;
        }

        return value.GetString()?.Trim() ?? string.Empty;
    }

    private static async Task<bool> WaitForExitAsync(
        Process process,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        try
        {
            using var waitTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            waitTimeout.CancelAfter(timeout);
            await process.WaitForExitAsync(waitTimeout.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return process.HasExited;
        }
    }

    private static async Task DrainAsync(Stream stream)
    {
        try
        {
            await stream.CopyToAsync(Stream.Null).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }

    private static string? ResolveSetsid()
    {
        foreach (var candidate in new[] { "/usr/bin/setsid", "/bin/setsid" })
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsLoopbackHost(string host)
    {
        var trimmed = host.Trim('[', ']');
        return string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase) ||
            (IPAddress.TryParse(trimmed, out var address) && IPAddress.IsLoopback(address));
    }

    private static void SendSignal(int pid, int signal)
    {
        var result = NativeKill(pid, signal);
        if (result == 0)
        {
            return;
        }

        var error = Marshal.GetLastPInvokeError();
        if (error == 3)
        {
            return;
        }

        throw new VitreumBrowserControlException($"failed to signal Chrome process: {error}");
    }

#pragma warning disable SYSLIB1054
    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int NativeKill(int pid, int signal);
#pragma warning restore SYSLIB1054
}

internal sealed class VitreumBrowserRuntime : IVitreumBrowserRuntime
{
    internal VitreumBrowserRuntime(
        string profilesRoot,
        string? executable = null,
        IReadOnlyList<string>? commandPrefix = null,
        IReadOnlyList<string>? extraArgs = null,
        IReadOnlyDictionary<string, string>? environment = null,
        Func<string, string?>? which = null)
    {
        var browserExecutable = VitreumBrowserExecutableResolver.ResolveChromiumExecutable(
            executable,
            environment,
            which);
        var backendExtraArgs = extraArgs?.ToList() ?? [];
        if (!OperatingSystem.IsWindows() && !backendExtraArgs.Contains("--ignore-gpu-blocklist", StringComparer.Ordinal))
        {
            backendExtraArgs.Insert(0, "--ignore-gpu-blocklist");
        }

        if (OperatingSystem.IsLinux())
        {
            foreach (var platformArg in new[]
                     {
                         "--ozone-platform=headless",
                         "--ozone-override-screen-size=1440,900",
                         "--window-size=1365,855",
                         "--window-position=0,0",
                     })
            {
                var option = platformArg.Split('=', 2)[0];
                if (!backendExtraArgs.Any(value => value.StartsWith(option + "=", StringComparison.Ordinal)))
                {
                    backendExtraArgs.Add(platformArg);
                }
            }
        }

        Backend = new VitreumBrowserNativeChromeBackend(
            browserExecutable,
            commandPrefix,
            backendExtraArgs,
            environment);
        Controller = new VitreumBrowserChromeController(profilesRoot, Backend);
        Session = new VitreumBrowserSession(Controller);
    }

    internal VitreumBrowserNativeChromeBackend Backend { get; }

    internal VitreumBrowserChromeController Controller { get; }

    internal VitreumBrowserSession Session { get; }

    IVitreumBrowserProfileController IVitreumBrowserRuntime.Controller => Controller;

    IVitreumBrowserSession IVitreumBrowserRuntime.Session => Session;

    internal string ProfilesRoot => Controller.ProfilesRoot;

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        return Session.StopAsync(cancellationToken);
    }
}
