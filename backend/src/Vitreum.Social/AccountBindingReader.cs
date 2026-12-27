using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Social;

public sealed record VitreumAccountBinding(
    Guid Id,
    Guid TenantId,
    Guid OwnerUserId,
    string Provider,
    string Platform,
    Guid ProviderApiKeyId,
    string ProviderProfileId,
    string ProviderAccountId,
    string NativeIdentityNamespace,
    string? VerifiedNativeAccountId,
    long AuthorizationGeneration,
    bool Connected);

public interface IAccountBindingReader
{
    Task<VitreumAccountBinding?> GetByBindingAsync(
        Guid tenantId,
        Guid bindingId,
        CancellationToken cancellationToken = default);

    Task<VitreumAccountBinding?> GetAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VitreumAccountBinding>> ListAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform = null,
        CancellationToken cancellationToken = default);

    Task<VitreumAccountBinding?> GetConnectedAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform = null,
        CancellationToken cancellationToken = default);
}

internal sealed class AccountBindingReader(
    IDbContextProvider<VitreumSocialDbContext> contexts,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager units) : IAccountBindingReader, ITransientDependency
{
    public async Task<VitreumAccountBinding?> GetByBindingAsync(
        Guid tenantId,
        Guid bindingId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || bindingId == Guid.Empty)
        {
            return null;
        }

        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var query =
            from account in db.AccountBindings
            join connection in db.UserProviderConnections
                on account.UserProviderConnectionId equals (Guid?)connection.Id
            where account.Id == bindingId &&
                  account.TenantId == tenantId &&
                  account.OwnerUserId != null &&
                  account.OwnerUserId != Guid.Empty &&
                  connection.TenantId == tenantId &&
                  connection.UserId == account.OwnerUserId
            select new VitreumAccountBinding(
                account.Id,
                tenantId,
                account.OwnerUserId!.Value,
                connection.Provider,
                connection.Platform,
                connection.ApiKeyId,
                account.ProviderProfileId,
                account.ProviderAccountId,
                account.NativeIdentityNamespace,
                account.VerifiedNativeAccountId,
                account.AuthorizationGeneration,
                account.Connected);
        var result = await query.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }

    public async Task<VitreumAccountBinding?> GetAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || ownerUserId == Guid.Empty || bindingId == Guid.Empty)
        {
            return null;
        }

        var bindings = await QueryAsync(
            tenantId,
            ownerUserId,
            platform: null,
            connectedOnly: false,
            bindingId: bindingId,
            cancellationToken);
        return bindings.SingleOrDefault();
    }

    public Task<IReadOnlyList<VitreumAccountBinding>> ListAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform = null,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || ownerUserId == Guid.Empty)
        {
            return Task.FromResult<IReadOnlyList<VitreumAccountBinding>>([]);
        }

        return QueryAsync(
            tenantId,
            ownerUserId,
            platform,
            connectedOnly: false,
            bindingId: null,
            cancellationToken);
    }

    public async Task<VitreumAccountBinding?> GetConnectedAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform = null,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || ownerUserId == Guid.Empty)
        {
            return null;
        }

        var bindings = await QueryAsync(
            tenantId,
            ownerUserId,
            platform,
            connectedOnly: true,
            bindingId: null,
            cancellationToken);
        return bindings.OrderByDescending(binding => binding.AuthorizationGeneration).FirstOrDefault();
    }

    private async Task<IReadOnlyList<VitreumAccountBinding>> QueryAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform,
        bool connectedOnly,
        Guid? bindingId,
        CancellationToken cancellationToken)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var query =
            from account in db.AccountBindings
            join connection in db.UserProviderConnections
                on account.UserProviderConnectionId equals (Guid?)connection.Id
            where account.TenantId == tenantId &&
                  account.OwnerUserId == ownerUserId &&
                  connection.TenantId == tenantId &&
                  connection.UserId == ownerUserId &&
                  (!connectedOnly || account.Connected) &&
                  (platform == null || connection.Platform == platform) &&
                  (bindingId == null || account.Id == bindingId)
            select new VitreumAccountBinding(
                account.Id,
                tenantId,
                ownerUserId,
                connection.Provider,
                connection.Platform,
                connection.ApiKeyId,
                account.ProviderProfileId,
                account.ProviderAccountId,
                account.NativeIdentityNamespace,
                account.VerifiedNativeAccountId,
                account.AuthorizationGeneration,
                account.Connected);
        var result = await query.AsNoTracking().ToListAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }
}
