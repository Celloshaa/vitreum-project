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
public sealed record InstagramInsightRow(string? Date, string? Breakdown, string? Dimension, IReadOnlyList<InstagramMetricValue> Values);
public sealed record InstagramUnavailableInsight(string Metric, string Reason);
public sealed record InstagramInsightUnit(string Metric, string Unit, string? Currency);
public sealed record InstagramInsightReport(IReadOnlyList<InstagramInsightRow> Items, string? From, string? To,
    string Period, string Group, string? Timeframe, IReadOnlyList<InstagramUnavailableInsight> Unavailable,
    IReadOnlyList<InstagramInsightUnit> Units, bool Cached, bool Stale, string? StaleSince, string? DataDelay,
    string? ProvisionalSince, string? LastSyncedAt, bool SyncPending);
public sealed record InstagramInboxMetricRow(string Date, string? AccountUsername, string? AccountName, string? Source,
    string? ConversationId, string? ParticipantUsername, string? ParticipantName, long? DayOfWeek, long? Hour,
    string? ResponseTimeBucket, long? ResponseTimeLowerSeconds, long? ResponseTimeUpperSeconds,
    string? FirstMessageAt, string? LastMessageAt, IReadOnlyList<InstagramMetricValue> Values);
public sealed record InstagramInboxMetricReport(IReadOnlyList<InstagramInboxMetricRow> Items, string? NextCursor,
    string From, string To, string Period, IReadOnlyList<string> Groups, long? Total, bool TotalIsCapped, bool Stale, string? StaleSince);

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
                .Where(entry => entry.Entity.Value is "accounts" or "posts" or "insights" or "inbox" or "tracking")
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
            var names = MetricNames(metrics);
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

    [HttpGet("insights")]
    public async Task<ActionResult<InstagramInsightReport>> LiveInsights([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? platformPostId, [FromQuery] string? metrics, [FromQuery] InstagramInsightPeriod? period,
        [FromQuery] InstagramInsightGroup? group, [FromQuery] string? breakdown, [FromQuery] InstagramInsightTimeframe? timeframe,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (metrics is { Length: > 4096 } || breakdown is { Length: > 4096 })
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new Insights(from, to, platformPostId?.Trim(), MetricNames(metrics), period, group, MetricNames(breakdown), timeframe),
                cancellationToken: cancellationToken);
            var page = result.RequirePayload<InstagramProviderGetInsightsMetricsResponse>();
            var meta = page.Meta;
            return new InstagramInsightReport(page.Data.Select(row => new InstagramInsightRow(
                row.Date, row.Breakdown, row.Dimension,
                row.Metrics.Select(metric => new InstagramMetricValue(metric.Key, metric.Value)).ToArray())).ToArray(),
                meta.FromDate, meta.ToDate, meta.Granularity.Value, meta.GroupBy, meta.Timeframe?.Value,
                meta.UnavailableMetrics.Select(item => new InstagramUnavailableInsight(item.Metric, item.Reason)).ToArray(),
                meta.Units.Select(unit => new InstagramInsightUnit(unit.Key, unit.Value.Unit, unit.Value.Currency)).ToArray(),
                meta.Cached, meta.Stale, meta.StaleSince, meta.DataDelay, meta.ProvisionalSince, meta.LastSyncedAt, meta.SyncPending == true);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("inbox")]
    public async Task<ActionResult<InstagramInboxMetricReport>> Inbox([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? metrics, [FromQuery] string? conversationIds, [FromQuery] string? groups,
        [FromQuery] string? source, [FromQuery] InstagramMetricPeriod? period, [FromQuery] string? sort,
        [FromQuery] string? includes, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (metrics?.Length > 4096 || cursor?.Length > 4096 || conversationIds?.Length > 6500 ||
            groups?.Length > 100 || includes?.Length > 100 || sort?.Length > 40 || limit is < 1 or > 1000)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new InboxMetrics(from, to, MetricNames(metrics), MetricNames(conversationIds), MetricNames(groups), source, period, sort,
                    MetricNames(includes), limit), new(cursor), cancellationToken);
            var page = result.RequirePayload<InstagramProviderGetInboxMetricsResponse>();
            var meta = page.Meta;
            return new InstagramInboxMetricReport(page.Data.Select(row => new InstagramInboxMetricRow(
                row.Date, row.Account?.Username, row.Account?.DisplayName, row.Source, row.ConversationId,
                row.Conversation?.ParticipantUsername, row.Conversation?.ParticipantName, row.DayOfWeek, row.Hour, row.ResponseTimeBucket?.Label,
                row.ResponseTimeBucket?.LowerSeconds, row.ResponseTimeBucket?.UpperSeconds, row.FirstMessageAt, row.LastMessageAt,
                row.Metrics.Select(metric => new InstagramMetricValue(metric.Key, metric.Value)).ToArray())).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null, meta.FromDate, meta.ToDate, meta.Granularity.Value,
                meta.GroupBy, meta.Total, meta.TotalIsCapped, meta.Stale, meta.StaleSince);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("posts")]
    public async Task<ActionResult<InstagramPostMetricReport>> Posts([FromQuery] string? postId, [FromQuery] string? platformPostId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? metrics, [FromQuery] InstagramPostMetricGroup? group,
        [FromQuery] InstagramInsightPeriod? period, [FromQuery] InstagramPostMetricOrigin? origin, [FromQuery] string? tags,
        [FromQuery] string? sort, [FromQuery] string? includes, [FromQuery] string? changedSince, [FromQuery] string? cursor,
        [FromQuery] bool syncedOnly = false, [FromQuery] int limit = 25, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (postId?.Length > 20_100 || platformPostId?.Length > 20_100 || metrics?.Length > 4096 ||
            tags?.Length > 4020 || sort?.Length > 48 || includes?.Length > 100 || changedSince?.Length > 4096 ||
            cursor?.Length > 4096 || limit is < 1 or > 100)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new PostMetrics(TrimmedIds(postId), from, to, TrimmedIds(platformPostId), MetricNames(metrics), group, period, origin, MetricNames(tags),
                    sort, MetricNames(includes), syncedOnly, changedSince), new(cursor, limit), cancellationToken);
            return InstagramPostMetricProjection.View(result.RequirePayload<InstagramProviderGetPostMetricsResponse>(), changedSince is not null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private static string[]? MetricNames(string? value) =>
        value?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string? TrimmedIds(string? value) =>
        value is null ? null : string.Join(',', value.Split(',', StringSplitOptions.TrimEntries));

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static int ProviderStatus(string code) => code switch
    {
        "instagram_metric_invalid_query" or "invalid_request" or "invalid_field_value" => 400,
        "instagram_connection_required" or "reconnect_required" => 409,
        "instagram_conversation_not_found" or "provider_not_found" => 404,
        "insufficient_permissions" or "analytics_access_required" => 403,
        "rate_limited" => 429,
        _ => 503
    };
}
