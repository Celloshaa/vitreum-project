using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Social;

public sealed record CapabilityMapCommentDto(
    Guid Id,
    string ItemType,
    string ItemId,
    string Body,
    string AuthorLabel,
    DateTimeOffset CreatedAtUtc);

public sealed record CapabilityMapCommentCollection(
    DateTimeOffset RetrievedAtUtc,
    string? ItemType,
    string? ItemId,
    IReadOnlyList<CapabilityMapCommentDto> Comments);

public sealed record CreateCapabilityMapCommentRequest(string? ItemType, string? ItemId, string? Body);

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/capability-map/comments")]
public sealed class CapabilityMapCommentsController(
    VitreumRequestSession sessions,
    CapabilityMapCommentStore comments,
    VitreumIdentityService identity) : AbpControllerBase
{
    private const int MaxBodyLength = 8000;
    private static readonly HashSet<string> ItemTypes = ["area", "operation", "event", "decision"];

    [HttpGet]
    public async Task<ActionResult<CapabilityMapCommentCollection>> List(
        [FromQuery] string? itemType,
        [FromQuery] string? itemId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);

        var hasType = !string.IsNullOrEmpty(itemType);
        var hasId = !string.IsNullOrEmpty(itemId);
        if (hasType != hasId)
            return BadRequest();
        string? normalizedType = null;
        string? normalizedId = null;
        if (hasType)
        {
            if (!TryNormalizeItem(itemType, itemId, out normalizedType, out normalizedId))
                return BadRequest();
        }

        var rows = await comments.ListAsync(
            principal.Value.TenantId,
            normalizedType,
            normalizedId,
            cancellationToken);
        return new CapabilityMapCommentCollection(
            DateTimeOffset.UtcNow,
            normalizedType,
            normalizedId,
            rows.Select(ToDto).ToArray());
    }

    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<CapabilityMapCommentDto>> Create(
        [FromBody] CreateCapabilityMapCommentRequest? request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request is null || !TryNormalizeItem(request.ItemType, request.ItemId, out var itemType, out var itemId))
            return BadRequest();
        var body = request.Body;
        if (string.IsNullOrWhiteSpace(body) || body.Length > MaxBodyLength)
            return BadRequest();

        var authorLabel = await identity.GetAuthorLabelAsync(principal.Value.UserId, cancellationToken);
        var created = await comments.AddAsync(
            principal.Value.TenantId,
            itemType,
            itemId,
            body,
            principal.Value.UserId,
            authorLabel,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ToDto(created));
    }

    private static bool TryNormalizeItem(
        string? itemType,
        string? itemId,
        out string normalizedType,
        out string normalizedId)
    {
        normalizedType = string.Empty;
        normalizedId = string.Empty;
        if (string.IsNullOrWhiteSpace(itemType) || string.IsNullOrWhiteSpace(itemId))
            return false;
        var type = itemType.Trim().ToLowerInvariant();
        var id = itemId.Trim();
        if (!ItemTypes.Contains(type) || id.Length > 200 || id.Any(char.IsWhiteSpace))
            return false;
        normalizedType = type;
        normalizedId = id;
        return true;
    }

    private static CapabilityMapCommentDto ToDto(CapabilityMapCommentView comment) =>
        new(comment.Id, comment.ItemType, comment.ItemId, comment.Body, comment.AuthorLabel, comment.CreatedAtUtc);
}
