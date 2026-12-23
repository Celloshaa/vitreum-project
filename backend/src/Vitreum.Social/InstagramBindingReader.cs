using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Social;

public interface IInstagramBindingReader
{
    Task<bool> IsConnectedAsync(
        Guid tenantId,
        Guid accountBindingId,
        CancellationToken cancellationToken = default);
}

internal sealed class InstagramBindingReader(
    IDbContextProvider<VitreumSocialDbContext> contexts,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager units) : IInstagramBindingReader
{
    public async Task<bool> IsConnectedAsync(
        Guid tenantId,
        Guid accountBindingId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || accountBindingId == Guid.Empty)
        {
            return false;
        }

        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var connected = await db.InstagramAccounts
            .AsNoTracking()
            .AnyAsync(
                account => account.TenantId == tenantId &&
                           account.Id == accountBindingId &&
                           account.Connected,
                cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return connected;
    }
}
