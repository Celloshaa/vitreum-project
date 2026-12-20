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
    public virtual async Task<string> GetAuthorLabelAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        using (_tenantFilter.Disable())
        {
            var displayName = await db.ExternalIdentities
                .AsNoTracking()
                .Where(identity => identity.UserId == userId && identity.DisplayName != null)
                .OrderBy(identity => identity.Provider)
                .Select(identity => identity.DisplayName)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                return displayName.Trim();
            }

            var username = await db.Users
                .AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => user.Username)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(username))
            {
                return username.Trim();
            }
        }

        return "مالک Vitreum";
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
}
