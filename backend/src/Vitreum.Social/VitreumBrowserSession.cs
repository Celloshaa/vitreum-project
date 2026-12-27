using System.IO;
using System.Net;
using System.Net.Sockets;

namespace Vitreum.Social;

internal interface IVitreumBrowserRoute
{
    Task<string> StartAsync(CancellationToken cancellationToken = default);

    void Stop();

    Task<bool> IsAliveAsync(CancellationToken cancellationToken = default);
}

internal sealed class VitreumBrowserLoopbackSocks5Route : IVitreumBrowserRoute
{
    private static readonly byte[] Greeting = [0x05, 0x01, 0x00];
    private readonly int _port;
    private readonly TimeSpan _probeTimeout;
    private bool _active;

    internal VitreumBrowserLoopbackSocks5Route(int port, TimeSpan? probeTimeout = null)
    {
        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Invalid SOCKS5 listener port");
        }

        var timeout = probeTimeout ?? TimeSpan.FromSeconds(1);
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(probeTimeout), "probe_timeout must be positive");
        }

        _port = port;
        _probeTimeout = timeout;
    }

    public async Task<string> StartAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsAvailableAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new VitreumBrowserControlException("Required loopback SOCKS5 listener is unavailable");
        }

        _active = true;
        return $"socks5://127.0.0.1:{_port}";
    }

    public void Stop()
    {
        _active = false;
    }

    public async Task<bool> IsAliveAsync(CancellationToken cancellationToken = default)
    {
        return _active && await IsAvailableAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = new TcpClient();
            using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                connectTimeout.CancelAfter(_probeTimeout);
                await client.ConnectAsync(IPAddress.Loopback, _port, connectTimeout.Token).ConfigureAwait(false);
            }

            await using var stream = client.GetStream();
            using (var writeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                writeTimeout.CancelAfter(_probeTimeout);
                await stream.WriteAsync(Greeting, writeTimeout.Token).ConfigureAwait(false);
            }

            var response = new byte[2];
            using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            readTimeout.CancelAfter(_probeTimeout);
            var total = 0;
            while (total < response.Length)
            {
                var read = await stream.ReadAsync(response.AsMemory(total, response.Length - total), readTimeout.Token)
                    .ConfigureAwait(false);
                if (read == 0)
                {
                    return false;
                }

                total += read;
            }

            return response[0] == 0x05 && response[1] == 0x00;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

internal sealed record VitreumBrowserSessionState(
    VitreumBrowserState Browser,
    string? RouteEndpoint);

internal interface IVitreumBrowserSession
{
    Task<VitreumBrowserSessionState?> GetStateAsync(CancellationToken cancellationToken = default);

    Task<VitreumBrowserSessionState> ActivateAsync(
        string profileId,
        IVitreumBrowserRoute? route = null,
        string startUrl = "about:blank",
        CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}

internal interface IVitreumBrowserRuntime
{
    IVitreumBrowserProfileController Controller { get; }

    IVitreumBrowserSession Session { get; }

    Task StopAsync(CancellationToken cancellationToken = default);
}

internal sealed class VitreumBrowserSession : IVitreumBrowserSession
{
    private readonly VitreumBrowserChromeController _controller;
    private IVitreumBrowserRoute? _route;
    private string? _routeEndpoint;

    internal VitreumBrowserSession(VitreumBrowserChromeController controller)
    {
        _controller = controller;
    }

    public async Task<VitreumBrowserSessionState?> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var browser = await _controller.GetStateAsync(cancellationToken).ConfigureAwait(false);
        if (browser is null)
        {
            StopRoute();
            return null;
        }

        if (_route is not null && !await _route.IsAliveAsync(cancellationToken).ConfigureAwait(false))
        {
            await _controller.StopAsync(cancellationToken).ConfigureAwait(false);
            StopRoute();
            throw new VitreumBrowserControlException("required browser route exited; browser stopped fail-closed");
        }

        return new VitreumBrowserSessionState(browser, _routeEndpoint);
    }

    public async Task<VitreumBrowserSessionState> ActivateAsync(
        string profileId,
        IVitreumBrowserRoute? route = null,
        string startUrl = "about:blank",
        CancellationToken cancellationToken = default)
    {
        var current = await GetStateAsync(cancellationToken).ConfigureAwait(false);
        if (route is null)
        {
            if (_route is not null)
            {
                await StopAsync(cancellationToken).ConfigureAwait(false);
            }

            var browser = await _controller.ActivateAsync(
                profileId,
                proxy: null,
                startUrl,
                cancellationToken).ConfigureAwait(false);
            return new VitreumBrowserSessionState(browser, null);
        }

        if (ReferenceEquals(_route, route) &&
            await route.IsAliveAsync(cancellationToken).ConfigureAwait(false) &&
            current is not null)
        {
            var endpoint = _routeEndpoint ?? await route.StartAsync(cancellationToken).ConfigureAwait(false);
            var browser = await _controller.ActivateAsync(
                profileId,
                LocalProxyBinding(endpoint),
                startUrl,
                cancellationToken).ConfigureAwait(false);
            return new VitreumBrowserSessionState(browser, _routeEndpoint);
        }

        await StopAsync(cancellationToken).ConfigureAwait(false);
        string? startedEndpoint = null;
        try
        {
            startedEndpoint = await route.StartAsync(cancellationToken).ConfigureAwait(false);
            var binding = LocalProxyBinding(startedEndpoint);
            var browser = await _controller.ActivateAsync(
                profileId,
                binding,
                startUrl,
                cancellationToken).ConfigureAwait(false);
            _route = route;
            _routeEndpoint = startedEndpoint;
            return new VitreumBrowserSessionState(browser, startedEndpoint);
        }
        catch (Exception exception)
        {
            Exception? stopFailure = null;
            try
            {
                await _controller.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception stopException)
            {
                stopFailure = stopException;
            }

            try
            {
                route.Stop();
            }
            finally
            {
                _route = null;
                _routeEndpoint = null;
            }

            if (stopFailure is not null)
            {
                throw stopFailure;
            }

            if (exception is VitreumBrowserControlException)
            {
                throw;
            }

            throw new VitreumBrowserControlException("failed to establish required browser route", exception);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _controller.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            StopRoute();
        }
    }

    private static VitreumBrowserProxyBinding LocalProxyBinding(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var parsed) ||
            string.IsNullOrEmpty(parsed.Scheme) ||
            string.IsNullOrEmpty(parsed.Host) ||
            parsed.Port < 0)
        {
            throw new VitreumBrowserControlException("route adapter must expose a complete local proxy URL");
        }

        var host = parsed.Host.Trim('[', ']');
        var isLoopback = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
        if (!isLoopback)
        {
            throw new VitreumBrowserControlException("route adapter must listen on a loopback address");
        }

        try
        {
            return new VitreumBrowserProxyBinding(endpoint);
        }
        catch (ArgumentException ex)
        {
            throw new VitreumBrowserControlException("route adapter must expose a complete local proxy URL", ex);
        }
    }

    private void StopRoute()
    {
        var route = _route;
        _route = null;
        _routeEndpoint = null;
        route?.Stop();
    }
}
