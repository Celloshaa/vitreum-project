using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record InstagramMediaCheckRequest(string? Url);
public sealed record InstagramMediaPreparationRequest(Guid RequestId, string? Url, InstagramPostKind Kind);
public sealed record InstagramMediaPreparationReceipt(string State, string? JobId);
public sealed record InstagramMediaPreparationReport(string Status, decimal Done, decimal Total, string? Url, bool? Changed,
    string? MediaType, decimal? OriginalSize, decimal? OutputSize, IReadOnlyList<string> ErrorCodes);
public sealed record InstagramMediaCheck(bool Valid, string? ErrorCode = null, string? MediaType = null,
    string? Format = null, string? ContentType = null, decimal? Size = null, decimal? Width = null,
    decimal? Height = null, string? Inspection = null, decimal? InstagramLimitBytes = null, bool? WithinInstagramLimit = null);
public sealed record InstagramMediaUploadLinkRequest(Guid RequestId);
public sealed record InstagramMediaUploadLinkFile(string Type, string Url, string Filename, decimal Size, string MimeType);
public sealed record InstagramMediaUploadLinkView(string Id, string UploadUrl, string Status, DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt, IReadOnlyList<InstagramMediaUploadLinkFile> Files);
public sealed record InstagramMediaUploadRequest(Guid RequestId, string? Filename, string? ContentType, decimal? Size);
public sealed record InstagramMediaUploadTicket(string Id, string UploadUrl, string Url, decimal ExpiresIn);
public sealed record InstagramMediaUploadCompleteRequest(Guid RequestId, string? UploadId);
public sealed record InstagramMediaUploadResult(string Id, string Url, string Status);
public sealed record InstagramPublishRequest(Guid RequestId, InstagramPost Post);
public sealed record InstagramPostChangeRequest(Guid RequestId, InstagramPostChanges? Changes);
public sealed record InstagramPublishReceipt(string State);
public sealed record InstagramPostRecyclingRequest(Guid RequestId, InstagramPostRecycling? Settings, bool Stop = false);
public enum InstagramPostAction { Retry, HideFromHistory, DeleteUnpublished, EnableComments, DisableComments }
public sealed record InstagramPostActionRequest(Guid RequestId, InstagramPostAction? Action);
public sealed record InstagramPostReviewDecision(Guid RequestId, bool? Approve, string? Comment);
public sealed record InstagramPostUsage(DateOnly Date, long Limit, long Used, long Remaining, DateTimeOffset ResetsAt);
public sealed record InstagramCaptionPollChoice(string Text, decimal VoteShare);
public sealed record InstagramCaptionPollResults(long TotalVotes, string? ExpiresAt, IReadOnlyList<InstagramCaptionPollChoice> Choices);
public sealed record InstagramPostPollView(InstagramCaptionPollResults? Poll);
public sealed record InstagramPublishingIssue(string Severity, string? Code, string Message);
public sealed record InstagramPublishingValidation(bool Valid, decimal? Characters, decimal? CharacterLimit, IReadOnlyList<InstagramPublishingIssue> Issues);
public sealed record InstagramPublishingQuota(bool CanPostMore, decimal Used, decimal Limit, decimal WindowSeconds);
public sealed record InstagramHashtagPost(string Id, string? Caption, string? MediaType, string? MediaProductType,
    string? MediaUrl, string? ThumbnailUrl, string? Permalink, string? Timestamp, decimal? LikeCount, decimal? CommentsCount);
public sealed record InstagramHashtagResult(string Id, string Name, long? RecentlySearchedCount, long WeeklySearchLimit,
    IReadOnlyList<InstagramHashtagPost> Top, IReadOnlyList<InstagramHashtagPost> Recent);
public sealed record InstagramReelSound(string AudioId, string? Title, string? Kind, decimal? DurationMilliseconds,
    string? Artist, string? ArtworkUrl, string? AudioUrl, string? InstagramUsername, string? ProfilePictureUrl,
    bool? AdsEligible, string? InstagramPreviewUrl);

[ApiController]
[Route("api/admin/instagram/posts")]
public sealed class InstagramPublishingController(
    VitreumRequestSession sessions,
    AdminInstagramOperations operations) : AbpControllerBase
{
    private const decimal MaxMediaUploadBytes = 5368709120m;
    private static readonly HashSet<string> AllowedMediaUploadContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp", "image/gif",
        "video/mp4", "video/mpeg", "video/quicktime", "video/avi", "video/x-msvideo", "video/webm", "video/x-m4v",
        "application/pdf", "audio/mpeg", "audio/mp4", "audio/aac", "audio/ogg", "audio/wav", "audio/webm",
        "audio/x-m4a", "application/x-subrip", "text/vtt"
    };

    [HttpGet]
    public async Task<ActionResult<SocialPage<InstagramResource>>> List(
        [FromQuery] string? cursor,
        [FromQuery] int size = 25,
        [FromQuery] InstagramPostStatus? status = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] bool oldestFirst = false,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        var posts = new Posts(status, from, to, oldestFirst);
        if (size is < 1 or > 100 || cursor?.Length > 4096 || !posts.Valid())
            return BadRequest();
        try
        {
            return await operations.ListPostsAsync(principal.Value.TenantId, posts, new(cursor, size), cancellationToken);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> Publish(
        [FromBody] InstagramPublishRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidPost(request.Post) ||
            (request.Post.Options?.CatalogAudio is { } audio &&
                (request.Post.Kind != InstagramPostKind.Reel || request.Post.Media.Count != 1 ||
                 request.Post.Media[0].ContentType is not ("video/mp4" or "video/quicktime") ||
                 string.IsNullOrWhiteSpace(audio.AudioId) || audio.AudioVolume is < 0 or > 100 || audio.VideoVolume is < 0 or > 100)))
            return BadRequest();

        try
        {
            var result = await operations.PublishAsync(
                principal.Value.TenantId, $"admin.customer.publish:{request.RequestId:N}", request.Post, cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Details?.RefusedBeforeExecution == true)
        {
            return BadRequest();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost("validations")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishingValidation>> Validate(
        [FromBody] InstagramPost post, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!ValidPost(post))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new ValidatePost(post), cancellationToken: cancellationToken);
            var validation = result.RequirePayload<InstagramProviderPostValidation>();
            var count = validation.Destinations.Single().Characters;
            return new InstagramPublishingValidation(validation.Valid, count?.Count, count?.Limit,
                validation.Issues.Select(issue => new InstagramPublishingIssue(issue.Severity.Value, issue.Code, issue.Message)).ToArray());
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "provider_rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException error) when (error.Details?.RefusedBeforeExecution == true && error.Code != "instagram_post_validation_scope_mismatch")
        {
            return BadRequest();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost("media/validate")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramMediaCheck>> ValidateMedia([FromBody] InstagramMediaCheckRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.Url is not { Length: <= 4096 } url ||
            !Uri.TryCreate(url, UriKind.Absolute, out var address) ||
            address.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(address.UserInfo))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new Vitreum.Social.ValidateMedia(url), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderMediaValidation validation)
                return StatusCode(503);
            if (validation.Option2 is { Valid: false } rejection)
            {
                var code = rejection.Code.Value switch
                {
                    "MEDIA_UNDECODABLE" => "invalid_media",
                    "MEDIA_URL_UNREACHABLE" => "unreachable",
                    "MEDIA_URL_NOT_ALLOWED" => "address_not_allowed",
                    _ => "validation_failed"
                };
                return new InstagramMediaCheck(false, code);
            }
            if (validation.Option1 is not { Valid: true } check)
                return StatusCode(503);
            var limit = check.PlatformLimits?.GetValueOrDefault("instagram");
            return new InstagramMediaCheck(true, MediaType: check.Type.Value, Format: check.Format,
                ContentType: check.ContentType, Size: check.Size, Width: check.Width, Height: check.Height,
                Inspection: check.Inspection.Value, InstagramLimitBytes: limit?.MaxBytes, WithinInstagramLimit: limit?.WithinLimit);
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost("media/preparations")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramMediaPreparationReceipt>> StartMediaPreparation(
        [FromBody] InstagramMediaPreparationRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || request.Url is not { } url || !ValidHttpsUrl(url) || !Enum.IsDefined(request.Kind))
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.media-preparation:{request.RequestId:N}", new PrepareMedia(url, request.Kind), cancellationToken);
            return new InstagramMediaPreparationReceipt(result.State, result.ResourceId);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(MediaPreparationStatusCode(error.Code));
        }
    }

    [HttpGet("media/preparations/{jobId}")]
    public async Task<ActionResult<InstagramMediaPreparationReport>> ReadMediaPreparation(string jobId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!ValidProviderIdentifier(jobId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new MediaPreparationStatus(jobId), cancellationToken: cancellationToken);
            var job = result.RequirePayload<InstagramProviderJob>().MediaPreparationJob;
            if (job is null || job.Status.Value == "succeeded" && (job.Result is null || !ValidHttpsUrl(job.Result.Url)))
                return StatusCode(503);
            var output = job.Status.Value == "succeeded" ? job.Result : null;
            return new InstagramMediaPreparationReport(job.Status.Value, job.Progress.Done, job.Progress.Total, output?.Url,
                output?.Changed, output?.MediaType.Value, output?.OriginalSize, output?.OutputSize,
                job.Errors.Select(error => error.Code).ToArray());
        }
        catch (SocialProviderException error)
        {
            return StatusCode(MediaPreparationStatusCode(error.Code));
        }
    }

    private static int MediaPreparationStatusCode(string code) => code switch
    {
        "invalid_request" or "invalid_field_value" => 400,
        "insufficient_permissions" => 403,
        "instagram_media_preparation_not_found" or "resource_not_found" => 404,
        "command_intent_conflict" or "instagram_connection_required" or "reconnect_required" => 409,
        "rate_limited" => 429,
        _ => 503
    };

    [HttpPost("media/uploads")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramMediaUploadTicket>> CreateMediaUpload(
        [FromBody] InstagramMediaUploadRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);

        var filename = request.Filename?.Trim();
        var contentType = request.ContentType?.Trim().ToLowerInvariant();
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(filename) ||
            contentType is null || !AllowedMediaUploadContentTypes.Contains(contentType) ||
            (request.Size is { } size && (size < 0 || size > MaxMediaUploadBytes || size != decimal.Truncate(size))))
            return BadRequest();

        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.media-upload:{request.RequestId:N}",
                new BeginUpload(filename, contentType, (long?)request.Size), cancellationToken);
            if (result is not { ResourceId: { Length: > 0 } id,
                    Media: { UploadUrl: { } uploadUrl, UploadExpiresAt: { } expiry } upload })
                return StatusCode(503);
            var remaining = Math.Floor((expiry - DateTimeOffset.UtcNow).TotalSeconds);
            if (remaining <= 0)
                return StatusCode(410);
            return new InstagramMediaUploadTicket(id, uploadUrl, upload.Url, (decimal)remaining);
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException error) when (error.Details?.RefusedBeforeExecution == true)
        {
            return BadRequest();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost("media/uploads/complete")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramMediaUploadResult>> CompleteMediaUpload(
        [FromBody] InstagramMediaUploadCompleteRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidOpaqueProviderIdentifier(request.UploadId))
            return BadRequest();

        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.media-upload-complete:{request.RequestId:N}",
                new CompleteUpload(request.UploadId!), cancellationToken);
            if (result is not { ResourceId: { Length: > 0 } id, Media: { Status: { Length: > 0 } status } completed })
                return StatusCode(503);
            return new InstagramMediaUploadResult(id, completed.Url, status);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_media_upload_not_found")
        {
            return NotFound();
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException error) when (error.Details?.RefusedBeforeExecution == true)
        {
            return BadRequest();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost("media/upload-links")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramMediaUploadLinkView>> CreateMediaUploadLink(
        [FromBody] InstagramMediaUploadLinkRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty)
            return BadRequest();

        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.media-upload-link:{request.RequestId:N}",
                new Vitreum.Social.CreateMediaUploadLink(), cancellationToken);
            if (result.ResourceId is not { Length: > 0 } linkId)
                return StatusCode(503);
            return await ReadMediaUploadLink(principal.Value.TenantId, linkId, cancellationToken);
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("media/upload-links/{uploadLinkId}")]
    public async Task<ActionResult<InstagramMediaUploadLinkView>> GetMediaUploadLink(
        string uploadLinkId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!ValidProviderIdentifier(uploadLinkId))
            return BadRequest();

        try
        {
            return await ReadMediaUploadLink(principal.Value.TenantId, uploadLinkId, cancellationToken);
        }
        catch (SocialProviderException error) when (error.Code is "resource_not_found" or "instagram_media_upload_not_found")
        {
            return NotFound();
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    private async Task<ActionResult<InstagramMediaUploadLinkView>> ReadMediaUploadLink(Guid tenantId, string uploadLinkId,
        CancellationToken cancellationToken)
    {
        var result = await operations.ReadAsync(tenantId, new MediaUploadLink(uploadLinkId), cancellationToken: cancellationToken);
        if (result.Payload is not InstagramProviderMediaUploadLink link || ProjectUploadLink(link) is not { } projection)
            return StatusCode(503);
        return projection;
    }

    [HttpGet("daily-usage")]
    public async Task<ActionResult<InstagramPostUsage>> DailyUsage(
        [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new DailyUsage(date), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderAccountDailyPostUsage usage)
                return StatusCode(503);
            return new InstagramPostUsage(usage.Date, usage.Limit, usage.Used, usage.Remaining, usage.ResetsAt);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("{postId}/poll")]
    public async Task<ActionResult<InstagramPostPollView>> ReadPostPoll(string postId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (!ValidPostId(postId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new PostPoll(postId), cancellationToken: cancellationToken);
            var poll = result.RequirePayload<InstagramProviderPostPoll>().Poll;
            return new InstagramPostPollView(poll is null ? null : new(poll.TotalVotes, poll.ExpiresAt,
                poll.Options.Select(choice => new InstagramCaptionPollChoice(choice.Text, choice.VotesPercentage)).ToArray()));
        }
        catch (SocialProviderException error) when (error.Code == "instagram_poll_account_unsupported")
        {
            return StatusCode(403);
        }
        catch (SocialProviderException error) when (error.Code is "instagram_post_not_found" or "provider_not_found")
        {
            return NotFound();
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "provider_rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost("{postId}/review")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> Review(string postId,
        [FromBody] InstagramPostReviewDecision decision, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (decision.RequestId == Guid.Empty || decision.Approve is not { } approve || decision.Comment?.Length > 2000 ||
            !ValidPostId(postId))
            return BadRequest();
        return await WritePostCommand(principal.Value.TenantId, $"admin.customer.post-review:{decision.RequestId:N}",
            new ReviewPost(postId, approve, decision.Comment), cancellationToken);
    }

    [HttpPost("{postId}/recycling")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> ChangeRecycling(string postId,
        [FromBody] InstagramPostRecyclingRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || request.Stop == (request.Settings is not null) ||
            !ValidPostId(postId))
            return BadRequest();
        if (request.Settings?.CaptionVariations?.Any(caption => string.IsNullOrWhiteSpace(caption) || caption.Length > 2200) == true)
            return BadRequest();
        InstagramCommand command = request.Settings is { } settings
            ? new SetPostRecycling(postId, settings)
            : new StopPostRecycling(postId);
        return await WritePostCommand(principal.Value.TenantId, $"admin.customer.post-recycling:{request.RequestId:N}",
            command, cancellationToken);
    }

    [HttpPatch("{postId}")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> EditUnpublishedPost(string postId,
        [FromBody] InstagramPostChangeRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidPostId(postId) || request.Changes is null)
            return BadRequest();
        return await WritePostCommand(principal.Value.TenantId, $"admin.customer.post-edit:{request.RequestId:N}",
            new UpdatePost(postId, Changes: request.Changes), cancellationToken);
    }

    [HttpPost("{postId}/actions")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> ChangePost(string postId,
        [FromBody] InstagramPostActionRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidPostId(postId))
            return BadRequest();

        InstagramCommand? command = request.Action switch
        {
            InstagramPostAction.Retry => new RetryPost(postId),
            InstagramPostAction.HideFromHistory => new HidePostFromPublishingHistory(postId),
            InstagramPostAction.DeleteUnpublished => new DeletePost(postId),
            InstagramPostAction.EnableComments => new SetPostCommentSettings(postId, true),
            InstagramPostAction.DisableComments => new SetPostCommentSettings(postId, false),
            _ => null
        };
        if (command is null)
            return BadRequest();
        return await WritePostCommand(principal.Value.TenantId, $"admin.customer.post-action:{request.RequestId:N}",
            command, cancellationToken);
    }

    private static bool ValidPostId(string postId) =>
        postId.Length is >= 1 and <= 128 && postId.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');

    private async Task<ActionResult<InstagramPublishReceipt>> WritePostCommand(
        Guid tenantId, string commandIdentity, InstagramCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var result = await operations.ExecuteAsync(tenantId, commandIdentity, command, cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error) when (error.Code is "instagram_post_not_found" or "resource_not_found")
        {
            return NotFound();
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required" or "invalid_resource_state" or "duplicate_content" or "instagram_post_not_editable")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code == "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException error) when (error.Code is "instagram_invalid_recycling" or "instagram_post_invalid_changes")
        {
            return BadRequest();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("publishing-quota")]
    public async Task<ActionResult<InstagramPublishingQuota>> PublishingQuota(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new PublishingLimits(), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderPublishingLimits { Option1: { Platform: "instagram" } quota })
                return StatusCode(503);
            return new InstagramPublishingQuota(quota.CanPostMore, quota.QuotaUsage, quota.QuotaTotal, quota.QuotaDurationSeconds);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("hashtag-research")]
    public async Task<ActionResult<InstagramHashtagResult>> HashtagResearch(
        [FromQuery] string? hashtag, [FromQuery] int limit = 24, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        var term = hashtag?.Trim();
        if (term?.StartsWith('#') == true)
            term = term[1..];
        if (term is null || term.Length is < 1 or > 100 || !term.EnumerateRunes().All(ch => ch.Value == '_' || System.Text.Rune.IsLetterOrDigit(ch)) ||
            limit is < 1 or > 50)
            return BadRequest();

        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new HashtagPosts(term), new(Size: limit), cancellationToken);
            if (result.Payload is not InstagramProviderInstagramHashtagResearch research)
                return StatusCode(503);
            return new InstagramHashtagResult(research.Hashtag.Id, research.Hashtag.Name, research.RecentlySearchedCount,
                research.WeeklySearchLimit, research.TopMedia.Select(HashtagPost).ToArray(), research.RecentMedia.Select(HashtagPost).ToArray());
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code is "instagram_business_account_unresolved" or "platform_not_supported" or "insufficient_permissions")
        {
            return StatusCode(403);
        }
        catch (SocialProviderException error) when (error.Code is "instagram_hashtag_search_limit_reached" or "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    private static InstagramHashtagPost HashtagPost(InstagramProviderInstagramHashtagMedia post) => new(
        post.Id, post.Caption, post.MediaType, post.MediaProductType, post.MediaUrl, post.ThumbnailUrl, post.Permalink,
        post.Timestamp, post.LikeCount, post.CommentsCount);

    [HttpGet("sounds")]
    public async Task<ActionResult<InstagramReelSound[]>> ListSounds([FromQuery] int kind = (int)InstagramSoundKind.Music,
        [FromQuery] string? search = null, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!Enum.IsDefined((InstagramSoundKind)kind) || search?.Length > 200)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new AccountSounds((InstagramSoundKind)kind, string.IsNullOrWhiteSpace(search) ? null : search.Trim()),
                cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderListSoundsResponse sounds ||
                sounds.Data.Any(sound => sound.Option1 is not { Platform: "instagram" }))
                return StatusCode(503);
            return sounds.Data.Select(sound => MapSound(sound.Option1!)).ToArray();
        }
        catch (SocialProviderException error)
        {
            return StatusCode(SoundErrorStatus(error.Code));
        }
    }

    [HttpGet("sounds/{audioId}")]
    public async Task<ActionResult<InstagramReelSound>> GetSound(string audioId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (audioId.Length is < 1 or > 30 || !audioId.All(char.IsAsciiDigit))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new AccountSound(audioId), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderSound { Option1: { Platform: "instagram" } sound })
                return StatusCode(503);
            return MapSound(sound);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(SoundErrorStatus(error.Code));
        }
    }

    private static InstagramReelSound MapSound(InstagramProviderSoundOption1 sound) => new(
        sound.AudioId, sound.Title, sound.AudioType?.Value, sound.DurationInMs, sound.DisplayArtist,
        sound.CoverArtworkThumbnailUrl, sound.DownloadUrl, sound.IgUsername, sound.ProfilePictureUrl,
        sound.IsAdsEligible, sound.OnPlatformAudioPreviewLink);

    private static int SoundErrorStatus(string code) => code switch
    {
        "instagram_connection_required" or "reconnect_required" => 409,
        "instagram_business_account_unresolved" or "platform_not_supported" or "insufficient_permissions" => 403,
        "resource_not_found" => 404,
        "rate_limited" => 429,
        _ => 503
    };

    private static InstagramMediaUploadLinkView? ProjectUploadLink(InstagramProviderMediaUploadLink link)
    {
        if (!ValidHttpsUrl(link.UploadUrl) ||
            !DateTimeOffset.TryParse(link.ExpiresAt, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                out var expiresAt) ||
            !DateTimeOffset.TryParse(link.CreatedAt, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                out var createdAt))
            return null;

        DateTimeOffset? completedAt = null;
        if (link.CompletedAt is not null)
        {
            if (!DateTimeOffset.TryParse(link.CompletedAt, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var parsedCompletedAt))
                return null;
            completedAt = parsedCompletedAt;
        }

        if (link.Files.Any(file => !ValidHttpsUrl(file.Url)))
            return null;
        var files = link.Files.Select(file => new InstagramMediaUploadLinkFile(
            file.Type.Value, file.Url, file.Filename, file.Size, file.MimeType)).ToArray();
        return new InstagramMediaUploadLinkView(link.Id, link.UploadUrl, link.Status.Value, expiresAt,
            createdAt, completedAt, files);
    }

    private static bool ValidOpaqueProviderIdentifier(string? value) =>
        value is { Length: >= 1 and <= 4096 } && value == value.Trim() && value.All(ch => !char.IsControl(ch));

    private static bool ValidProviderIdentifier(string value) =>
        value.Length is >= 1 and <= 200 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');

    private static bool ValidHttpsUrl(string value) =>
        value.Length <= 4096 && Uri.TryCreate(value, UriKind.Absolute, out var address) &&
        address.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(address.UserInfo);

    private static bool ValidPost(InstagramPost? post) =>
        post is { Media.Count: >= 1 and <= 10 } && Enum.IsDefined(post.Kind) &&
        post.Text?.Length is not > 2200 && post.Media.All(item => item is not null &&
            Uri.TryCreate(item.Url, UriKind.Absolute, out var url) &&
            url.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(url.UserInfo) &&
            (item.ContentType is "image/jpeg" or "image/png" or "video/mp4" or "video/quicktime"));
}
