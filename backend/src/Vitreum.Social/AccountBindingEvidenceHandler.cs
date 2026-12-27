using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Social;

internal sealed class AccountBindingEvidenceHandler(
    IDbContextProvider<VitreumSocialDbContext> contexts,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager units) :
    IDistributedEventHandler<SocialAccountEventEto>,
    ITransientDependency
{
    public async Task HandleEventAsync(SocialAccountEventEto item)
    {
        if (!TryEvidence(item, out var evidence))
        {
            return;
        }

        using (currentTenant.Change(item.Context.TenantId))
        using (var uow = units.Begin(requiresNew: false, isTransactional: true))
        {
            var db = await contexts.GetDbContextAsync();
            var binding = await db.AccountBindings
                .SingleOrDefaultAsync(account =>
                    account.TenantId == item.Context.TenantId &&
                    account.Id == item.Context.AccountBindingId);
            if (binding is null ||
                binding.IsEvidenceStale(item.Context.GeneratedAt, item.Context.DeliveryId))
            {
                await uow.CompleteAsync();
                return;
            }

            if (evidence.Connected is true)
            {
                binding.MarkConnected();
            }
            else if (evidence.Connected is false)
            {
                binding.MarkDisconnected();
            }

            binding.RecordProviderEvidence(
                evidence.HealthCode,
                evidence.NeedsReconnect,
                null,
                item.Context.GeneratedAt,
                item.Context.DeliveryId,
                item.Username);
            await db.SaveChangesAsync();
            await uow.CompleteAsync();
        }
    }

    private static bool TryEvidence(
        SocialAccountEventEto item,
        out AccountEvidence evidence)
    {
        evidence = item.Change switch
        {
            SocialAccountChange.Connected => new(true, "connected", false),
            SocialAccountChange.Reconnected => new(true, "connected", false),
            SocialAccountChange.Recovered => new(true, "recovered", false),
            SocialAccountChange.Disconnected => new(false, "disconnected", false),
            SocialAccountChange.Restricted => new(null, "restricted", true),
            SocialAccountChange.PermissionsChanged => new(null, "permissions_changed", true),
            _ => default
        };
        return item.Change is SocialAccountChange.Connected or
            SocialAccountChange.Reconnected or
            SocialAccountChange.Recovered or
            SocialAccountChange.Disconnected or
            SocialAccountChange.Restricted or
            SocialAccountChange.PermissionsChanged;
    }

    private readonly record struct AccountEvidence(
        bool? Connected,
        string HealthCode,
        bool NeedsReconnect);
}
