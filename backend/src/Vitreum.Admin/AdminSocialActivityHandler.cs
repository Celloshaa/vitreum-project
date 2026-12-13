using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminSocialActivityHandler(
    IDbContextProvider<VitreumAdminDbContext> contexts, ICancellationTokenProvider cancellation)
    : IDistributedEventHandler<SocialCommentReceivedEto>,
      IDistributedEventHandler<SocialMentionReceivedEto>,
      IDistributedEventHandler<SocialReactionReceivedEto>,
      IDistributedEventHandler<SocialReferralReceivedEto>,
      IDistributedEventHandler<SocialConversationEventEto>,
      ITransientDependency
{
    public Task HandleEventAsync(SocialCommentReceivedEto item) =>
        item.IsOwnAccount ? Task.CompletedTask :
        RecordAsync(item.Context, item.ActorId, item.CreatedAt, customer => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            CustomerId = customer,
            DeliveryId = item.Context.DeliveryId,
            Kind = SocialActivityKind.Comment,
            ResourceId = item.CommentId,
            PlatformPostId = item.PlatformPostId,
            Text = item.Text,
            OccurredAt = item.CreatedAt
        });

    public Task HandleEventAsync(SocialMentionReceivedEto item) =>
        RecordAsync(item.Context, item.ActorId, item.PublishedAt, customer => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            CustomerId = customer,
            DeliveryId = item.Context.DeliveryId,
            Kind = SocialActivityKind.Mention,
            ResourceId = item.CommentId ?? item.MentionId,
            PlatformPostId = item.MediaId,
            Text = item.Text,
            OccurredAt = item.PublishedAt
        });

    public Task HandleEventAsync(SocialReactionReceivedEto item) =>
        RecordAsync(item.Context, item.ActorId, item.ReactedAt, customer => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            CustomerId = customer,
            DeliveryId = item.Context.DeliveryId,
            Kind = item.Removed ? SocialActivityKind.ReactionRemoved : SocialActivityKind.ReactionAdded,
            ResourceId = item.PlatformMessageId,
            ConversationId = item.ConversationId,
            ReactionEmoji = item.Emoji,
            OccurredAt = item.ReactedAt
        });

    public Task HandleEventAsync(SocialReferralReceivedEto item) =>
        RecordAsync(item.Context, item.ActorId, item.ReceivedAt, customer => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            CustomerId = customer,
            DeliveryId = item.Context.DeliveryId,
            Kind = SocialActivityKind.Referral,
            ConversationId = item.ConversationId,
            ReferralReference = item.Reference,
            ReferralSource = item.Source,
            OccurredAt = item.ReceivedAt
        });

    public async Task HandleEventAsync(SocialConversationEventEto item)
    {
        if (item.Change != SocialConversationChange.Started || string.IsNullOrWhiteSpace(item.ActorId)) return;
        var db = await contexts.GetDbContextAsync();
        await TouchCustomerAsync(db, item.Context.TenantId, item.ActorId, item.ChangedAt, cancellation.Token);
    }

    private async Task RecordAsync(
        SocialEventContext context, string? actor, DateTimeOffset occurredAt, Func<Guid?, AdminSocialActivity> build)
    {
        var ct = cancellation.Token;
        var db = await contexts.GetDbContextAsync();
        var customer = string.IsNullOrWhiteSpace(actor)
            ? null
            : await TouchCustomerAsync(db, context.TenantId, actor, occurredAt, ct);
        db.SocialActivities.Add(build(customer?.Id));
    }

    private static async Task<AdminCustomer> TouchCustomerAsync(
        VitreumAdminDbContext db, Guid tenantId, string actor, DateTimeOffset occurredAt, CancellationToken ct)
    {
        const string provider = "zernio";
        var customer = await db.Customers.SingleOrDefaultAsync(
            entry => entry.TenantId == tenantId && entry.Provider == provider && entry.ProviderCustomerId == actor, ct);
        if (customer is null)
        {
            customer = new AdminCustomer(Guid.NewGuid(), tenantId, provider, actor, occurredAt);
            db.Customers.Add(customer);
        }
        else
        {
            customer.Touch(occurredAt);
        }
        return customer;
    }
}
