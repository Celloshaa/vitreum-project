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
            return StatusCode(error.Code switch
            {
                "instagram_queue_invalid_query" or "invalid_request" => 400,
                "instagram_queue_scope_mismatch" or "queue_not_found" or "resource_not_found" => 404,
                "instagram_connection_required" or "reconnect_required" or "invalid_resource_state" => 409,
                "insufficient_permissions" => 403,
                "rate_limited" => 429,
                _ => 503
            });
        }
    }

    private static bool ValidQueueId(string value) =>
        value.Length is >= 1 and <= 128 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');

    private static InstagramPublishingQueueRow QueueRow(InstagramProviderQueue queue) =>
        new(queue.Id, queue.Name, queue.Description, queue.Timezone, queue.Active, queue.IsDefault,
            queue.Slots.Select(slot => new InstagramPublishingQueueSlot(slot.DayOfWeek, slot.Time)).ToArray());
}
