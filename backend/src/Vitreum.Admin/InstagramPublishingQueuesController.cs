using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramPublishingQueueSlot(decimal DayOfWeek, string Time);
public sealed record InstagramPublishingQueueRow(string Id, string Name, string? Description, string TimeZone, bool Active,
    bool IsDefault, IReadOnlyList<InstagramPublishingQueueSlot> Slots);
public sealed record InstagramPublishingQueuePage(IReadOnlyList<InstagramPublishingQueueRow> Items, string? NextCursor);
public sealed record InstagramPublishingQueuePreview(string TimeZone, IReadOnlyList<string> Times);
public sealed record InstagramPublishingQueueCreate(Guid RequestId, InstagramQueueSettings Settings);
public sealed record InstagramPublishingQueueUpdate(Guid RequestId, InstagramQueueChanges Changes);
public sealed record InstagramPublishingQueueSaveReceipt(string State, string? QueueId);
public sealed record InstagramPublishingQueueJobRequest(Guid RequestId);
public sealed record InstagramPublishingQueueJobReceipt(string State, string? JobId);
public sealed record InstagramPublishingQueueJobReport(string Operation, string Status, decimal Done, decimal Total,
    decimal? QueuesDeleted, decimal? PostsUnqueued, decimal? PostsRescheduled, decimal? SkippedDailyLimit, IReadOnlyList<string> ErrorCodes);

[ApiController]
[Route("api/admin/instagram/publishing-queues")]
public sealed class InstagramPublishingQueuesController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public Task<ActionResult<InstagramPublishingQueuePage>> List([FromQuery] string? cursor, [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default) =>
        Read(new PublishingQueues(), result =>
        {
            var page = result.RequirePayload<InstagramProviderListQueuesResponse>();
            return new InstagramPublishingQueuePage(page.Data.Select(QueueRow).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }, cursor is not { Length: > 4096 } && limit is >= 1 and <= 100, cancellationToken, new(cursor, limit));

    [HttpGet("{queueId}")]
    public Task<ActionResult<InstagramPublishingQueueRow>> Get(string queueId, CancellationToken cancellationToken) =>
        Read(new PublishingQueueDetails(queueId), result => QueueRow(result.RequirePayload<InstagramProviderQueue>()),
            ValidQueueId(queueId), cancellationToken);

    [HttpGet("{queueId}/slots")]
    public Task<ActionResult<InstagramPublishingQueuePreview>> Preview(string queueId, [FromQuery] int? count,
        CancellationToken cancellationToken) =>
        Read(new PublishingQueueSlots(queueId, count), result =>
        {
            var preview = result.RequirePayload<InstagramProviderQueueSlotPreview>();
            return new InstagramPublishingQueuePreview(preview.Timezone, preview.Slots);
        }, ValidQueueId(queueId) && (count is null or >= 1 and <= 100), cancellationToken);

    [HttpGet("{queueId}/slots/next")]
    public Task<ActionResult<InstagramPublishingQueuePreview>> Next(string queueId, CancellationToken cancellationToken) =>
        Read(new NextPublishingQueueSlot(queueId), result =>
        {
            var preview = result.RequirePayload<InstagramProviderNextQueueSlot>();
            return new InstagramPublishingQueuePreview(preview.Timezone, [preview.Slot]);
        }, ValidQueueId(queueId), cancellationToken);

    [HttpPost]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramPublishingQueueSaveReceipt>> Create([FromBody] InstagramPublishingQueueCreate request,
        CancellationToken cancellationToken) =>
        Write(request.RequestId, new CreatePublishingQueueCommand(request.Settings),
            request.Settings is not null && ValidName(request.Settings.Name) && ValidZone(request.Settings.TimeZone) &&
            ValidSlots(request.Settings.Slots) && request.Settings.Description is not { Length: > 500 },
            QueueReceipt, cancellationToken);

    [HttpPatch("{queueId}")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramPublishingQueueSaveReceipt>> Update(string queueId, [FromBody] InstagramPublishingQueueUpdate request,
        CancellationToken cancellationToken) =>
        Write(request.RequestId, new UpdatePublishingQueueCommand(queueId, request.Changes),
            ValidQueueId(queueId) && ValidChanges(request.Changes), QueueReceipt, cancellationToken);

    [HttpPost("{queueId}/removal")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramPublishingQueueJobReceipt>> Remove(string queueId, [FromBody] InstagramPublishingQueueJobRequest request,
        CancellationToken cancellationToken) =>
        Write(request.RequestId, new DeletePublishingQueueCommand(queueId), ValidQueueId(queueId), JobReceipt, cancellationToken);

    [HttpPost("removal")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramPublishingQueueJobReceipt>> RemoveAll([FromBody] InstagramPublishingQueueJobRequest request,
        CancellationToken cancellationToken) =>
        Write(request.RequestId, new DeleteAllPublishingQueues(), true, JobReceipt, cancellationToken);

    [HttpPost("{queueId}/reschedule")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramPublishingQueueJobReceipt>> Reschedule(string queueId,
        [FromBody] InstagramPublishingQueueJobRequest request, CancellationToken cancellationToken) =>
        Write(request.RequestId, new RescheduleQueuedPosts(queueId), ValidQueueId(queueId), JobReceipt, cancellationToken);

    [HttpGet("jobs/{jobId}")]
    public Task<ActionResult<InstagramPublishingQueueJobReport>> Status(string jobId, CancellationToken cancellationToken) =>
        Read(new PublishingQueueJob(jobId), result => QueueJobReport(result.RequirePayload<InstagramProviderJob>()),
            ValidQueueId(jobId), cancellationToken);

    private async Task<ActionResult<T>> Write<T>(Guid requestId, InstagramCommand command, bool valid,
        Func<InstagramWriteResult, T> map, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!valid || requestId == Guid.Empty)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.publishing-queue:{requestId:N}",
                command, cancellationToken);
            return Ok(map(result));
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private async Task<ActionResult<T>> Read<T>(InstagramRead request, Func<InstagramProviderResult, T> map, bool valid,
        CancellationToken cancellationToken, SocialPageRequest? page = null)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!valid)
            return BadRequest();
        try
        {
            return Ok(map(await operations.ReadAsync(principal.Value.TenantId, request, page, cancellationToken)));
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private static bool ValidQueueId(string value) =>
        value.Length is >= 1 and <= 128 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');

    private static bool ValidName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 100;

    private static bool ValidZone(string? zone) =>
        !string.IsNullOrWhiteSpace(zone) && zone.Length <= 128 && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _);

    private static bool ValidSlots(IReadOnlyList<InstagramQueueSlot>? slots) =>
        slots is { Count: > 0 } && slots.All(slot => slot is not null && Enum.IsDefined(slot.Day) && slot.Time.Ticks % TimeSpan.TicksPerMinute == 0);

    private static bool ValidChanges(InstagramQueueChanges? changes) =>
        changes is not null &&
        (changes.Name is not null || changes.TimeZone is not null || changes.Slots is not null || changes.Description is not null ||
         changes.ClearDescription || changes.Active.HasValue || changes.MakeDefault) &&
        (changes.Name is null || ValidName(changes.Name)) &&
        (changes.TimeZone is null || ValidZone(changes.TimeZone)) &&
        (changes.Slots is null || ValidSlots(changes.Slots)) &&
        changes.Description is not { Length: > 500 } && !(changes.ClearDescription && changes.Description is not null);

    private static int ProviderStatus(string code) => code switch
    {
        "instagram_queue_invalid_query" or "invalid_request" or "invalid_field_value" => 400,
        "instagram_queue_scope_mismatch" or "instagram_queue_job_not_found" or "queue_not_found" or "job_not_found" or "resource_not_found" => 404,
        "instagram_connection_required" or "reconnect_required" or "invalid_resource_state" or "queue_name_conflict" or "command_intent_conflict" => 409,
        "insufficient_permissions" or "profile_over_limit" => 403,
        "rate_limited" => 429,
        _ => 503
    };

    private static InstagramPublishingQueueRow QueueRow(InstagramProviderQueue queue) =>
        new(queue.Id, queue.Name, queue.Description, queue.Timezone, queue.Active, queue.IsDefault,
            queue.Slots.Select(slot => new InstagramPublishingQueueSlot(slot.DayOfWeek, slot.Time)).ToArray());

    private static InstagramPublishingQueueSaveReceipt QueueReceipt(InstagramWriteResult result) => new(result.State, result.ResourceId);

    private static InstagramPublishingQueueJobReceipt JobReceipt(InstagramWriteResult result) => new(result.State, result.ResourceId);

    private static InstagramPublishingQueueJobReport QueueJobReport(InstagramProviderJob job) => job switch
    {
        { QueueDeleteJob: { } deleted } => new("delete", deleted.Status.Value, deleted.Progress.Done, deleted.Progress.Total,
            deleted.Result is null ? null : deleted.Result.Deleted ? 1 : 0, deleted.Result?.PostsUnqueued, null, null,
            deleted.Errors.Select(error => error.Code).ToArray()),
        { QueueDeleteAllJob: { } deleted } => new("delete_all", deleted.Status.Value, deleted.Progress.Done, deleted.Progress.Total,
            deleted.Result?.QueuesDeleted, deleted.Result?.PostsUnqueued, null, null, deleted.Errors.Select(error => error.Code).ToArray()),
        { QueueReshuffleJob: { } rescheduled } => new("reschedule", rescheduled.Status.Value, rescheduled.Progress.Done, rescheduled.Progress.Total,
            null, null, rescheduled.Result?.ReshuffledCount, rescheduled.Result?.SkippedDailyLimit,
            rescheduled.Errors.Select(error => error.Code).ToArray()),
        _ => throw new SocialProviderException("instagram_queue_job_not_found")
    };
}
