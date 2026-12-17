using Vitreum.Identity;

namespace Vitreum.Social;

public sealed class VitreumBrowserProjectionLease
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly object _lock = new();
    private readonly Dictionary<string, Lease> _leases = new(StringComparer.Ordinal);

    internal bool Bind(VitreumPrincipal principal, Guid sessionId, string path)
    {
        lock (_lock)
        {
            RemoveExpired();
            if (_leases.TryGetValue(path, out var held))
            {
                if (held.ExpiresAt > DateTimeOffset.UtcNow)
                {
                    return held.Principal == principal && held.SessionId == sessionId;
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

            _leases[path] = new(principal, sessionId, path, DateTimeOffset.UtcNow.Add(Lifetime));
            return true;
        }
    }

    internal bool Authorize(VitreumPrincipal principal, Guid sessionId, string requestPath)
    {
        lock (_lock)
        {
            RemoveExpired();
            var now = DateTimeOffset.UtcNow;
            return _leases.Values.Any(held =>
                held.Principal == principal &&
                held.SessionId == sessionId &&
                held.ExpiresAt > now &&
                (requestPath == held.Path ||
                 requestPath.StartsWith(held.Path + "/", StringComparison.Ordinal)));
        }
    }

    internal bool CanStop(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            RemoveExpired();
            return _leases.Values.All(held =>
                held.Principal != principal ||
                held.SessionId == sessionId);
        }
    }

    internal void Revoke(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            RemoveExpired();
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

    private void RemoveExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var key in _leases
                     .Where(pair => pair.Value.ExpiresAt <= now)
                     .Select(pair => pair.Key)
                     .ToList())
        {
            _leases.Remove(key);
        }
    }

    private sealed record Lease(VitreumPrincipal Principal, Guid SessionId, string Path, DateTimeOffset ExpiresAt);
}
