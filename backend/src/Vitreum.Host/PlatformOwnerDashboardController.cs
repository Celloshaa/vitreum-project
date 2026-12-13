using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.AI;
using Vitreum.Admin;
using Vitreum.Identity;
using Vitreum.Social;

namespace Vitreum.Host;

public sealed record PlatformOwnerAttentionItem(
    string Domain,
    string Kind,
    Guid? TenantId,
    Guid? UserId,
    Guid? CustomerId,
    string ResourceId,
    string? CorrelationId,
    string State,
    DateTimeOffset OccurredAt,
    DateTimeOffset? NextActionAt,
    int? AttemptCount,
    string? FailureCode);

public sealed record PlatformOwnerOverviewResponse(
    DateTimeOffset GeneratedAt,
    PlatformOwnerIdentityOverview Identity,
    PlatformOwnerAdminOverview Admin,
    PlatformOwnerInstagramOverview Instagram,
    AiUsageTotals AiUsage30Days,
    IReadOnlyList<PlatformOwnerAttentionItem> Attention);

public sealed record PlatformOwnerOperationsResponse(
    DateTimeOffset GeneratedAt,
    IReadOnlyList<PlatformOwnerAttentionItem> Attention);

[Route("api/owner/dashboard")]
public sealed class PlatformOwnerDashboardController(
    VitreumRequestSession requestSession,
    VitreumIdentityService identity,
    PlatformOwnerIdentityReadService identityReads,
    PlatformOwnerAdminReadService adminReads,
    PlatformOwnerSocialReadService socialReads,
    AiUsageReadService aiUsage) : AbpControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<PlatformOwnerOverviewResponse>> GetOverview(CancellationToken cancellationToken)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();

        var actor = authorization.Principal.Value;
        var now = DateTimeOffset.UtcNow;
        var from = now.AddDays(-30);
        var identityOverview = await identityReads.GetOverviewAsync(actor.UserId, cancellationToken);
        var adminOverview = await adminReads.GetOverviewAsync(now, cancellationToken);
        var instagramOverview = await socialReads.GetInstagramOverviewAsync(100, cancellationToken);
        var aiTotals = await aiUsage.GetOwnerTotalsAsync(from, now, cancellationToken);
        var attention = await BuildAttentionAsync(from, now, 50, cancellationToken);
        return new PlatformOwnerOverviewResponse(now, identityOverview, adminOverview, instagramOverview, aiTotals, attention);
    }

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<PlatformOwnerUserSummary>>> GetUsers(
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        return Ok(await identityReads.GetUsersAsync(authorization.Principal.Value.UserId, limit, cancellationToken));
    }

    [HttpGet("customers/{tenantId:guid}/{customerId:guid}")]
    public async Task<ActionResult<PlatformOwnerCustomer360>> GetCustomer360(
        Guid tenantId,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        var customer = await adminReads.GetCustomer360Async(tenantId, customerId, cancellationToken);
        return customer is null ? NotFound() : Ok(customer);
    }

    [HttpGet("instagram/accounts")]
    public async Task<ActionResult<PlatformOwnerInstagramOverview>> GetInstagramAccounts(
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        return Ok(await socialReads.GetInstagramOverviewAsync(limit, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/instagram")]
    public async Task<ActionResult<PlatformOwnerInstagramLiveStatus>> GetInstagramStatus(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        var user = await identityReads.GetUserAsync(authorization.Principal.Value.UserId, userId, cancellationToken);
        if (user is null) return NotFound();
        return Ok(await socialReads.GetInstagramStatusAsync(user.UserId, user.TenantId, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/browser")]
    public async Task<ActionResult<PlatformOwnerBrowserStatus>> GetBrowserStatus(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        var user = await identityReads.GetUserAsync(authorization.Principal.Value.UserId, userId, cancellationToken);
        if (user is null) return NotFound();
        return Ok(await socialReads.GetBrowserStatusAsync(user.UserId, user.TenantId, cancellationToken));
    }

    [HttpGet("ai-usage")]
    public async Task<ActionResult<PlatformOwnerAiUsageSnapshot>> GetAiUsage(
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        var toExclusive = to ?? DateTimeOffset.UtcNow;
        var fromInclusive = from ?? toExclusive.AddDays(-30);
        if (toExclusive <= fromInclusive) return BadRequest("AI usage range must have a positive duration.");
        return Ok(await aiUsage.GetOwnerSnapshotAsync(fromInclusive, toExclusive, limit, cancellationToken));
    }

    [HttpGet("operations")]
    public async Task<ActionResult<PlatformOwnerOperationsResponse>> GetOperations(
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        var now = DateTimeOffset.UtcNow;
        return Ok(new PlatformOwnerOperationsResponse(now, await BuildAttentionAsync(now.AddDays(-30), now, limit, cancellationToken)));
    }

    [HttpGet("audit/capabilities")]
    public async Task<ActionResult<IReadOnlyList<PlatformOwnerCapabilityAuditRow>>> GetCapabilityAudit(
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var authorization = await AuthorizeAsync(cancellationToken);
        if (authorization.Principal is null) return Unauthorized();
        if (!authorization.Allowed) return Forbid();
        return Ok(await identityReads.GetCapabilityAuditAsync(authorization.Principal.Value.UserId, limit, cancellationToken));
    }

    private async Task<OwnerAuthorization> AuthorizeAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null) return new(null, false);
        var allowed = await identity.HasCapabilityAsync(principal.Value.UserId, VitreumCapability.PlatformOwner, cancellationToken);
        return new(principal, allowed);
    }

    private async Task<IReadOnlyList<PlatformOwnerAttentionItem>> BuildAttentionAsync(
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        int limit,
        CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        var admin = await adminReads.GetAttentionAsync(toExclusive, limit, cancellationToken);
        var ai = await aiUsage.GetOwnerAttentionAsync(fromInclusive, toExclusive, limit, cancellationToken);
        var adminItems = admin.Select(item => new PlatformOwnerAttentionItem(
            "admin",
            item.Kind,
            item.TenantId,
            null,
            item.CustomerId,
            item.ResourceId,
            null,
            item.State,
            item.OccurredAt,
            item.NextActionAt,
            item.AttemptCount,
            null));
        var aiItems = ai.Select(item => new PlatformOwnerAttentionItem(
            "ai",
            item.Status == AiLedgerStatus.PendingReconciliation ? "ai_reconciliation" : "ai_failed",
            item.TenantId,
            item.VitreumUserId,
            null,
            item.ResourceId ?? item.InvocationId.ToString("N"),
            item.CorrelationId,
            item.Status.ToString().ToLowerInvariant(),
            item.StartedAt,
            null,
            null,
            item.FailureCode));
        return adminItems.Concat(aiItems)
            .OrderByDescending(item => item.OccurredAt)
            .Take(limit)
            .ToArray();
    }

    private readonly record struct OwnerAuthorization(VitreumPrincipal? Principal, bool Allowed);
}
