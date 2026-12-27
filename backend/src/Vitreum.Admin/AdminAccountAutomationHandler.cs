using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminAccountAutomationHandler(
    ICancellationTokenProvider cancellation,
    IAccountBindingReader bindings,
    ConversationStore conversations)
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

        var binding = await bindings.GetByBindingAsync(
            item.Context.TenantId,
            item.Context.AccountBindingId,
            cancellation.Token);
        if (binding is null)
        {
            return;
        }

        await conversations.SetAutomationBlockedForBindingAsync(
            item.Context.TenantId,
            binding.Id,
            binding.AuthorizationGeneration,
            blocked.Value,
            item.Context.GeneratedAt,
            cancellation.Token);
    }
}
