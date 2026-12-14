using System.Globalization;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record InstagramPostMetricMedia(string Type, string? Url, string? Thumbnail, string? AltText, string? Availability, string? UnavailableReason);
public sealed record InstagramPostMetricContent(string? Caption, bool ContentNotRetained, string? Thumbnail, string? MediaType,
    string? Format, decimal? VideoDurationSeconds, bool? AiGenerated, bool? SharedToFeed, string? AudioType, IReadOnlyList<InstagramPostMetricMedia> Media);
public sealed record InstagramPostMetricSample(string SyncedAt, decimal Views, decimal Likes, decimal Comments, decimal? Shares,
    decimal? Saves, decimal? WatchSeconds, decimal? CompletionRate);
public sealed record InstagramPostMetricSignal(string Code, decimal Weight);
public sealed record InstagramPostMetricAuthenticity(long Score, decimal Confidence, string ComputedAt, string Version,
    long SampleCount, IReadOnlyList<InstagramPostMetricSignal> Signals);
public sealed record InstagramPostMetricRow(string? Id, string? ExternalId, string? NativeId, string? Permalink, string? Period,
    string? PublishedAt, string? UpdatedAt, string? Status, string? StatusReason, bool? Owned, bool? Ad, bool? Deleted, string? Group,
    long? PostCount, InstagramPostMetricContent? Content, InstagramPostMetricAuthenticity? Authenticity,
    IReadOnlyList<InstagramPostMetricSample>? Samples, IReadOnlyList<InstagramMetricValue> Values);
public sealed record InstagramPostMetricReport(IReadOnlyList<InstagramPostMetricRow> Items, string? NextCursor,
    string? ChangeCursor, bool HasMoreChanges, string? From, string? To, string Period, IReadOnlyList<string> MissingIds,
    long? Total, bool RefreshRequested, bool Stale, string? StaleSince);

internal static class InstagramPostMetricProjection
{
    internal static InstagramPostMetricReport View(InstagramProviderGetPostMetricsResponse response, bool changes)
    {
        var meta = response.Meta;
        return new(response.Data.Select(View).ToArray(),
            !changes && response.Pagination.HasMore ? response.Pagination.NextCursor : null,
            changes ? response.Pagination.NextCursor : null, changes && response.Pagination.HasMore, meta.FromDate, meta.ToDate,
            meta.Granularity.Value, meta.MissingIds, meta.Total, meta.SyncRequestedAccountIds is { Count: > 0 }, meta.Stale, meta.StaleSince);
    }

    private static InstagramPostMetricRow View(InstagramProviderGetPostMetricsResponseDataItemUnion row)
    {
        if (row.Option1 is { } post)
            return new(post.PostId, post.ExternalPostId, post.PlatformPostId, post.PlatformPostUrl, post.Date, post.PublishedAt,
                post.LastSyncedAt, post.SyncStatus.Value, post.SyncError?.Code, post.IsOwner, post.IsAd, null, null, null,
                ViewContent(post.Post), ViewAuthenticity(post.Authenticity), post.Samples?.Select(sample =>
                    new InstagramPostMetricSample(sample.SyncedAt, sample.Views, sample.Likes, sample.Comments,
                        sample.Shares, sample.Saves, sample.WatchSeconds, sample.CompletionRate)).ToArray(), Values(post.Metrics));
        if (row.Option6 is { } change)
            return new(null, change.ExternalPostId, change.PlatformPostId, null, null, change.PublishedAt, change.SyncedAt, null,
                null, null, null, change.Deleted, null, null, null, null, null, Values(change.Metrics));
        return row.Option2 is { } perPost ? Aggregate("Post", perPost.Publications, perPost.Metrics, perPost.PostId, perPost.ExternalPostId) :
            row.Option3 is { } slot ? Aggregate(string.Create(CultureInfo.InvariantCulture, $"Day {slot.DayOfWeek} at {slot.Hour}:00 UTC"), slot.PostCount, slot.Metrics) :
            row.Option4 is { } age ? Aggregate(age.PostAge, age.PostCount, age.Metrics) :
            row.Option5 is { } format ? Aggregate(format.Format.Value, format.PostCount, format.Metrics) :
            throw new SocialProviderException("instagram_post_metric_scope_mismatch");
    }

    private static InstagramPostMetricRow Aggregate(string group, long count, IReadOnlyDictionary<string, decimal?> metrics,
        string? id = null, string? externalId = null) =>
        new(id, externalId, null, null, null, null, null, null, null, null, null, null, group, count, null, null, null, Values(metrics));

    private static InstagramPostMetricContent? ViewContent(InstagramProviderPostMetricContent? post) =>
        post is null ? null : new(post.ContentNotRetained == true ? null : post.Content, post.ContentNotRetained == true,
            post.ContentNotRetained == true ? null : post.ThumbnailUrl, post.MediaType, post.MediaProductType,
            post.VideoDurationSeconds, post.IsAiGenerated, post.IsSharedToFeed, post.MediaAudioType,
            post.ContentNotRetained == true ? [] : post.MediaItems.Select(media => new InstagramPostMetricMedia(
                media.Type, media.Url, media.Thumbnail, media.AltText, media.MediaStatus?.Value, media.UnavailableReason?.Value)).ToArray());

    private static InstagramPostMetricAuthenticity? ViewAuthenticity(InstagramProviderPostMetricAuthenticity? authenticity) =>
        authenticity is null ? null : new(authenticity.Score, authenticity.Confidence, authenticity.ComputedAt, authenticity.Version,
            authenticity.SampleCount, authenticity.Reasons.Select(reason => new InstagramPostMetricSignal(reason.Code, reason.Weight)).ToArray());

    private static InstagramMetricValue[] Values(IReadOnlyDictionary<string, decimal?> values) =>
        values.Select(metric => new InstagramMetricValue(metric.Key, metric.Value)).ToArray();
}
