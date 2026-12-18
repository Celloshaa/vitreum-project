using Vitreum.Identity;

namespace Vitreum.Social;

public sealed class VitreumBrowserProjectionLease
{
    private readonly object _lock = new();
    private readonly Dictionary<string, VitreumPrincipal> _leases = new(StringComparer.Ordinal);

    internal void Claim(VitreumPrincipal principal, string path)
    {
        lock (_lock)
        {
            RemovePrincipalLeases(principal);
            _leases[path] = principal;
        }
    }

    internal bool Authorize(VitreumPrincipal principal, string requestPath)
    {
        lock (_lock)
        {
            return _leases.Any(pair =>
                pair.Value == principal &&
                (requestPath == pair.Key ||
                 requestPath.StartsWith(pair.Key + "/", StringComparison.Ordinal)));
        }
    }

    internal void Revoke(VitreumPrincipal principal)
    {
        lock (_lock)
        {
            RemovePrincipalLeases(principal);
        }
    }

    internal void ClearInactive(VitreumPrincipal principal)
    {
        lock (_lock)
        {
            RemovePrincipalLeases(principal);
        }
    }

    private void RemovePrincipalLeases(VitreumPrincipal principal)
    {
        foreach (var key in _leases
                     .Where(pair => pair.Value == principal)
                     .Select(pair => pair.Key)
                     .ToList())
        {
            _leases.Remove(key);
        }
    }
}
