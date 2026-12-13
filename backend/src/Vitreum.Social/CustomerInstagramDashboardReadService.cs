using Volo.Abp.MultiTenancy;
using Vitreum.Identity;

namespace Vitreum.Social;

public sealed record CustomerInstagramMetric(
    string Kind,
    decimal? Value,
    string? Unit,
    string? Freshness);

public sealed record CustomerInstagramDashboardSnapshot(
    string State,
    string ConnectionState,
    bool RequiresReconnect,
    string? Username,
    IReadOnlyList<CustomerInstagramMetric>? Metrics,
    IReadOnlyList<InstagramResource>? RecentContent,
    string? ErrorCode);

public sealed class CustomerInstagramDashboardReadService(
    IInstagramConnectionService connections,
    IInstagramOperatingPlane operatingPlane,
    ICurrentTenant currentTenant)
{
    private static readonly (string Kind, string Keyword)[] MetricSelectors =
    [
        ("followers", "follower"),
        ("posts", "post"),
        ("profile_views", "profile view"),
        ("reach", "reach")
    ];

    public async Task<CustomerInstagramDashboardSnapshot> GetAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var boundPlatformUserId = await connections.GetBoundPlatformUserIdAsync(principal, cancellationToken);
        if (boundPlatformUserId is null)
        {
            return new("disconnected", "disconnected", false, null, null, null, null);
        }

        InstagramConnectionStatus status;
        try
        {
            status = await connections.GetStatusAsync(principal, cancellationToken);
        }
        catch (Exception exception) when (exception is SocialProviderException or Volo.Abp.BusinessException)
        {
            return new("partial", "connected", true, null, null, null, StableError(exception));
        }

        if (!string.Equals(status.State, "connected", StringComparison.Ordinal))
        {
            return new(
                "partial",
                status.State,
                string.Equals(status.State, "needs_reconnect", StringComparison.Ordinal),
                status.Username,
                null,
                null,
                null);
        }

        IReadOnlyList<InstagramResource>? recentContent = null;
        IReadOnlyList<CustomerInstagramMetric>? metrics = null;
        string? errorCode = null;

        using (currentTenant.Change(principal.TenantId))
        {
            try
            {
                recentContent = (await operatingPlane.ListPostsAsync(new SocialPageRequest(Size: 6), cancellationToken)).Items;
            }
            catch (SocialProviderException exception)
            {
                errorCode = exception.Code;
            }

            try
            {
                metrics = await ReadSelectedMetricsAsync(cancellationToken);
            }
            catch (SocialProviderException exception)
            {
                errorCode ??= exception.Code;
            }
        }

        var state = errorCode is null ? "connected" : "partial";
        return new(state, "connected", false, status.Username, metrics, recentContent, errorCode);
    }

    private async Task<IReadOnlyList<CustomerInstagramMetric>?> ReadSelectedMetricsAsync(CancellationToken cancellationToken)
    {
        var catalogResult = await operatingPlane.ReadAsync(new MetricCatalog(), new SocialPageRequest(Size: 100), cancellationToken);
        var catalog = catalogResult.RequirePayload<InstagramProviderGetMetricsCatalogResponse>();
        var accountEntity = catalog.Data.FirstOrDefault(entity =>
            string.Equals(entity.Entity.Value, "account", StringComparison.OrdinalIgnoreCase));
        if (accountEntity is null)
        {
            return null;
        }

        var selected = new Dictionary<string, InstagramProviderMetricDefinition>(StringComparer.Ordinal);
        foreach (var selector in MetricSelectors)
        {
            var definition = accountEntity.Metrics.FirstOrDefault(metric =>
                metric.Platforms.Any(platform => string.Equals(platform, "instagram", StringComparison.OrdinalIgnoreCase)) &&
                (metric.Name.Contains(selector.Keyword, StringComparison.OrdinalIgnoreCase) ||
                 metric.Description.Contains(selector.Keyword, StringComparison.OrdinalIgnoreCase)));
            if (definition is not null)
            {
                selected[selector.Kind] = definition;
            }
        }

        if (selected.Count == 0)
        {
            return null;
        }

        var metricsResult = await operatingPlane.ReadAsync(new AccountMetrics(), new SocialPageRequest(Size: 100), cancellationToken);
        var accountMetrics = metricsResult.RequirePayload<InstagramProviderGetAccountMetricsResponse>();
        var latest = accountMetrics.Data.OrderByDescending(row => row.Date, StringComparer.Ordinal).FirstOrDefault();
        if (latest is null)
        {
            return [];
        }

        var output = new List<CustomerInstagramMetric>(selected.Count);
        foreach (var selector in MetricSelectors)
        {
            if (!selected.TryGetValue(selector.Kind, out var definition)) continue;
            latest.Metrics.TryGetValue(definition.Name, out var value);
            output.Add(new(selector.Kind, value, definition.Unit.Value, definition.Freshness));
        }

        return output;
    }

    private static string StableError(Exception exception) => exception switch
    {
        SocialProviderException provider => provider.Code,
        Volo.Abp.BusinessException business => business.Code ?? "social_unavailable",
        _ => "social_unavailable"
    };
}
