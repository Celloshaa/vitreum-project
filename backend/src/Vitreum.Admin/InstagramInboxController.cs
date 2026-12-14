using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramInboxThread(string? Id, string? ParticipantName, string? ParticipantUsername,
    string? LastMessage, string UpdatedTime, string Status, decimal? UnreadCount, bool? ContentNotRetained, string? UpdatedAt = null);
public sealed record InstagramInboxConversationTotal(long Count, bool AtLeast);
public sealed record InstagramInboxContact(string? Username, string? Name, bool? IsFollower, bool? IsFollowedByAccount, decimal? FollowerCount,
    bool? IsVerified, string? UnavailableReason);
public sealed record InstagramInboxParticipant(string? Id, string? Name, string? Username);
public sealed record InstagramInboxReferral(string Kind, string? AdId, string? Reference, string? Source, string? SourceUrl,
    string? Headline, string? ClickId, string CapturedAt);
public sealed record InstagramInboxConversationDetail(string Id, string NativeId, string AccountUsername, string Status,
    string? LastMessage, string? LastMessageAt, bool ContentNotRetained, IReadOnlyList<InstagramInboxParticipant> Participants,
    InstagramInboxReferral? Referral);
public sealed record InstagramInboxConversationPage(IReadOnlyList<InstagramInboxThread> Items, string? NextCursor,
    InstagramInboxConversationTotal? Total, string? NextUpdatedSince);
public sealed record InstagramInboxAttachment(string Type, string? Url, string? Name, bool? RequiresExternalView);
public sealed record InstagramInboxMessage(string Id, string Direction, string? Text, string? Timestamp, string? DeliveryStatus,
    bool? Deleted, bool? ContentNotRetained, IReadOnlyList<InstagramInboxAttachment> Attachments);
public sealed record InstagramInboxRemoval(Guid RequestId, bool? Confirmed);
public sealed record InstagramInboxSend(Guid RequestId, string? Text, string? AttachmentUrl, string? AttachmentType, InstagramMessageOptions? Options);
public sealed record InstagramInboxReceipt(string State, long? DeletedMessages = null);
public sealed record InstagramInboxConversationChange(Guid RequestId, InstagramInboxConversationAction? Action);
public enum InstagramInboxConversationAction { MarkRead, Archive, Reopen }
public sealed record InstagramInboxTypingRequest(Guid RequestId);
public sealed record InstagramInboxThreadControlRequest(Guid RequestId, InstagramThreadControlAction? Action, string? TargetAppId, string? Metadata);
public sealed record InstagramInboxThreadReceipt(string State, bool? TypingSent, string? Owner, string? OwnerAppId);
public sealed record InstagramInboxReactionChange(Guid RequestId, string? MessageId, string? Emoji, bool? Remove);
public sealed record InstagramInboxMediaLink(string Url, bool Refreshed);
public sealed record InstagramInboxSearch(string? Query, bool? MessageText, DateTimeOffset? From, DateTimeOffset? To,
    InstagramInboxDirection? Direction, string? Cursor, int Limit = 25);
public sealed record InstagramInboxSearchHit(string ConversationId, string? MessageId, string? DisplayName,
    string? Username, string? Text, string? Timestamp, string? Direction, bool? Archived);
public sealed record InstagramInboxSearchPage(IReadOnlyList<InstagramInboxSearchHit> Items, string? NextCursor,
    bool ContentNotRetained = false);

[ApiController]
[Route("api/admin/instagram/inbox")]
public sealed class InstagramInboxController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("conversations")]
    public async Task<ActionResult<InstagramInboxConversationPage>> Conversations([FromQuery] string? cursor,
        [FromQuery] int limit = 25, [FromQuery] bool unread = false, [FromQuery] bool archived = false,
        [FromQuery] string? tags = null, [FromQuery] DateTimeOffset? updatedSince = null,
        [FromQuery] bool oldestFirst = false, [FromQuery] bool includeTotal = false,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        var tagFilter = tags?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (!ValidPage(cursor, limit) || tags?.Length > 2048 || tagFilter?.Length > 20 ||
            updatedSince is not null && (unread || oldestFirst || includeTotal))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new Conversations(archived ? InstagramInboxStatus.Archived : InstagramInboxStatus.Active, unread,
                    tagFilter, updatedSince, oldestFirst, includeTotal, IncludeUnreadCount: true),
                new(cursor, limit), cancellationToken);
            if (result.Payload is not InstagramProviderListConversationsResponse page || page.Meta.AccountsFailed > 0)
                return StatusCode(503);
            return new InstagramInboxConversationPage(page.Data.Select(thread =>
                new InstagramInboxThread(thread.Id, thread.ParticipantName, thread.ParticipantUsername, thread.LastMessage,
                    thread.UpdatedTime, thread.Status.Value, thread.UnreadCount, thread.ContentNotRetained, thread.UpdatedAt)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null,
                page.Pagination.Total is { } total ? new(total.Count, total.Precision.Value == "atLeast") : null,
                page.Pagination.HasMore ? null : page.Sync?.NextUpdatedSince);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("search")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramInboxSearchPage>> Search([FromBody] InstagramInboxSearch search,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);

        var query = search.Query?.Trim() ?? "";
        var messageText = search.MessageText == true;
        if (!ValidPage(search.Cursor, search.Limit) || query.Length < 2 || query.Length > (messageText ? 200 : 100))
            return BadRequest();
        var end = search.To ?? DateTimeOffset.UtcNow;
        if (messageText && (search.From is not { } from || end <= from || end - from > TimeSpan.FromDays(31)))
            return BadRequest();
        InstagramRead request = messageText
            ? new FindMessages(query, search.From!.Value, search.To, search.Direction)
            : new FindConversations(query);
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, request,
                new(search.Cursor, search.Limit), cancellationToken);
            return result.Payload switch
            {
                InstagramProviderSearchConversationsResponse page => new InstagramInboxSearchPage(
                    page.Data.Select(item => new InstagramInboxSearchHit(item.Id, null, item.ParticipantName,
                        item.ParticipantUsername, item.LastMessage, item.LastMessageAt, null, item.Status == "archived")).ToArray(),
                    page.Pagination.HasMore ? page.Pagination.NextCursor : null),
                InstagramProviderSearchMessagesResponse page => new InstagramInboxSearchPage(
                    page.Data.Select(item => new InstagramInboxSearchHit(item.ConversationId, item.Id, item.SenderName,
                        null, item.Message, item.CreatedAt, item.Direction.Value, null)).ToArray(),
                    page.Pagination.HasMore ? page.Pagination.NextCursor : null, page.Meta.ContentNotRetained),
                _ => StatusCode(503)
            };
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpGet("conversations/{conversationId}")]
    public async Task<ActionResult<InstagramInboxConversationDetail>> ConversationDetail(string conversationId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new Conversation(conversationId), cancellationToken: cancellationToken);
            var thread = result.RequirePayload<InstagramProviderConversationDetail>();
            var referral = thread.Referral is { Platform.Value: "instagram" } source
                ? new InstagramInboxReferral(source.Kind.Value, source.AdId, source.Ref, source.Source, source.SourceUrl,
                    source.Headline, source.ClickId, source.CapturedAt)
                : null;
            return new InstagramInboxConversationDetail(thread.Id, thread.PlatformConversationId, thread.AccountUsername, thread.Status.Value,
                thread.ContentNotRetained == true ? null : thread.LastMessage, thread.LastMessageAt, thread.ContentNotRetained == true,
                thread.Participants.Select(item => new InstagramInboxParticipant(item.Id, item.Name, item.Username)).ToArray(), referral);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpGet("conversations/{conversationId}/contact")]
    public async Task<ActionResult<InstagramInboxContact>> Contact(string conversationId, [FromQuery] bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new AccountRelationship(Refresh: refresh, ConversationId: conversationId), cancellationToken: cancellationToken);
            var contact = result.RequirePayload<InstagramProviderAccountRelationship>();
            return new InstagramInboxContact(contact.Username, contact.Name, contact.IsFollower, contact.IsFollowedByAccount,
                contact.FollowerCount, contact.IsVerified, contact.UnavailableReason);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_relationship_participant_unavailable")
        {
            return new InstagramInboxContact(null, null, null, null, null, null, "participant_unavailable");
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpGet("conversations/{conversationId}/messages")]
    public async Task<ActionResult<SocialPage<InstagramInboxMessage>>> Messages(string conversationId, [FromQuery] string? cursor,
        [FromQuery] int limit = 25, [FromQuery] bool newestFirst = true, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId) || !ValidPage(cursor, limit))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new Messages(conversationId, newestFirst),
                new(cursor, limit), cancellationToken);
            if (result.Payload is not InstagramProviderListConversationMessagesResponse page)
                return StatusCode(503);
            return new SocialPage<InstagramInboxMessage>(page.Data.Select(message =>
                new InstagramInboxMessage(message.Id, message.Direction.Value, message.Message, message.CreatedAt ?? message.SentAt,
                    message.DeliveryStatus?.Value, message.IsDeleted, message.ContentNotRetained,
                    message.Attachments?.Select(attachment => new InstagramInboxAttachment(
                        attachment.Type, attachment.Url, attachment.Name, attachment.RequiresExternalView)).ToArray() ?? [])).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("conversations/{conversationId}/messages")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramInboxReceipt>> Send(string conversationId, [FromBody] InstagramInboxSend send,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId) || send.RequestId == Guid.Empty || send.Text?.Length > 1000 ||
            (string.IsNullOrWhiteSpace(send.Text) && send.AttachmentUrl is null && send.Options?.Cards is null) ||
            (send.AttachmentUrl is { } url && (!Uri.TryCreate(url, UriKind.Absolute, out var attachment) ||
                attachment.Scheme != Uri.UriSchemeHttps || attachment.UserInfo.Length != 0)) ||
            (send.AttachmentType is not null && send.AttachmentUrl is null))
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.inbox.send:{send.RequestId:N}",
                new SendMessage(conversationId, send.Text ?? "", send.AttachmentUrl, send.AttachmentType, Options: send.Options), cancellationToken);
            return new InstagramInboxReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("conversations/{conversationId}/actions")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramInboxReceipt>> ChangeConversation(string conversationId,
        [FromBody] InstagramInboxConversationChange change, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId) || change.RequestId == Guid.Empty)
            return BadRequest();
        InstagramCommand? command = change.Action switch
        {
            InstagramInboxConversationAction.MarkRead => new MarkRead(conversationId),
            InstagramInboxConversationAction.Archive => new SetConversationStatus(conversationId, "archived"),
            InstagramInboxConversationAction.Reopen => new SetConversationStatus(conversationId, "active"),
            _ => null
        };
        if (command is null)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.inbox.change:{change.RequestId:N}", command, cancellationToken);
            return new InstagramInboxReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("conversations/{conversationId}/typing-indicators")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramInboxThreadReceipt>> ShowTyping(string conversationId, [FromBody] InstagramInboxTypingRequest request,
        CancellationToken cancellationToken) =>
        WriteThreadCommand(conversationId, request.RequestId,
            new Typing(conversationId), cancellationToken);

    [HttpPost("conversations/{conversationId}/thread-control")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramInboxThreadReceipt>> ChangeThreadControl(string conversationId, [FromBody] InstagramInboxThreadControlRequest request,
        CancellationToken cancellationToken) =>
        WriteThreadCommand(conversationId, request.RequestId,
            request.Action is { } action ? new ThreadControl(conversationId, action, request.TargetAppId, request.Metadata) : null,
            cancellationToken);

    private async Task<ActionResult<InstagramInboxThreadReceipt>> WriteThreadCommand(string conversationId, Guid requestId,
        InstagramCommand? command, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId) || requestId == Guid.Empty || command is null)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.inbox.{command.GetType().Name}:{requestId:N}", command, cancellationToken);
            return new InstagramInboxThreadReceipt(result.State, result.Inbox?.TypingSent, result.Inbox?.ThreadOwner, result.Inbox?.ThreadOwnerAppId);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("conversations/{conversationId}/reactions")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramInboxReceipt>> ReactToMessage(string conversationId,
        [FromBody] InstagramInboxReactionChange change, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        var emoji = change.Emoji?.Trim();
        if (!ValidConversation(conversationId) || !ValidMessage(change.MessageId) || change.RequestId == Guid.Empty ||
            change.Remove is null || (change.Remove.Value ? emoji is not null : emoji is not { Length: >= 1 and <= 64 }))
            return BadRequest();
        InstagramCommand command = change.Remove.Value
            ? new RemoveReaction(conversationId, change.MessageId!)
            : new React(conversationId, change.MessageId!, emoji!);
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.inbox.reaction:{change.RequestId:N}", command, cancellationToken);
            return new InstagramInboxReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpGet("conversations/{conversationId}/attachment")]
    public async Task<ActionResult<InstagramInboxMediaLink>> AttachmentLink(string conversationId, [FromQuery] string? messageId,
        [FromQuery] int? index, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId) || !ValidMessage(messageId) || index is null or < 0)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new Attachment(conversationId, messageId!, index.Value),
                cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderMessageAttachment media ||
                !Uri.TryCreate(media.Url, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps || url.UserInfo.Length != 0)
                return StatusCode(503);
            return new InstagramInboxMediaLink(media.Url, media.Refreshed);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("conversations/{conversationId}/remove-provider-copy")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramInboxReceipt>> RemoveProviderCopy(string conversationId, [FromBody] InstagramInboxRemoval removal,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidConversation(conversationId) || removal.RequestId == Guid.Empty || removal.Confirmed != true)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.inbox.remove-copy:{removal.RequestId:N}",
                new DeleteInboxCopy(conversationId), cancellationToken);
            return new InstagramInboxReceipt(result.State, result.Inbox?.DeletedMessages);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static bool ValidPage(string? cursor, int limit) => cursor?.Length is not > 4096 && limit is >= 1 and <= 100;

    private static bool ValidConversation(string id) =>
        id.Length is >= 1 and <= 256 && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or '.');

    private static bool ValidMessage(string? id) =>
        id is { Length: >= 1 and <= 512 } && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or '.' or ':' or '+' or '/' or '=');

    private static int ProviderStatus(SocialProviderException error) => error.Code switch
    {
        "command_intent_conflict" or "instagram_connection_required" or "reconnect_required" or "not_thread_owner" => 409,
        "instagram_conversation_not_found" or "resource_not_found" or "message_not_found" or "attachment_not_found" => 404,
        "instagram_inbox_scope_mismatch" => 503,
        "instagram_relationship_scope_mismatch" => 503,
        "insufficient_permissions" => 403,
        "platform_not_supported" => 422,
        "rate_limited" => 429,
        _ => error.Details?.RefusedBeforeExecution == true ? 400 : 503
    };
}
