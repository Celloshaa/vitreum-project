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
    : IDistributedEventHandler<SocialMessageReceivedEto>, IDistributedEventHandler<SocialMessageLifecycleEto>, ITransientDependency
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

    public async Task HandleEventAsync(SocialMessageLifecycleEto item)
    {
        if (item.Change == SocialMessageChange.Sent)
            return;

        var ct = cancellationTokens.Token;
        var db = await contexts.GetDbContextAsync();
        var tenantId = item.Context.TenantId;
        var existing = await (
            from message in db.Messages
            join conversation in db.Conversations on message.ConversationId equals conversation.Id
            where message.TenantId == tenantId &&
                  conversation.TenantId == tenantId &&
                  message.ProviderMessageId == item.PlatformMessageId &&
                  conversation.ProviderConversationId == item.ConversationId
            select new { Message = message, Conversation = conversation }).SingleOrDefaultAsync(ct);
        if (existing is null)
            return;

        if (item.Change == SocialMessageChange.Read)
            existing.Message.RecordProviderRead(item.ChangedAt);
        else if (existing.Message.ApplyProviderContentChange(item.EditedText, item.ChangedAt, item.Change == SocialMessageChange.Deleted))
            existing.Conversation.InvalidatePendingAiForContentChange();
        await db.SaveChangesAsync(ct);
    }
}
