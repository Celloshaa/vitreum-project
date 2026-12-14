using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramMetricDefinition(string Name, string Description, string Unit, string Freshness, bool Additive,
    IReadOnlyList<string> Periods);
public sealed record InstagramMetricCatalogEntry(string Name, string Description, long? Limit);
public sealed record InstagramMetricCatalogArea(string Area, long MaximumDays, long? DefaultDays, IReadOnlyList<string> Periods,
    IReadOnlyList<string> Sorts, IReadOnlyList<string> Origins, IReadOnlyList<InstagramMetricCatalogEntry> Groups,
    IReadOnlyList<InstagramMetricCatalogEntry> Attributions, IReadOnlyList<InstagramMetricCatalogEntry> Includes,
    IReadOnlyList<InstagramMetricDefinition> Metrics);
public sealed record InstagramMetricValue(string Name, decimal? Value);
public sealed record InstagramAccountMetricRow(string Date, string? Username, IReadOnlyList<InstagramMetricValue> Values);
public sealed record InstagramAccountMetricPage(IReadOnlyList<InstagramAccountMetricRow> Items, string? NextCursor,
    DateOnly From, DateOnly To, string Period, string Attribution, bool Stale, string? StaleSince);

[ApiController]
[Route("api/admin/instagram/metrics")]
public sealed class InstagramMetricsController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("catalog")]
    public async Task<ActionResult<InstagramMetricCatalogArea[]>> Catalog([FromQuery] InstagramMetricArea? area, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (area.HasValue && !Enum.IsDefined(area.Value))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new MetricCatalog(area), cancellationToken: cancellationToken);
            return result.RequirePayload<InstagramProviderGetMetricsCatalogResponse>().Data
                .Where(entry => entry.Entity.Value is "accounts" or "posts" or "insights" or "inbox")
                .Select(entry => new InstagramMetricCatalogArea(
                    entry.Entity.Value, entry.MaxRangeDays, entry.DefaultRangeDays, entry.Granularities.Select(value => value.Value).ToArray(),
                    entry.Sorts, entry.Origins, entry.GroupBy.Select(group => new InstagramMetricCatalogEntry(
                        group.Name, group.Description, group.MaxCardinality)).ToArray(),
                    entry.Attributions.Select(attribution => new InstagramMetricCatalogEntry(
                        attribution.Name, attribution.Description, attribution.MaxRangeDays)).ToArray(),
                    entry.Includes.Where(include => include.Platforms is null || include.Platforms.Contains("instagram"))
                        .Select(include => new InstagramMetricCatalogEntry(include.Name, include.Description, include.MaxRangeDays)).ToArray(),
                    entry.Metrics.Where(metric => metric.Platforms.Count == 0 || metric.Platforms.Contains("instagram"))
                        .Select(metric => new InstagramMetricDefinition(metric.Name, metric.Description, metric.Unit.Value, metric.Freshness,
                            metric.Additive, metric.TotalOnlyPlatforms?.Contains("instagram") == true ? ["total"] :
                                metric.Granularities.Select(period => period.Value).ToArray())).ToArray())).ToArray();
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("account")]
    public async Task<ActionResult<InstagramAccountMetricPage>> Account([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? metrics, [FromQuery] InstagramMetricPeriod? period, [FromQuery] InstagramAccountMetricGroup? group,
        [FromQuery] InstagramMetricAttribution? attribution, [FromQuery] string? cursor, [FromQuery] int limit = 25,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (metrics?.Length > 4096 || cursor?.Length > 4096 || limit is < 1 or > 100)
            return BadRequest();
        try
        {
            var names = metrics?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var result = await operations.ReadAsync(principal.Value.TenantId, new AccountMetrics(from, to, names, period, group, attribution),
                new(cursor, limit), cancellationToken);
            var page = result.RequirePayload<InstagramProviderGetAccountMetricsResponse>();
            if (!DateOnly.TryParseExact(page.Meta.FromDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var first) ||
                !DateOnly.TryParseExact(page.Meta.ToDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var last))
                return StatusCode(503);
            return new InstagramAccountMetricPage(page.Data.Select(row => new InstagramAccountMetricRow(
                row.Date, row.Username, row.Metrics.Select(metric => new InstagramMetricValue(metric.Key, metric.Value)).ToArray())).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null,
                first, last, page.Meta.Granularity.Value, page.Meta.Attribution.Value, page.Meta.Stale, page.Meta.StaleSince);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static int ProviderStatus(string code) => code switch
    {
        "instagram_metric_invalid_query" or "invalid_request" => 400,
        "instagram_connection_required" or "reconnect_required" => 409,
        "insufficient_permissions" or "analytics_access_required" => 403,
        "rate_limited" => 429,
        _ => 503
    };
}
