using Vitreum.Identity;

namespace Vitreum.Social;

public sealed class VitreumBrowserProjectionLease
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Lease> _leases = new(StringComparer.Ordinal);
    private readonly Dictionary<VitreumPrincipal, Guid> _reservations = new();

    internal bool Reserve(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            if (_reservations.TryGetValue(principal, out var pending))
            {
                return pending == sessionId;
            }

            if (_leases.Values.Any(held =>
                    held.Principal == principal &&
                    held.SessionId != sessionId))
            {
                return false;
            }

            _reservations[principal] = sessionId;
            return true;
        }
    }

    internal void ReleaseReservation(VitreumPrincipal principal, Guid sessionId)
    {
        lock (_lock)
        {
            if (_reservations.TryGetValue(principal, out var pending) &&
                pending == sessionId)
            {
                _reservations.Remove(principal);
            }
        }
    }

    internal bool Bind(VitreumPrincipal principal, Guid sessionId, string path)
    {
        lock (_lock)
        {
            if (_leases.TryGetValue(path, out var held))
            {
                if (held.Principal == principal && held.SessionId == sessionId)
                {
                    ClearReservation(principal, sessionId);
                    return true;
                }
                if (held.Principal == principal)
                {
                    return false;
                }
                _leases.Remove(path);
            }

            if (HasOtherSessionLease(principal, sessionId))
            {
                return false;
            }

            RemovePrincipalLeases(principal);
            _leases[path] = new Lease(principal, sessionId);
            ClearReservation(principal, sessionId);
            return true;
        }
    }

    internal bool BindReserved(VitreumPrincipal principal, Guid sessionId, string path)
    {
        lock (_lock)
        {
            if (!_reservations.TryGetValue(principal, out var pending) ||
                pending != sessionId)
            {
                return false;
            }

            if (_leases.TryGetValue(path, out var held))
            {
                if (held.Principal == principal && held.SessionId == sessionId)
                {
                    _reservations.Remove(principal);
                    return true;
                }
                if (held.Principal == principal)
                {
                    return false;
                }
                _leases.Remove(path);
            }

            if (HasOtherSessionLease(principal, sessionId))
            {
                return false;
            }

            RemovePrincipalLeases(principal);
            _leases[path] = new Lease(principal, sessionId);
            _reservations.Remove(principal);
            return true;
        }
    }

    internal bool Claim(VitreumPrincipal principal, Guid sessionId, string path)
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

            if (_reservations.TryGetValue(principal, out var pending) &&
                pending != sessionId)
            {
                return false;
            }

            if (HasOtherSessionLease(principal, sessionId))
            {
                return false;
            }

            RemovePrincipalLeases(principal);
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
            if (_reservations.TryGetValue(principal, out var pending) &&
                pending != sessionId)
            {
                return false;
            }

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
            ClearReservation(principal, sessionId);
        }
    }

    internal void ClearInactive(VitreumPrincipal principal)
    {
        lock (_lock)
        {
            if (_reservations.ContainsKey(principal))
            {
                return;
            }
            RemovePrincipalLeases(principal);
        }
    }

    private bool HasOtherSessionLease(VitreumPrincipal principal, Guid sessionId)
    {
        return _leases.Values.Any(held =>
            held.Principal == principal &&
            held.SessionId != sessionId);
    }

    private void RemovePrincipalLeases(VitreumPrincipal principal)
    {
        foreach (var key in _leases
                     .Where(pair => pair.Value.Principal == principal)
                     .Select(pair => pair.Key)
                     .ToList())
        {
            _leases.Remove(key);
        }
    }

    private void ClearReservation(VitreumPrincipal principal, Guid sessionId)
    {
        if (_reservations.TryGetValue(principal, out var pending) &&
            pending == sessionId)
        {
            _reservations.Remove(principal);
        }
    }

    private sealed record Lease(VitreumPrincipal Principal, Guid SessionId);
}
