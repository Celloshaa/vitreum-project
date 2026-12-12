using Microsoft.Extensions.Configuration;

namespace Vitreum.Social;

internal sealed record SocialBudgetOptions(int RequestsPerMinute = 60, IReadOnlyDictionary<Guid, int>? TenantOverrides = null)
{
    internal static SocialBudgetOptions Read(IConfiguration configuration)
    {
        var value = configuration["Social:RequestsPerMinute"];
        var limit = value is null ? 60 : int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        if (limit is < 1 or > 100000) throw new InvalidOperationException("Social:RequestsPerMinute must be positive.");
        var overrides = new Dictionary<Guid, int>();
        foreach (var child in configuration.GetSection("Social:TenantRequestsPerMinute").GetChildren())
        {
            if (!Guid.TryParse(child.Key, out var tenant) || !int.TryParse(child.Value, out var rpm) || rpm is < 1 or > 100000)
                throw new InvalidOperationException("Invalid Social tenant rate override.");
            overrides.Add(tenant, rpm);
        }
        return new(limit, overrides);
    }
}
// One process today. Replace coordination with PostgreSQL before horizontal scale.
internal sealed class SocialRequestBudget(SocialBudgetOptions options)
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, (DateTimeOffset Start, int Used)> _tenants = [];
    private DateTimeOffset _blockedUntil;
    internal void Acquire(Guid? tenant, int cost, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (now < _blockedUntil) throw new SocialProviderException("provider_rate_limited", new("provider_rate_limited", RetryAfter: _blockedUntil - now, RefusedBeforeExecution: true));
            if (tenant is null) return;
            var tenantId = tenant.Value;
            var limit = options.TenantOverrides is not null && options.TenantOverrides.TryGetValue(tenantId, out var overridden) ? overridden : options.RequestsPerMinute;
            var entry = _tenants.GetValueOrDefault(tenantId);
            if (now - entry.Start >= TimeSpan.FromMinutes(1)) entry = (now, 0);
            if (now < _blockedUntil || entry.Used + cost > limit)
                throw new SocialProviderException("provider_rate_limited", new("provider_rate_limited", RetryAfter: now < _blockedUntil ? _blockedUntil - now : entry.Start.AddMinutes(1) - now, RefusedBeforeExecution: true));
            _tenants[tenantId] = (entry.Start, entry.Used + cost);
        }
    }
    internal void Observe(System.Net.Http.Headers.HttpResponseHeaders headers, DateTimeOffset now)
    {
        lock (_gate)
        {
            var retry = headers.RetryAfter?.Delta ?? (headers.RetryAfter?.Date - now);
            if (retry > TimeSpan.Zero) _blockedUntil = Max(_blockedUntil, now + retry.Value);
            foreach (var prefix in new[] { "RateLimit", "X-RateLimit" })
            {
                if (headers.TryGetValues(prefix + "-Remaining", out var remaining) && remaining.FirstOrDefault() == "0" &&
                    headers.TryGetValues(prefix + "-Reset", out var resets) && long.TryParse(resets.FirstOrDefault(), out var reset))
                {
                    var until = reset > 1_000_000_000 ? DateTimeOffset.FromUnixTimeSeconds(Math.Min(reset, 253402300799)) : now.AddSeconds(Math.Clamp(reset, 0, 86400));
                    _blockedUntil = Max(_blockedUntil, until);
                }
            }
        }
    }
    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}
