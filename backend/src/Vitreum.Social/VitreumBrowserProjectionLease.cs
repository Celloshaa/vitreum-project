using Vitreum.Identity;

namespace Vitreum.Social;

public sealed class VitreumBrowserProjectionLease
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Lease> _leases = new(StringComparer.Ordinal);

    internal bool Bind(VitreumPrincipal principal, Guid sessionId, string path)
    {
        lock (_lock)
        {
            if (_leases.TryGetValue(path, out var held))
            {
                if (held.Principal == principal && held.SessionId == sessionId)
                {
                    return true;
                }
                if (held.Principal == principal)
                {
                    return false;
                }
                _leases.Remove(path);
            }

            foreach (var key in _leases
                         .Where(pair => pair.Value.Principal == principal)
                         .Select(pair => pair.Key)
                         .ToList())
            {
                _leases.Remove(key);
            }

            _leases[path] = new Lease(principal, sessionId);
            return true;
        }
    }

    internal bool Authorize(VitreumPrincipal principal, Guid sessionId, string requestPath)
    {
        lock (_lock)
        {
            return _leases.Any(pair =>
                pair.Value.Principal == principal &&
                pair.Value.SessionId == sessionId &&
                (requestPath == pair.Key ||
                 requestPath.StartsWith(pair.Key + "/", StringComparison.Ordinal)));
        }
    }

    internal bool CanStop(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            return _leases.Values.All(held =>
                held.Principal != principal ||
                held.SessionId == sessionId);
        }
    }

    internal void Revoke(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            foreach (var key in _leases
                         .Where(pair => pair.Value.Principal == principal &&
                             pair.Value.SessionId == sessionId)
                         .Select(pair => pair.Key)
                         .ToList())
            {
                _leases.Remove(key);
            }
        }
    }

    private sealed record Lease(VitreumPrincipal Principal, Guid SessionId);
}
