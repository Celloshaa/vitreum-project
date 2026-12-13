using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.AI;
using Vitreum.Admin;
using Vitreum.Identity;
using Vitreum.Social;

namespace Vitreum.Host;

public sealed record CustomerDashboardAccount(
    Guid UserId,
    Guid TenantId,
    string? DisplayName,
    string? Email,
    bool PlatformOwner);

public sealed record CustomerDashboardAdminSection(
    string State,
    CustomerAdminDashboardSummary? Data,
    string? ErrorCode);

public sealed record CustomerDashboardAiUsageSection(
    string State,
    DateTimeOffset FromInclusive,
    DateTimeOffset ToExclusive,
    AiUsageTotals? User,
    AiUsageTotals? Tenant,
    string? ErrorCode);

public sealed record CustomerDashboardResponse(
    CustomerDashboardAccount Account,
    CustomerInstagramDashboardSnapshot Instagram,
    CustomerDashboardAdminSection Admin,
    CustomerDashboardAiUsageSection AiUsage,
    DateTimeOffset GeneratedAt);

[Route("api/dashboard")]
public sealed class CustomerDashboardController(
    VitreumRequestSession requestSession,
    VitreumIdentityService identity,
    CustomerInstagramDashboardReadService instagram,
    CustomerAdminDashboardReadService admin,
    AiUsageReadService aiUsage) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CustomerDashboardResponse>> Get(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await requestSession.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        var currentUser = await identity.GetCurrentUserAsync(principal, cancellationToken);
        if (!currentUser.Authenticated || currentUser.UserId is not Guid userId || currentUser.TenantId is not Guid tenantId)
        {
            return Unauthorized();
        }

        var generatedAt = DateTimeOffset.UtcNow;
        var from = generatedAt.AddDays(-30);

        var instagramSnapshot = await instagram.GetAsync(principal.Value, cancellationToken);

        CustomerDashboardAdminSection adminSection;
        try
        {
            adminSection = new(
                "available",
                await admin.GetAsync(tenantId, generatedAt, cancellationToken),
                null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            adminSection = new("error", null, "admin_unavailable");
        }

        CustomerDashboardAiUsageSection aiSection;
        try
        {
            var userTotals = await aiUsage.GetUserTotalsAsync(tenantId, userId, from, generatedAt, cancellationToken);
            var tenantTotals = await aiUsage.GetTenantTotalsAsync(tenantId, from, generatedAt, cancellationToken);
            aiSection = new("available", from, generatedAt, userTotals, tenantTotals, null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            aiSection = new("error", from, generatedAt, null, null, "ai_usage_unavailable");
        }

        return new CustomerDashboardResponse(
            new(userId, tenantId, currentUser.DisplayName, currentUser.Email, currentUser.PlatformOwner),
            instagramSnapshot,
            adminSection,
            aiSection,
            generatedAt);
    }
}
