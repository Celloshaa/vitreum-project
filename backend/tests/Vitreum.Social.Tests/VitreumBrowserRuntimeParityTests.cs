using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class VitreumBrowserRuntimeParityTests
{
    private static readonly string[] ProxyChromeArgs =
    [
        "--proxy-server=socks5://127.0.0.1:10808",
        "--proxy-bypass-list=localhost;127.0.0.1;[::1]",
        "--force-webrtc-ip-handling-policy=disable_non_proxied_udp",
    ];

    [Fact]
    public void ProxyBindingKeepsChromeNativeSyntaxGeneric()
    {
        var binding = new VitreumBrowserProxyBinding("socks5://127.0.0.1:10808");

        Assert.Equal(
            ProxyChromeArgs,
            binding.ChromeArgs());
        Assert.Throws<ArgumentException>(() => new VitreumBrowserProxyBinding("socks5://user:pass@127.0.0.1:1080"));
        Assert.Throws<ArgumentException>(() => new VitreumBrowserProxyBinding("  "));
        Assert.Throws<ArgumentException>(() => new VitreumBrowserProxyBinding("socks5://127.0.0.1\n:1"));
    }

    [Fact]
    public void ProfileNetworkPreferencesFollowProxyBindingAndPreserveOtherValues()
    {
        using var directory = new TemporaryDirectory();
        var preferencesPath = Path.Combine(directory.Path, "Default", "Preferences");
        Directory.CreateDirectory(Path.GetDirectoryName(preferencesPath)!);
        File.WriteAllText(
            preferencesPath,
            "{\"browser\":{\"x\":1},\"webrtc\":{\"ip_handling_policy\":\"disable_non_proxied_udp\",\"other\":true}}");

        VitreumBrowserProfileNetworkPreferences.Configure(directory.Path, proxied: false);

        using (var document = JsonDocument.Parse(File.ReadAllText(preferencesPath)))
        {
            var root = document.RootElement;
            Assert.Equal(1, root.GetProperty("browser").GetProperty("x").GetInt32());
            Assert.True(root.GetProperty("webrtc").GetProperty("other").GetBoolean());
            Assert.False(root.GetProperty("webrtc").TryGetProperty("ip_handling_policy", out _));
        }

        VitreumBrowserProfileNetworkPreferences.Configure(directory.Path, proxied: true);

        using (var document = JsonDocument.Parse(File.ReadAllText(preferencesPath)))
        {
            Assert.Equal(
                "disable_non_proxied_udp",
                document.RootElement.GetProperty("webrtc").GetProperty("ip_handling_policy").GetString());
            Assert.True(document.RootElement.GetProperty("webrtc").GetProperty("other").GetBoolean());
        }
    }

    [Fact]
    public void ProfileNetworkPreferencesCreateMissingFileWhenProxiedAndRejectMalformedWebRtc()
    {
        using var directory = new TemporaryDirectory();
        VitreumBrowserProfileNetworkPreferences.Configure(directory.Path, proxied: true);
        var preferencesPath = Path.Combine(directory.Path, "Default", "Preferences");
        using (var document = JsonDocument.Parse(File.ReadAllText(preferencesPath)))
        {
            Assert.Equal(
                "disable_non_proxied_udp",
                document.RootElement.GetProperty("webrtc").GetProperty("ip_handling_policy").GetString());
        }

        File.WriteAllText(preferencesPath, "{\"webrtc\":5}");
        Assert.Throws<VitreumBrowserControlException>(
            () => VitreumBrowserProfileNetworkPreferences.Configure(directory.Path, proxied: true));
    }

    [Fact]
    public void ExecutableResolverPrefersExplicitPathEnvironmentAndStandardNames()
    {
        using var directory = new TemporaryDirectory();
        var explicitPath = Path.Combine(directory.Path, "explicit-chrome");
        var environmentPath = Path.Combine(directory.Path, "environment-chrome");
        var pathChrome = Path.Combine(directory.Path, "chromium");
        File.WriteAllText(explicitPath, string.Empty);
        File.WriteAllText(environmentPath, string.Empty);
        File.WriteAllText(pathChrome, string.Empty);

        Assert.Equal(
            Path.GetFullPath(explicitPath),
            VitreumBrowserExecutableResolver.ResolveChromiumExecutable(
                explicitPath,
                new Dictionary<string, string> { ["VITREUM_CHROME_EXECUTABLE"] = environmentPath },
                _ => pathChrome));
        Assert.Equal(
            Path.GetFullPath(environmentPath),
            VitreumBrowserExecutableResolver.ResolveChromiumExecutable(
                null,
                new Dictionary<string, string> { ["VITREUM_CHROME_EXECUTABLE"] = environmentPath },
                _ => pathChrome));
        Assert.Equal(
            Path.GetFullPath(pathChrome),
            VitreumBrowserExecutableResolver.ResolveChromiumExecutable(
                null,
                new Dictionary<string, string>(),
                command => command == "chromium" ? pathChrome : null));

        var missing = Path.Combine(directory.Path, "missing-chrome");
        var missingError = Assert.Throws<VitreumBrowserRuntimeException>(
            () => VitreumBrowserExecutableResolver.ResolveChromiumExecutable(
                missing,
                new Dictionary<string, string>(),
                _ => null));
        Assert.Equal(
            $"configured Chromium-compatible executable does not exist: {missing}",
            missingError.Message);

        var notFoundError = Assert.Throws<VitreumBrowserRuntimeException>(
            () => VitreumBrowserExecutableResolver.ResolveChromiumExecutable(
                null,
                new Dictionary<string, string>(),
                _ => null));
        Assert.Equal(
            "no Chromium-compatible browser executable was found; set VITREUM_CHROME_EXECUTABLE",
            notFoundError.Message);
    }

    [Fact]
    public void ControllerUsesModelBProfileLayoutAndReferences()
    {
        using var directory = new TemporaryDirectory();
        var controller = new VitreumBrowserChromeController(directory.Path, new FakeRuntimeBackend());
        const string user = "0123456789abcdef0123456789abcdef";

        Assert.Equal(
            Path.Combine(directory.Path, user, "account_1234567890"),
            controller.ProfileDir($"{user}.account_1234567890"));
        Assert.Equal(
            Path.Combine(directory.Path, user, "unverified"),
            controller.ProfileDir($"{user}.unverified"));
        Assert.Equal(
            Path.Combine(directory.Path, "safe.profile"),
            controller.ProfileDir("safe.profile"));
        Assert.Equal($"{user}/account_1234567890", controller.ProfileReference($"{user}.account_1234567890"));
        Assert.Equal($"{user}/unverified", controller.ProfileReference($"{user}.unverified"));
        Assert.Throws<ArgumentException>(() => controller.ProfileDir("../outside"));
    }

    [Fact]
    public void PendingProfileIsPromotedOnceWithoutOverwritingExistingProfile()
    {
        using var directory = new TemporaryDirectory();
        var controller = new VitreumBrowserChromeController(directory.Path, new FakeRuntimeBackend());
        const string user = "0123456789abcdef0123456789abcdef";
        var pendingId = $"{user}.unverified";
        var source = controller.ProfileDir(pendingId);
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "Cookies"), "pending");
        var target = Path.Combine(directory.Path, user, "account_23634762195");

        var reference = controller.PromotePendingProfile(pendingId, "23634762195");

        Assert.Equal($"{user}/account_23634762195", reference);
        Assert.False(Directory.Exists(source));
        Assert.Equal("pending", File.ReadAllText(Path.Combine(target, "Cookies")));
        Assert.Equal(reference, controller.PromotePendingProfile(pendingId, "23634762195"));

        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "Cookies"), "new-pending");
        File.WriteAllText(Path.Combine(target, "Cookies"), "existing");
        Assert.Equal(reference, controller.PromotePendingProfile(pendingId, "23634762195"));
        Assert.Equal("existing", File.ReadAllText(Path.Combine(target, "Cookies")));
        Assert.True(Directory.Exists(source));
        Assert.Throws<VitreumBrowserControlException>(
            () => controller.PromotePendingProfile(pendingId, "../escape"));
    }

    [Fact]
    public void ProfileExistsRejectsEmptyAndSymbolicLinkDirectories()
    {
        using var directory = new TemporaryDirectory();
        var controller = new VitreumBrowserChromeController(directory.Path, new FakeRuntimeBackend());
        var emptyProfile = controller.ProfileDir("empty-profile");
        Directory.CreateDirectory(emptyProfile);
        Assert.False(controller.ProfileExists("empty-profile"));
        File.WriteAllText(Path.Combine(emptyProfile, "Cookies"), "x");
        Assert.True(controller.ProfileExists("empty-profile"));

        var realProfile = controller.ProfileDir("real-profile");
        Directory.CreateDirectory(realProfile);
        File.WriteAllText(Path.Combine(realProfile, "Cookies"), "x");
        var linkProfile = controller.ProfileDir("link-profile");
        Directory.CreateSymbolicLink(linkProfile, realProfile);
        Assert.False(controller.ProfileExists("link-profile"));
    }

    [Fact]
    public async Task ControllerReusesLiveBindingSwitchesProfilesAndReapsExitedRuntime()
    {
        using var directory = new TemporaryDirectory();
        var backend = new FakeRuntimeBackend();
        var controller = new VitreumBrowserChromeController(directory.Path, backend);
        var proxy = new VitreumBrowserProxyBinding("socks5://127.0.0.1:10808");

        var first = await controller.ActivateAsync("profile-a", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, backend.StartCalls);
        Assert.Equal(controller.ProfileDir("profile-a"), first.UserDataDir);
        Assert.False(first.ProxyEnabled);
        Assert.Null(first.ProxyServer);

        var reused = await controller.ActivateAsync("profile-a", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, backend.StartCalls);
        Assert.Equal(first.StartedAt, reused.StartedAt);

        var proxied = await controller.ActivateAsync("profile-a", proxy, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, backend.StartCalls);
        Assert.True(proxied.ProxyEnabled);
        Assert.Equal("socks5://127.0.0.1:10808", proxied.ProxyServer);
        Assert.Equal(1, backend.StopCalls);

        var direct = await controller.SetProxyAsync(null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, backend.StartCalls);
        Assert.False(direct.ProxyEnabled);
        Assert.Equal(2, backend.StopCalls);

        await controller.ActivateAsync("profile-b", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(4, backend.StartCalls);
        Assert.Equal(3, backend.StopCalls);

        backend.Handles[3].IsAlive = false;
        Assert.Null(await controller.GetStateAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(4, backend.StopCalls);

        Assert.NotNull(await controller.ActivateAsync("profile-b", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(5, backend.StartCalls);
    }

    [Fact]
    public async Task ControllerStopUsesGracefulCloseWhenAvailableAndDisposesHandle()
    {
        using var directory = new TemporaryDirectory();
        var backend = new FakeRuntimeBackend { GracefulResult = true };
        var controller = new VitreumBrowserChromeController(directory.Path, backend);
        await controller.ActivateAsync("profile-a", cancellationToken: TestContext.Current.CancellationToken);

        await controller.StopAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(backend.GracefulCalled);
        Assert.Equal(0, backend.StopCalls);
        Assert.Equal(1, backend.Handles[0].DisposeCalls);
        Assert.Null(await controller.GetStateAsync(cancellationToken: TestContext.Current.CancellationToken));

        backend.GracefulResult = false;
        await controller.ActivateAsync("profile-a", cancellationToken: TestContext.Current.CancellationToken);
        await controller.StopAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, backend.StopCalls);
        Assert.Equal(1, backend.Handles[1].DisposeCalls);
    }

    [Fact]
    public async Task ControllerActivationFailureStopsPreviousProfileAndReportsError()
    {
        using var directory = new TemporaryDirectory();
        var backend = new FakeRuntimeBackend();
        var controller = new VitreumBrowserChromeController(directory.Path, backend);
        await controller.ActivateAsync("profile-a", cancellationToken: TestContext.Current.CancellationToken);
        backend.StartShouldFail = true;

        var error = await Assert.ThrowsAsync<VitreumBrowserControlException>(
            () => controller.ActivateAsync("profile-b", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("failed to activate Chrome profile 'profile-b'", error.Message);
        Assert.Equal(1, backend.StopCalls);
    }

    [Fact]
    public async Task SessionBindsLoopbackRouteAndStopsFailClosedOnRouteLoss()
    {
        using var directory = new TemporaryDirectory();
        var backend = new FakeRuntimeBackend();
        var controller = new VitreumBrowserChromeController(directory.Path, backend);
        var session = new VitreumBrowserSession(controller);
        var route = new FakeRoute("socks5://127.0.0.1:10808");

        var activated = await session.ActivateAsync("profile-a", route, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("socks5://127.0.0.1:10808", activated.RouteEndpoint);
        Assert.Equal("socks5://127.0.0.1:10808", backend.Started[0].Proxy!.Server);
        Assert.Equal(1, route.StartCalls);

        route.Alive = false;
        var error = await Assert.ThrowsAsync<VitreumBrowserControlException>(() => session.GetStateAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("required browser route exited; browser stopped fail-closed", error.Message);
        Assert.Equal(1, backend.StopCalls);
        Assert.Equal(1, route.StopCalls);
    }

    [Fact]
    public async Task SessionRouteStartFailureStopsExistingBrowserFailClosed()
    {
        using var directory = new TemporaryDirectory();
        var backend = new FakeRuntimeBackend();
        var controller = new VitreumBrowserChromeController(directory.Path, backend);
        var session = new VitreumBrowserSession(controller);
        var firstRoute = new FakeRoute("socks5://127.0.0.1:10808");
        await session.ActivateAsync("profile-a", firstRoute, cancellationToken: TestContext.Current.CancellationToken);

        var failingRoute = new FakeRoute("socks5://127.0.0.1:10809") { FailStart = true };
        var error = await Assert.ThrowsAsync<VitreumBrowserControlException>(
            () => session.ActivateAsync("profile-b", failingRoute, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("Required loopback SOCKS5 listener is unavailable", error.Message);
        Assert.Equal(1, backend.StopCalls);
        Assert.Equal(1, firstRoute.StopCalls);
        Assert.Equal(1, failingRoute.StopCalls);
    }

    [Fact]
    public async Task SessionRejectsNonLoopbackRouteEndpointBeforeStartingBrowser()
    {
        using var directory = new TemporaryDirectory();
        var backend = new FakeRuntimeBackend();
        var controller = new VitreumBrowserChromeController(directory.Path, backend);
        var session = new VitreumBrowserSession(controller);
        var route = new FakeRoute("socks5://192.0.2.10:10808");

        var error = await Assert.ThrowsAsync<VitreumBrowserControlException>(
            () => session.ActivateAsync("profile-a", route, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("route adapter must listen on a loopback address", error.Message);
        Assert.Equal(0, backend.StartCalls);
        Assert.Equal(1, route.StopCalls);
    }

    [Fact]
    public async Task LoopbackSocks5RouteProbesGreetingAndFailsWhenUnavailable()
    {
        await using var server = new FakeSocks5Server();
        var route = new VitreumBrowserLoopbackSocks5Route(server.Port, TimeSpan.FromSeconds(1));

        var endpoint = await route.StartAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal($"socks5://127.0.0.1:{server.Port}", endpoint);
        Assert.True(await route.IsAliveAsync(cancellationToken: TestContext.Current.CancellationToken));
        route.Stop();
        Assert.False(await route.IsAliveAsync(cancellationToken: TestContext.Current.CancellationToken));

        var closedPort = server.Port;
        await server.DisposeAsync();
        var unavailable = new VitreumBrowserLoopbackSocks5Route(closedPort, TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAsync<VitreumBrowserControlException>(() => unavailable.StartAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void RuntimeOwnsControllerSessionChainAndOrdinaryChromeCommand()
    {
        using var directory = new TemporaryDirectory();
        var executable = Path.Combine(directory.Path, "chrome");
        File.WriteAllText(executable, string.Empty);
        var profilesRoot = Path.Combine(directory.Path, "profiles");
        var runtime = new VitreumBrowserRuntime(profilesRoot, executable: executable);

        Assert.Equal(Path.GetFullPath(profilesRoot), runtime.ProfilesRoot);
        Assert.True(Directory.Exists(profilesRoot));
        var command = runtime.Backend.Command(
            new VitreumBrowserChromeLaunchRequest(
                "profile-a",
                Path.Combine(profilesRoot, "profile-a"),
                9222,
                new VitreumBrowserProxyBinding("socks5://127.0.0.1:10808"),
                "about:blank"));

        Assert.Equal(Path.GetFullPath(executable), command[0]);
        Assert.Contains("--user-data-dir=" + Path.Combine(profilesRoot, "profile-a"), command);
        Assert.Contains("--profile-directory=Default", command);
        Assert.Contains("--remote-debugging-address=127.0.0.1", command);
        Assert.Contains("--remote-debugging-port=9222", command);
        Assert.Contains("--no-first-run", command);
        Assert.Contains("--no-default-browser-check", command);
        Assert.Contains("--proxy-server=socks5://127.0.0.1:10808", command);
        Assert.Contains("--force-webrtc-ip-handling-policy=disable_non_proxied_udp", command);
        Assert.Equal("about:blank", command[^1]);
        Assert.DoesNotContain(command, argument => argument.Contains("--no-sandbox", StringComparison.Ordinal));
        Assert.DoesNotContain(
            command,
            argument => argument.Contains("disable-blink-features", StringComparison.Ordinal));
        Assert.DoesNotContain(command, argument => argument == "--headless" || argument == "--headless=new");
        if (!OperatingSystem.IsWindows())
        {
            Assert.Contains("--ignore-gpu-blocklist", command);
        }

        if (OperatingSystem.IsLinux())
        {
            Assert.Contains("--ozone-platform=headless", command);
            Assert.Contains("--ozone-override-screen-size=1440,900", command);
            Assert.Contains("--window-size=1365,855", command);
            Assert.Contains("--window-position=0,0", command);
        }
    }

    private sealed class FakeRuntimeBackend : IVitreumBrowserRuntimeBackend
    {
        internal List<VitreumBrowserChromeLaunchRequest> Started { get; } = [];

        internal List<FakeBackendHandle> Handles { get; } = [];

        internal int StartCalls => Started.Count;

        internal int StopCalls { get; private set; }

        internal bool StartShouldFail { get; set; }

        internal bool GracefulResult { get; set; }

        internal bool GracefulCalled { get; private set; }

        public Task<IVitreumBrowserBackendHandle> StartAsync(
            VitreumBrowserChromeLaunchRequest request,
            CancellationToken cancellationToken = default)
        {
            if (StartShouldFail)
            {
                throw new InvalidOperationException("start failed");
            }

            Started.Add(request);
            var handle = new FakeBackendHandle();
            Handles.Add(handle);
            return Task.FromResult<IVitreumBrowserBackendHandle>(handle);
        }

        public Task StopAsync(
            IVitreumBrowserBackendHandle handle,
            CancellationToken cancellationToken = default)
        {
            StopCalls++;
            if (handle is FakeBackendHandle fake)
            {
                fake.IsAlive = false;
            }

            return Task.CompletedTask;
        }

        public Task<bool> GracefulCloseAsync(
            IVitreumBrowserBackendHandle handle,
            int debuggingPort,
            CancellationToken cancellationToken = default)
        {
            GracefulCalled = true;
            if (GracefulResult && handle is FakeBackendHandle fake)
            {
                fake.IsAlive = false;
            }

            return Task.FromResult(GracefulResult);
        }
    }

    private sealed class FakeBackendHandle : IVitreumBrowserBackendHandle
    {
        public bool IsAlive { get; set; } = true;

        internal int DisposeCalls { get; private set; }

        public void Dispose()
        {
            DisposeCalls++;
            IsAlive = false;
        }
    }

    private sealed class FakeRoute : IVitreumBrowserRoute
    {
        internal FakeRoute(string endpoint)
        {
            Endpoint = endpoint;
        }

        internal string Endpoint { get; }

        internal bool Alive { get; set; }

        internal bool FailStart { get; set; }

        internal int StartCalls { get; private set; }

        internal int StopCalls { get; private set; }

        public Task<string> StartAsync(CancellationToken cancellationToken = default)
        {
            StartCalls++;
            if (FailStart)
            {
                throw new VitreumBrowserControlException("Required loopback SOCKS5 listener is unavailable");
            }

            Alive = true;
            return Task.FromResult(Endpoint);
        }

        public void Stop()
        {
            StopCalls++;
            Alive = false;
        }

        public Task<bool> IsAliveAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Alive);
        }
    }

    private sealed class FakeSocks5Server : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _source = new();
        private readonly Task _loop;
        private bool _disposed;

        internal FakeSocks5Server()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _loop = ServeAsync();
        }

        internal int Port { get; }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _source.Cancel();
            _listener.Stop();
            try
            {
                await _loop.ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            _source.Dispose();
        }

        private async Task ServeAsync()
        {
            while (!_source.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_source.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (SocketException)
                {
                    return;
                }

                using (client)
                {
                    var stream = client.GetStream();
                    var greeting = new byte[3];
                    var read = 0;
                    while (read < greeting.Length)
                    {
                        var count = await stream.ReadAsync(
                            greeting.AsMemory(read, greeting.Length - read),
                            _source.Token).ConfigureAwait(false);
                        if (count == 0)
                        {
                            break;
                        }

                        read += count;
                    }

                    if (read == greeting.Length && greeting[0] == 0x05)
                    {
                        await stream.WriteAsync(new byte[] { 0x05, 0x00 }, _source.Token).ConfigureAwait(false);
                    }
                }
            }
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        internal TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "vitreum-browser-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
