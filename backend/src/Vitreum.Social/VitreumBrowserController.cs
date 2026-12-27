using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Vitreum.Social;

internal interface IVitreumBrowserProfileController
{
    string ProfilesRoot { get; }

    string ProfileDir(string profileId);

    string ProfileReference(string profileId);

    bool ProfileExists(string profileId);

    string PromotePendingProfile(string profileId, string verifiedInstagramUserId);
}

internal sealed class VitreumBrowserChromeController : IVitreumBrowserProfileController
{
    private static readonly Regex ProfileIdPattern = new(
        @"\A[A-Za-z0-9][A-Za-z0-9._-]*\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex WireAccountPattern = new(
        @"\A(?<user>[0-9a-f]{32})\.account_(?<account>[0-9]+|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex WirePendingPattern = new(
        @"\A(?<user>[0-9a-f]{32})\.unverified\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SafeNativeAccountIdPattern = new(
        @"\A(?:[0-9]+|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly IVitreumBrowserRuntimeBackend _backend;
    private ActiveRuntime? _active;

    internal VitreumBrowserChromeController(string profilesRoot, IVitreumBrowserRuntimeBackend backend)
    {
        ProfilesRoot = Path.GetFullPath(profilesRoot);
        Directory.CreateDirectory(ProfilesRoot);
        _backend = backend;
    }

    public string ProfilesRoot { get; }

    public string ProfileDir(string profileId)
    {
        var safe = ValidateProfileId(profileId);
        var account = WireAccountPattern.Match(safe);
        if (account.Success)
        {
            return Path.Combine(
                ProfilesRoot,
                account.Groups["user"].Value.ToLowerInvariant(),
                $"account_{account.Groups["account"].Value}");
        }

        var pending = WirePendingPattern.Match(safe);
        if (pending.Success)
        {
            return Path.Combine(ProfilesRoot, pending.Groups["user"].Value.ToLowerInvariant(), "unverified");
        }

        return Path.Combine(ProfilesRoot, safe);
    }

    public string ProfileReference(string profileId)
    {
        var safe = ValidateProfileId(profileId);
        var account = WireAccountPattern.Match(safe);
        if (account.Success)
        {
            return $"{account.Groups["user"].Value.ToLowerInvariant()}/account_{account.Groups["account"].Value}";
        }

        var pending = WirePendingPattern.Match(safe);
        if (pending.Success)
        {
            return $"{pending.Groups["user"].Value.ToLowerInvariant()}/unverified";
        }

        return safe;
    }

    public bool ProfileExists(string profileId)
    {
        var directory = new DirectoryInfo(ProfileDir(profileId));
        if (!directory.Exists || directory.LinkTarget is not null)
        {
            return false;
        }

        try
        {
            return directory.EnumerateFileSystemInfos().Any();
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

    public string PromotePendingProfile(string profileId, string verifiedInstagramUserId)
    {
        var safe = ValidateProfileId(profileId);
        var pending = WirePendingPattern.Match(safe);
        var nativeId = verifiedInstagramUserId.Trim();
        if (!SafeNativeAccountIdPattern.IsMatch(nativeId))
        {
            throw new VitreumBrowserControlException("verified Instagram user ID is invalid");
        }

        if (!pending.Success)
        {
            return ProfileReference(safe);
        }

        var user = pending.Groups["user"].Value.ToLowerInvariant();
        var userRoot = Path.Combine(ProfilesRoot, user);
        var source = Path.Combine(userRoot, "unverified");
        var target = Path.Combine(userRoot, $"account_{nativeId}");
        var canonicalReference = $"{user}/account_{nativeId}";
        if (IsSymbolicLink(source) || !Directory.Exists(source))
        {
            return canonicalReference;
        }

        if (PathEntryExists(target))
        {
            return canonicalReference;
        }

        Directory.CreateDirectory(userRoot);
        try
        {
            Directory.Move(source, target);
        }
        catch (IOException ex)
        {
            throw new VitreumBrowserControlException("pending Chrome profile could not be promoted", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new VitreumBrowserControlException("pending Chrome profile could not be promoted", ex);
        }

        return canonicalReference;
    }

    internal async Task<VitreumBrowserState?> GetStateAsync(CancellationToken cancellationToken = default)
    {
        await ReapAsync(cancellationToken).ConfigureAwait(false);
        var active = _active;
        if (active is null)
        {
            return null;
        }

        var request = active.Request;
        return new VitreumBrowserState(
            request.ProfileId,
            request.UserDataDir,
            request.DebuggingPort,
            request.Proxy is not null,
            request.Proxy?.Server,
            active.StartedAt);
    }

    internal async Task<VitreumBrowserState> ActivateAsync(
        string profileId,
        VitreumBrowserProxyBinding? proxy = null,
        string startUrl = "about:blank",
        CancellationToken cancellationToken = default)
    {
        var safe = ValidateProfileId(profileId);
        await ReapAsync(cancellationToken).ConfigureAwait(false);
        if (_active is not null)
        {
            var current = _active.Request;
            if (string.Equals(current.ProfileId, safe, StringComparison.Ordinal) && Equals(current.Proxy, proxy))
            {
                var state = await GetStateAsync(cancellationToken).ConfigureAwait(false);
                if (state is null)
                {
                    throw new VitreumBrowserControlException("browser runtime exited during activation");
                }

                return state;
            }

            await StopAsync(cancellationToken).ConfigureAwait(false);
        }

        var profileDirectory = ProfileDir(safe);
        VitreumBrowserChromeLaunchRequest request;
        IVitreumBrowserBackendHandle handle;
        try
        {
            Directory.CreateDirectory(profileDirectory);
            request = new VitreumBrowserChromeLaunchRequest(
                safe,
                profileDirectory,
                FreeLoopbackPort(),
                proxy,
                startUrl);
            handle = await _backend.StartAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new VitreumBrowserControlException($"failed to activate Chrome profile '{safe}'", ex);
        }

        _active = new ActiveRuntime(
            request,
            handle,
            DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        var activated = await GetStateAsync(cancellationToken).ConfigureAwait(false);
        if (activated is null)
        {
            throw new VitreumBrowserControlException("browser runtime exited during startup");
        }

        return activated;
    }

    internal async Task<VitreumBrowserState> SetProxyAsync(
        VitreumBrowserProxyBinding? proxy,
        CancellationToken cancellationToken = default)
    {
        await ReapAsync(cancellationToken).ConfigureAwait(false);
        var active = _active;
        if (active is null)
        {
            throw new VitreumBrowserControlException("no active Chrome profile");
        }

        return await ActivateAsync(
            active.Request.ProfileId,
            proxy,
            active.Request.StartUrl,
            cancellationToken).ConfigureAwait(false);
    }

    internal async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await ReapAsync(cancellationToken).ConfigureAwait(false);
        var active = _active;
        if (active is null)
        {
            return;
        }

        try
        {
            await CloseProcessAsync(active, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _active = null;
            active.Handle.Dispose();
        }
    }

    private static string ValidateProfileId(string profileId)
    {
        var value = profileId.Trim();
        if (!ProfileIdPattern.IsMatch(value))
        {
            throw new ArgumentException("profile_id must contain only letters, digits, '.', '_' or '-'", nameof(profileId));
        }

        return value;
    }

    private static bool IsSymbolicLink(string path)
    {
        try
        {
            return new FileInfo(path).LinkTarget is not null ||
                new DirectoryInfo(path).LinkTarget is not null;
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

    private static bool PathEntryExists(string path)
    {
        return Directory.Exists(path) || File.Exists(path) || IsSymbolicLink(path);
    }

    private static int FreeLoopbackPort()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.LocalEndPoint!).Port;
    }

    private async Task ReapAsync(CancellationToken cancellationToken)
    {
        var active = _active;
        if (active is null || active.Handle.IsAlive)
        {
            return;
        }

        try
        {
            try
            {
                await _backend.StopAsync(active.Handle, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                throw new VitreumBrowserControlException("Interrupted Chrome profile could not be recovered", ex);
            }
        }
        finally
        {
            _active = null;
            active.Handle.Dispose();
        }
    }

    private async Task CloseProcessAsync(ActiveRuntime active, CancellationToken cancellationToken)
    {
        var handle = active.Handle;
        var profileId = active.Request.ProfileId;
        try
        {
            if (!handle.IsAlive)
            {
                return;
            }

            var closed = false;
            try
            {
                closed = await _backend.GracefulCloseAsync(
                    handle,
                    active.Request.DebuggingPort,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception)
            {
                closed = false;
            }

            if (!closed || handle.IsAlive)
            {
                await _backend.StopAsync(handle, cancellationToken).ConfigureAwait(false);
            }

            if (handle.IsAlive)
            {
                throw new VitreumBrowserControlException(
                    $"Chrome profile '{profileId}' did not stop before close");
            }
        }
        catch (VitreumBrowserControlException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new VitreumBrowserControlException(
                $"failed to stop Chrome profile '{profileId}'",
                ex);
        }
    }

    private sealed record ActiveRuntime(
        VitreumBrowserChromeLaunchRequest Request,
        IVitreumBrowserBackendHandle Handle,
        string StartedAt);
}
