using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Identity;

public class VitreumIdentityService : ITransientDependency
{
    private readonly IDbContextProvider<VitreumIdentityDbContext> _dbContextProvider;
    private readonly IDataFilter<IMultiTenant> _tenantFilter;
    private readonly IGuidGenerator _guidGenerator;

    public VitreumIdentityService(
        IDbContextProvider<VitreumIdentityDbContext> dbContextProvider,
        IDataFilter<IMultiTenant> tenantFilter,
        IGuidGenerator guidGenerator)
    {
        _dbContextProvider = dbContextProvider;
        _tenantFilter = tenantFilter;
        _guidGenerator = guidGenerator;
    }

    [UnitOfWork]
    public virtual async Task<VitreumPrincipal> CreateUserAsync(CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        var tenantId = _guidGenerator.Create();
        var user = new VitreumUser(_guidGenerator.Create(), tenantId);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return new VitreumPrincipal(user.Id, tenantId);
    }

    [UnitOfWork]
    public virtual async Task SetCredentialsAsync(
        Guid userId,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedUsername = VitreumPasswordHasher.NormalizeUsername(username);
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrWhiteSpace(password))
        {
            throw new BusinessException("identity.credentials_required");
        }

        var db = await _dbContextProvider.GetDbContextAsync();
        using (_tenantFilter.Disable())
        {
            var user = await db.Users
                .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
                ?? throw new BusinessException("identity.user_not_found");

            var duplicate = await db.Users
                .AnyAsync(
                    candidate => candidate.Id != userId && candidate.Username == normalizedUsername,
                    cancellationToken);
            if (duplicate)
            {
                throw new BusinessException("identity.username_taken");
            }

            user.SetCredentials(normalizedUsername, VitreumPasswordHasher.Hash(password));
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    [UnitOfWork]
    public virtual async Task<VitreumPrincipal?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedUsername = VitreumPasswordHasher.NormalizeUsername(username);
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        var db = await _dbContextProvider.GetDbContextAsync();
        VitreumUser? user;
        using (_tenantFilter.Disable())
        {
            user = await db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.Username == normalizedUsername, cancellationToken);
        }

        if (user?.TenantId is not Guid tenantId ||
            string.IsNullOrWhiteSpace(user.PasswordHash) ||
            !VitreumPasswordHasher.Verify(password, user.PasswordHash))
        {
            return null;
        }

        return new VitreumPrincipal(user.Id, tenantId);
    }

    [UnitOfWork]
    public virtual async Task<VitreumPrincipal> GetOrCreateExternalUserAsync(
        string provider,
        string subject,
        string? email,
        bool emailVerified,
        string? displayName,
        CancellationToken cancellationToken = default)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();
        var normalizedSubject = subject.Trim();
        if (string.IsNullOrWhiteSpace(normalizedProvider) || string.IsNullOrWhiteSpace(normalizedSubject))
        {
            throw new BusinessException("identity.external_identity_required");
        }

        var db = await _dbContextProvider.GetDbContextAsync();
        using (_tenantFilter.Disable())
        {
            var external = await db.ExternalIdentities
                .FirstOrDefaultAsync(
                    candidate => candidate.Provider == normalizedProvider && candidate.Subject == normalizedSubject,
                    cancellationToken);

            if (external is not null)
            {
                external.UpdateProfile(email, emailVerified, displayName);
                var existingUser = await db.Users
                    .FirstOrDefaultAsync(candidate => candidate.Id == external.UserId, cancellationToken)
                    ?? throw new BusinessException("identity.user_not_found");

                if (existingUser.TenantId is not Guid existingTenantId)
                {
                    throw new BusinessException("identity.user_not_found");
                }

                await db.SaveChangesAsync(cancellationToken);
                return new VitreumPrincipal(existingUser.Id, existingTenantId);
            }

            var tenantId = _guidGenerator.Create();
            var user = new VitreumUser(_guidGenerator.Create(), tenantId);
            var newExternal = new ExternalIdentity(
                _guidGenerator.Create(),
                user.Id,
                normalizedProvider,
                normalizedSubject,
                email,
                emailVerified,
                displayName);

            db.Users.Add(user);
            db.ExternalIdentities.Add(newExternal);
            await db.SaveChangesAsync(cancellationToken);

            return new VitreumPrincipal(user.Id, tenantId);
        }
    }

    [UnitOfWork]
    public virtual async Task<VitreumPrincipal?> GetUserForCurrentTenantAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        var user = await db.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        return user?.TenantId is Guid tenantId
            ? new VitreumPrincipal(user.Id, tenantId)
            : null;
    }

    [UnitOfWork]
    public virtual async Task<Guid> StartSessionAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        VitreumUser? user;
        using (_tenantFilter.Disable())
        {
            user = await db.Users
                .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
        }

        if (user is null)
        {
            throw new BusinessException("identity.user_not_found");
        }

        var session = new ProductSession(_guidGenerator.Create(), user.Id);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return session.Id;
    }

    [UnitOfWork]
    public virtual async Task<VitreumPrincipal?> ResolveSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        var session = await db.Sessions
            .FirstOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken);
        if (session is null)
        {
            return null;
        }

        VitreumUser? user;
        using (_tenantFilter.Disable())
        {
            user = await db.Users
                .FirstOrDefaultAsync(candidate => candidate.Id == session.UserId, cancellationToken);
        }

        return user?.TenantId is Guid tenantId
            ? new VitreumPrincipal(user.Id, tenantId)
            : null;
    }

    [UnitOfWork]
    public virtual async Task EndSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        var session = await db.Sessions
            .FirstOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken);
        if (session is not null)
        {
            db.Sessions.Remove(session);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    [UnitOfWork]
    public virtual async Task<VitreumCurrentUser> GetCurrentUserAsync(
        VitreumPrincipal? principal,
        CancellationToken cancellationToken = default)
    {
        if (principal is null)
        {
            return new VitreumCurrentUser(false, null, null, null, null, false);
        }

        var db = await _dbContextProvider.GetDbContextAsync();
        using (_tenantFilter.Disable())
        {
            var user = await db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.Id == principal.Value.UserId, cancellationToken);
            if (user is null)
            {
                return new VitreumCurrentUser(false, null, null, null, null, false);
            }

            var profile = await db.ExternalIdentities
                .AsNoTracking()
                .Where(identity => identity.UserId == user.Id && identity.Provider == "google")
                .Select(identity => new { identity.DisplayName, identity.Email })
                .FirstOrDefaultAsync(cancellationToken);

            var platformOwner = await db.CapabilityGrants
                .AsNoTracking()
                .AnyAsync(
                    grant => grant.UserId == user.Id && grant.Capability == VitreumCapability.PlatformOwner,
                    cancellationToken);

            return new VitreumCurrentUser(
                true,
                user.Id,
                user.TenantId,
                profile?.DisplayName,
                profile?.Email,
                platformOwner);
        }
    }

    [UnitOfWork]
    public virtual async Task<bool> HasCapabilityAsync(
        Guid userId,
        VitreumCapability capability,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        return await db.CapabilityGrants
            .AsNoTracking()
            .AnyAsync(
                grant => grant.UserId == userId && grant.Capability == capability,
                cancellationToken);
    }

    [UnitOfWork]
    public virtual async Task<bool> GrantCapabilityAsync(
        Guid actorUserId,
        Guid targetUserId,
        VitreumCapability capability,
        CancellationToken cancellationToken = default)
    {
        await RequirePlatformOwnerAsync(actorUserId, cancellationToken);
        return await GrantCapabilityCoreAsync(
            targetUserId,
            capability,
            actorUserId,
            "owner-api",
            cancellationToken);
    }

    [UnitOfWork]
    public virtual async Task<bool> RevokeCapabilityAsync(
        Guid actorUserId,
        Guid targetUserId,
        VitreumCapability capability,
        CancellationToken cancellationToken = default)
    {
        await RequirePlatformOwnerAsync(actorUserId, cancellationToken);
        var db = await _dbContextProvider.GetDbContextAsync();
        var grant = await db.CapabilityGrants
            .FirstOrDefaultAsync(
                candidate => candidate.UserId == targetUserId && candidate.Capability == capability,
                cancellationToken);
        if (grant is null)
        {
            return false;
        }

        if (capability == VitreumCapability.PlatformOwner)
        {
            var ownerCount = await db.CapabilityGrants
                .AsNoTracking()
                .CountAsync(
                    candidate => candidate.Capability == VitreumCapability.PlatformOwner,
                    cancellationToken);
            if (ownerCount <= 1)
            {
                throw new BusinessException("identity.last_platform_owner_required");
            }
        }

        db.CapabilityGrants.Remove(grant);
        db.CapabilityAudits.Add(new UserCapabilityAudit(
            _guidGenerator.Create(),
            targetUserId,
            capability,
            "revoked",
            DateTimeOffset.UtcNow,
            actorUserId,
            "owner-api"));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    [UnitOfWork]
    public virtual async Task<bool> EnsurePlatformOwnerBootstrapAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        using (_tenantFilter.Disable())
        {
            var hasOwner = await db.CapabilityGrants
                .AsNoTracking()
                .AnyAsync(
                    grant => grant.Capability == VitreumCapability.PlatformOwner,
                    cancellationToken);
            if (hasOwner)
            {
                return false;
            }

            var capabilityWasPreviouslyManaged = await db.CapabilityAudits
                .AsNoTracking()
                .AnyAsync(
                    audit => audit.Capability == VitreumCapability.PlatformOwner,
                    cancellationToken);
            if (capabilityWasPreviouslyManaged)
            {
                return false;
            }

            return await GrantCapabilityCoreAsync(
                targetUserId,
                VitreumCapability.PlatformOwner,
                null,
                "bootstrap-config",
                cancellationToken);
        }
    }

    private async Task RequirePlatformOwnerAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (!await HasCapabilityAsync(userId, VitreumCapability.PlatformOwner, cancellationToken))
        {
            throw new BusinessException("identity.platform_owner_required");
        }
    }

    private async Task<bool> GrantCapabilityCoreAsync(
        Guid targetUserId,
        VitreumCapability capability,
        Guid? actorUserId,
        string source,
        CancellationToken cancellationToken)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        using (_tenantFilter.Disable())
        {
            var targetExists = await db.Users
                .AsNoTracking()
                .AnyAsync(user => user.Id == targetUserId, cancellationToken);
            if (!targetExists)
            {
                throw new BusinessException("identity.user_not_found");
            }

            var alreadyGranted = await db.CapabilityGrants
                .AsNoTracking()
                .AnyAsync(
                    grant => grant.UserId == targetUserId && grant.Capability == capability,
                    cancellationToken);
            if (alreadyGranted)
            {
                return false;
            }

            var now = DateTimeOffset.UtcNow;
            db.CapabilityGrants.Add(new UserCapabilityGrant(
                _guidGenerator.Create(),
                targetUserId,
                capability,
                now,
                actorUserId,
                source));
            db.CapabilityAudits.Add(new UserCapabilityAudit(
                _guidGenerator.Create(),
                targetUserId,
                capability,
                "granted",
                now,
                actorUserId,
                source));
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}
