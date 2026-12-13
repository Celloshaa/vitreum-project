using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.MultiTenancy;
using Vitreum.Identity;

namespace Vitreum.Social;

public sealed record PlatformOwnerInstagramAccountRow(
    Guid TenantId,
    bool Connected,
    string? PlatformUserId);

public sealed record PlatformOwnerInstagramOverview(
    long AccountCount,
    long ConnectedCount,
    long DisconnectedCount,
    IReadOnlyList<PlatformOwnerInstagramAccountRow> Accounts);

public sealed record PlatformOwnerInstagramLiveStatus(
    Guid UserId,
    Guid TenantId,
    string State,
    string? Username,
    string? ErrorCode);

public sealed record PlatformOwnerBrowserStatus(
    Guid UserId,
    Guid TenantId,
    string State,
    bool? ViewerActive,
    bool? ProfileStored,
    string? ProjectionPath,
    string? ErrorCode);

public sealed class PlatformOwnerSocialReadService(
    IServiceScopeFactory scopeFactory,
    IDataFilter<IMultiTenant> tenantFilter,
    IInstagramConnectionService connections,
    IAdvancedBrowserService advancedBrowser)
{
    public async Task<PlatformOwnerInstagramOverview> GetInstagramOverviewAsync(
        int limit = 200,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumSocialDbContext>();
        using (tenantFilter.Disable())
        {
            var accountCount = await db.InstagramAccounts.AsNoTracking().LongCountAsync(cancellationToken);
            var connectedCount = await db.InstagramAccounts.AsNoTracking().LongCountAsync(item => item.Connected, cancellationToken);
            var accounts = await db.InstagramAccounts.AsNoTracking()
                .Where(item => item.TenantId != null)
                .OrderBy(item => item.TenantId)
                .Take(limit)
                .Select(item => new PlatformOwnerInstagramAccountRow(
                    item.TenantId!.Value,
                    item.Connected,
                    item.Connected ? item.PlatformUserId : null))
                .ToListAsync(cancellationToken);
            return new(accountCount, connectedCount, accountCount - connectedCount, accounts);
        }
    }

    public async Task<PlatformOwnerInstagramLiveStatus> GetInstagramStatusAsync(
        Guid targetUserId,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var status = await connections.GetStatusAsync(new VitreumPrincipal(targetUserId, tenantId), cancellationToken);
            return new(targetUserId, tenantId, status.State, status.Username, null);
        }
        catch (SocialProviderException exception)
        {
            return new(targetUserId, tenantId, "unavailable", null, exception.Code);
        }
        catch (BusinessException exception)
        {
            return new(targetUserId, tenantId, "unavailable", null, exception.Code ?? "social_unavailable");
        }
    }

    public async Task<PlatformOwnerBrowserStatus> GetBrowserStatusAsync(
        Guid targetUserId,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var status = await advancedBrowser.GetStatusAsync(new VitreumPrincipal(targetUserId, tenantId), cancellationToken);
            return new(targetUserId, tenantId, status.State, status.ViewerActive, status.ProfileStored, status.ProjectionPath, null);
        }
        catch (BusinessException exception)
        {
            return new(targetUserId, tenantId, "unavailable", null, null, null, exception.Code ?? "social.advanced_unavailable");
        }
    }
}
