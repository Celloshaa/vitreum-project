using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminSocialInboundConsumer(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICancellationTokenProvider cancellationTokens)
    : IDistributedEventHandler<SocialMessageReceivedEto>, ITransientDependency
{
    public async Task HandleEventAsync(SocialMessageReceivedEto item)
    {
        var cancellationToken = cancellationTokens.Token;
        var db = await contexts.GetDbContextAsync();

        var customer = await db.Customers.SingleOrDefaultAsync(
            x => x.TenantId == item.TenantId &&
                 x.Provider == item.Provider &&
                 x.ProviderCustomerId == item.SenderId,
            cancellationToken);

        if (customer is null)
        {
            customer = new AdminCustomer(
                Guid.NewGuid(),
                item.TenantId,
                item.Provider,
                item.SenderId,
                item.ObservedAt);
            db.Customers.Add(customer);
        }

        var conversation = await db.Conversations.SingleOrDefaultAsync(
            x => x.TenantId == item.TenantId &&
                 x.ProviderConversationId == item.ConversationId,
            cancellationToken);

        if (conversation is null)
        {
            conversation = new AdminConversation(
                Guid.NewGuid(),
                item.TenantId,
                customer.Id,
                item.ConversationId,
                item.ObservedAt);
            db.Conversations.Add(conversation);
        }

        var messageExists = item.ProviderMessageId is not null
            ? await db.Messages.AnyAsync(
                x => x.TenantId == item.TenantId &&
                     x.ProviderMessageId == item.ProviderMessageId,
                cancellationToken)
            : await db.Messages.AnyAsync(
                x => x.TenantId == item.TenantId &&
                     x.ProviderEventId == item.ProviderEventId,
                cancellationToken);

        if (messageExists)
        {
            return;
        }

        customer.Touch(item.ObservedAt);
        var revision = conversation.RecordInbound(item.ObservedAt);

        if (item.Actionable &&
            !item.Historical &&
            !conversation.ProviderStandby &&
            string.Equals(conversation.Ownership, "ai", StringComparison.Ordinal))
        {
            conversation.ScheduleAi(revision, DateTimeOffset.UtcNow);
        }

        db.Messages.Add(new AdminMessage(
            Guid.NewGuid(),
            item.TenantId,
            conversation.Id,
            customer.Id,
            item.ProviderMessageId,
            item.ProviderEventId,
            commandIdentity: null,
            conversationRevision: revision,
            "inbound",
            "customer",
            item.Text ?? string.Empty,
            item.ObservedAt,
            item.Historical ? "provider-history" : "provider-live"));

        await db.SaveChangesAsync(cancellationToken);
    }
}
