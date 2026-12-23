using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminAccountAutomationHandler(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICancellationTokenProvider cancellation)
    : IDistributedEventHandler<SocialAccountEventEto>, ITransientDependency
{
    public async Task HandleEventAsync(SocialAccountEventEto item)
    {
        bool? blocked = item.Change switch
        {
            SocialAccountChange.Restricted or
            SocialAccountChange.Disconnected or
            SocialAccountChange.PermissionsChanged => true,
            SocialAccountChange.Connected or
            SocialAccountChange.Reconnected or
            SocialAccountChange.Recovered => false,
            _ => null
        };
        if (blocked is null ||
            item.Context.TenantId == Guid.Empty ||
            item.Context.AccountBindingId == Guid.Empty)
        {
            return;
        }

        var ct = cancellation.Token;
        var db = await contexts.GetDbContextAsync();
        var conversations = await db.Conversations
            .Where(conversation =>
                conversation.TenantId == item.Context.TenantId &&
                conversation.AccountBindingId == item.Context.AccountBindingId)
            .ToListAsync(ct);
        foreach (var conversation in conversations)
        {
            conversation.SetAutomationBlocked(blocked.Value, item.Context.GeneratedAt);
        }
    }
}
