using Vitreum.Identity;

namespace Vitreum.Social;

public sealed class AdvancedProjectionLease
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly object _lock = new();
    private Lease? _active;

    internal bool Bind(VitreumPrincipal principal, Guid sessionId, string path)
    {
        lock (_lock)
        {
            if (_active is { } held && held.Path == path)
            {
                return held.Principal == principal && held.SessionId == sessionId &&
                    held.ExpiresAt > DateTimeOffset.UtcNow;
            }

            _active = new(principal, sessionId, path, DateTimeOffset.UtcNow.Add(Lifetime));
            return true;
        }
    }

    internal bool Authorize(VitreumPrincipal principal, Guid sessionId, string requestPath)
    {
        lock (_lock)
        {
            return _active is { } held && held.Principal == principal && held.SessionId == sessionId &&
                held.ExpiresAt > DateTimeOffset.UtcNow &&
                (requestPath == held.Path || requestPath.StartsWith(held.Path + "/", StringComparison.Ordinal));
        }
    }

    internal bool CanStop(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            return _active is not { } held || held.Principal != principal ||
                held.SessionId == sessionId || held.ExpiresAt <= DateTimeOffset.UtcNow;
        }
    }

    internal void Revoke(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            if (_active is { } held && held.Principal == principal &&
                (held.SessionId == sessionId || held.ExpiresAt <= DateTimeOffset.UtcNow))
            {
                _active = null;
            }
        }
    }

    private sealed record Lease(VitreumPrincipal Principal, Guid SessionId, string Path, DateTimeOffset ExpiresAt);
}
