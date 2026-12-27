using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;

namespace Vitreum.Admin;

public sealed record HandoffItemDto(
    Guid ConversationId,
    string Platform,
    string InteractionType,
    string ContactId,
    string Reason,
    DateTimeOffset HandedOffAt,
    string? LatestCustomerMessage);

public sealed record HandoffListDto(IReadOnlyList<HandoffItemDto> Items);

public sealed record HandoffReplyRequest(string RequestId, string Text);

public sealed record HandoffReplyDto(
    string CommandIdentity,
    string State,
    string? ProviderResourceId,
    long ConversationRevision,
    bool Sent);

public sealed record HandoffResumeDto(string AutomationMode);

public sealed record HandoffErrorDto(string Code, string Message);

public sealed record HandoffErrorEnvelopeDto(HandoffErrorDto Error);

public interface IHandoffService
{
    Task<IReadOnlyList<HandoffItemDto>> ListAsync(
        Guid tenantId,
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<AdminSendResult> ReplyAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid conversationId,
        string requestId,
        string text,
        CancellationToken cancellationToken = default);

    Task<string> ResumeAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid conversationId,
        CancellationToken cancellationToken = default);
}

internal sealed class HandoffService(
    ConversationStore conversationStore,
    AdminConversationCoordinator coordinator) : IHandoffService
{
    public async Task<IReadOnlyList<HandoffItemDto>> ListAsync(
        Guid tenantId,
        Guid ownerUserId,
        CancellationToken cancellationToken = default) =>
        (await conversationStore.ListOpenHandoffsAsync(tenantId, ownerUserId, cancellationToken))
        .Select(item => new HandoffItemDto(
            item.ConversationId,
            item.Platform,
            item.InteractionType,
            item.CounterpartyNativeId,
            item.Reason,
            item.HandedOffAt,
            item.LatestCustomerMessage))
        .ToArray();

    public async Task<AdminSendResult> ReplyAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid conversationId,
        string requestId,
        string text,
        CancellationToken cancellationToken = default)
    {
        var root = await GetOwnedConversationAsync(tenantId, ownerUserId, conversationId, cancellationToken);
        if (!string.Equals(root.HandoffState, ConversationHandoffStates.Open, StringComparison.Ordinal))
        {
            throw new BusinessException("handoffs.not_open");
        }

        return await coordinator.DirectHumanSendAsync(
            tenantId,
            conversationId,
            requestId,
            text,
            cancellationToken);
    }

    public async Task<string> ResumeAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var root = await GetOwnedConversationAsync(tenantId, ownerUserId, conversationId, cancellationToken);
        if (root.HandoffAt is null)
        {
            throw new BusinessException("handoffs.not_found");
        }

        await coordinator.SetAiOwnershipAsync(tenantId, conversationId, cancellationToken);
        return ConversationAutomationModes.Ai;
    }

    private async Task<Conversation> GetOwnedConversationAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var root = await conversationStore.GetConversationAsync(tenantId, conversationId, cancellationToken);
        if (root is null ||
            root.OwnerUserId != ownerUserId ||
            string.Equals(root.InteractionType, ConversationInteractionTypes.KbChat, StringComparison.Ordinal))
        {
            throw new BusinessException("handoffs.not_found");
        }

        return root;
    }
}

[ApiController]
[Route("api/handoffs")]
public sealed class HandoffsController(
    VitreumRequestSession sessions,
    IHandoffService handoffs) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<HandoffListDto>> List(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        var items = await handoffs.ListAsync(principal.Value.TenantId, principal.Value.UserId, cancellationToken);
        return new HandoffListDto(items);
    }

    [HttpPost("{conversationId:guid}/messages")]
    public async Task<ActionResult<HandoffReplyDto>> Reply(
        Guid conversationId,
        [FromBody] HandoffReplyRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        if (string.IsNullOrWhiteSpace(request.RequestId) ||
            request.RequestId.Trim().Length > 96 ||
            string.IsNullOrWhiteSpace(request.Text))
        {
            return Error(400, "handoffs.invalid_input", "A reply id and message text are required.");
        }

        try
        {
            var result = await handoffs.ReplyAsync(
                principal.Value.TenantId,
                principal.Value.UserId,
                conversationId,
                request.RequestId.Trim(),
                request.Text,
                cancellationToken);
            return new HandoffReplyDto(
                result.CommandIdentity,
                result.State,
                result.ProviderResourceId,
                result.ConversationRevision,
                result.Sent);
        }
        catch (BusinessException exception)
        {
            return BusinessError(exception);
        }
        catch (ArgumentException exception)
        {
            return Error(400, "handoffs.invalid_input", exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Error(409, "handoffs.unavailable", exception.Message);
        }
    }

    [HttpPost("{conversationId:guid}/resume")]
    public async Task<ActionResult<HandoffResumeDto>> Resume(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            var mode = await handoffs.ResumeAsync(
                principal.Value.TenantId,
                principal.Value.UserId,
                conversationId,
                cancellationToken);
            return new HandoffResumeDto(mode);
        }
        catch (BusinessException exception)
        {
            return BusinessError(exception);
        }
    }

    private async Task<VitreumPrincipal?> PrincipalAsync(CancellationToken cancellationToken) =>
        await sessions.ResolveAsync(Request, cancellationToken);

    private bool CrossSite() =>
        Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static ObjectResult BusinessError(BusinessException exception) =>
        exception.Code == "handoffs.not_found"
            ? Error(404, "handoffs.not_found", "The handoff item was not found.")
            : Error(409, "handoffs.not_open", "This handoff is no longer open.");

    private static ObjectResult Error(int status, string code, string message) =>
        new(new HandoffErrorEnvelopeDto(new HandoffErrorDto(code, message)))
        {
            StatusCode = status
        };
}
