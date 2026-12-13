using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Identity;

public sealed record PlatformOwnerIdentityOverview(
    long UserCount,
    long TenantCount,
    long PlatformOwnerCount);

public sealed record PlatformOwnerUserSummary(
    Guid UserId,
    Guid TenantId,
    string? Username,
    string? DisplayName,
    string? Email,
    bool EmailVerified,
    bool PlatformOwner);

public sealed record PlatformOwnerCapabilityAuditRow(
    Guid AuditId,
    Guid UserId,
    string Capability,
    string Action,
    DateTimeOffset OccurredAt,
    Guid? ActorUserId,
    string Source);

public sealed class PlatformOwnerIdentityReadService(
    VitreumIdentityService identity,
    IServiceScopeFactory scopeFactory,
    IDataFilter<IMultiTenant> tenantFilter)
{
    public async Task<PlatformOwnerIdentityOverview> GetOverviewAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        await RequireOwnerAsync(actorUserId, cancellationToken);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();
        using (tenantFilter.Disable())
        {
            var userCount = await db.Users.AsNoTracking().LongCountAsync(cancellationToken);
            var tenantCount = await db.Users.AsNoTracking()
                .Where(user => user.TenantId != null)
                .Select(user => user.TenantId)
                .Distinct()
                .LongCountAsync(cancellationToken);
            var ownerCount = await db.CapabilityGrants.AsNoTracking()
                .LongCountAsync(grant => grant.Capability == VitreumCapability.PlatformOwner, cancellationToken);
            return new(userCount, tenantCount, ownerCount);
        }
    }

    public async Task<IReadOnlyList<PlatformOwnerUserSummary>> GetUsersAsync(
        Guid actorUserId,
        int limit = 200,
        CancellationToken cancellationToken = default)
    {
        await RequireOwnerAsync(actorUserId, cancellationToken);
        limit = Math.Clamp(limit, 1, 500);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();
        using (tenantFilter.Disable())
        {
            var users = await db.Users.AsNoTracking()
                .OrderBy(user => user.Id)
                .Take(limit)
                .Select(user => new { user.Id, user.TenantId, user.Username })
                .ToListAsync(cancellationToken);
            var userIds = users.Select(user => user.Id).ToArray();
            var profiles = await db.ExternalIdentities.AsNoTracking()
                .Where(profile => userIds.Contains(profile.UserId) && profile.Provider == "google")
                .Select(profile => new { profile.UserId, profile.DisplayName, profile.Email, profile.EmailVerified })
                .ToListAsync(cancellationToken);
            var ownerIds = await db.CapabilityGrants.AsNoTracking()
                .Where(grant => userIds.Contains(grant.UserId) && grant.Capability == VitreumCapability.PlatformOwner)
                .Select(grant => grant.UserId)
                .ToListAsync(cancellationToken);
            var profileByUser = profiles.GroupBy(profile => profile.UserId).ToDictionary(group => group.Key, group => group.First());
            var ownerSet = ownerIds.ToHashSet();
            return users
                .Where(user => user.TenantId is not null)
                .Select(user =>
                {
                    profileByUser.TryGetValue(user.Id, out var profile);
                    return new PlatformOwnerUserSummary(
                        user.Id,
                        user.TenantId!.Value,
                        user.Username,
                        profile?.DisplayName,
                        profile?.Email,
                        profile?.EmailVerified ?? false,
                        ownerSet.Contains(user.Id));
                })
                .ToArray();
        }
    }

    public async Task<PlatformOwnerUserSummary?> GetUserAsync(
        Guid actorUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        await RequireOwnerAsync(actorUserId, cancellationToken);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();
        using (tenantFilter.Disable())
        {
            var user = await db.Users.AsNoTracking()
                .Where(candidate => candidate.Id == targetUserId)
                .Select(candidate => new { candidate.Id, candidate.TenantId, candidate.Username })
                .SingleOrDefaultAsync(cancellationToken);
            if (user?.TenantId is not Guid tenantId) return null;

            var profile = await db.ExternalIdentities.AsNoTracking()
                .Where(candidate => candidate.UserId == targetUserId && candidate.Provider == "google")
                .Select(candidate => new { candidate.DisplayName, candidate.Email, candidate.EmailVerified })
                .FirstOrDefaultAsync(cancellationToken);
            var isOwner = await db.CapabilityGrants.AsNoTracking().AnyAsync(
                grant => grant.UserId == targetUserId && grant.Capability == VitreumCapability.PlatformOwner,
                cancellationToken);
            return new(targetUserId, tenantId, user.Username, profile?.DisplayName, profile?.Email, profile?.EmailVerified ?? false, isOwner);
        }
    }

    public async Task<IReadOnlyList<PlatformOwnerCapabilityAuditRow>> GetCapabilityAuditAsync(
        Guid actorUserId,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        await RequireOwnerAsync(actorUserId, cancellationToken);
        limit = Math.Clamp(limit, 1, 500);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();
        using (tenantFilter.Disable())
        {
            var rows = await db.CapabilityAudits.AsNoTracking()
                .OrderByDescending(audit => audit.OccurredAt)
                .Take(limit)
                .Select(audit => new
                {
                    audit.Id,
                    audit.UserId,
                    audit.Capability,
                    audit.Action,
                    audit.OccurredAt,
                    audit.ActorUserId,
                    audit.Source
                })
                .ToListAsync(cancellationToken);
            return rows.Select(row => new PlatformOwnerCapabilityAuditRow(
                row.Id,
                row.UserId,
                row.Capability.ToString(),
                row.Action,
                row.OccurredAt,
                row.ActorUserId,
                row.Source)).ToArray();
        }
    }

    private async Task RequireOwnerAsync(Guid actorUserId, CancellationToken cancellationToken)
    {
        if (!await identity.HasCapabilityAsync(actorUserId, VitreumCapability.PlatformOwner, cancellationToken))
        {
            throw new BusinessException("identity.platform_owner_required");
        }
    }
}
