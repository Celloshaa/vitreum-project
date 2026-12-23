using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminSocialActivityHandler(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICancellationTokenProvider cancellation,
    IInstagramBindingReader bindings)
    : IDistributedEventHandler<SocialCommentReceivedEto>,
      IDistributedEventHandler<SocialMentionReceivedEto>,
      IDistributedEventHandler<SocialReactionReceivedEto>,
      IDistributedEventHandler<SocialReferralReceivedEto>,
      IDistributedEventHandler<SocialConversationEventEto>,
      ITransientDependency
{
    public async Task HandleEventAsync(SocialCommentReceivedEto item)
    {
        if (item.IsOwnAccount)
        {
            return;
        }

        var ct = cancellation.Token;
        var db = await contexts.GetDbContextAsync();
        var customer = string.IsNullOrWhiteSpace(item.ActorId)
            ? null
            : await TouchCustomerAsync(db, item.Context.TenantId, item.ActorId, item.CreatedAt, ct);
        db.SocialActivities.Add(new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            CustomerId = customer?.Id,
            DeliveryId = item.Context.DeliveryId,
            Kind = SocialActivityKind.Comment,
            ResourceId = item.CommentId,
            PlatformPostId = item.PlatformPostId,
            Text = item.Text,
            OccurredAt = item.CreatedAt
        });

        if (customer is null ||
            item.Context.TenantId == Guid.Empty ||
            item.Context.AccountBindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(item.PlatformPostId) ||
            string.IsNullOrWhiteSpace(item.CommentId) ||
            !InstagramChannelEvidenceReader.HasTextContent(item.Text) ||
            !await bindings.IsConnectedAsync(
                item.Context.TenantId,
                item.Context.AccountBindingId,
                ct))
        {
            return;
        }

        var existing = await db.Conversations.SingleOrDefaultAsync(
            conversation => conversation.TenantId == item.Context.TenantId &&
                            conversation.Channel == "public_comment" &&
                            conversation.PlatformPostId == item.PlatformPostId &&
                            conversation.PlatformCommentId == item.CommentId,
            ct);
        if (existing is not null)
        {
            existing.TryBindIdentity(item.Context.AccountBindingId);
            return;
        }

        var conversation = new AdminConversation(
            Guid.NewGuid(),
            item.Context.TenantId,
            customer.Id,
            CommentConversationKey(item.PlatformPostId, item.CommentId),
            item.CreatedAt,
            accountBindingId: item.Context.AccountBindingId,
            channel: "public_comment",
            platformPostId: item.PlatformPostId,
            platformCommentId: item.CommentId);
        var revision = conversation.RecordInbound(item.CreatedAt);
        conversation.ScheduleAi(revision, DateTimeOffset.UtcNow);
        db.Conversations.Add(conversation);
    }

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
        var actorId = item.ActorId ?? item.PlatformConversationId;
        var db = await contexts.GetDbContextAsync();
        var ct = cancellation.Token;
        if (item.Change == SocialConversationChange.Started)
        {
            await TouchCustomerAsync(db, item.Context.TenantId, actorId, item.ChangedAt, ct);
            return;
        }

        var conversations = await (
            from conversation in db.Conversations
            join customer in db.Customers on conversation.CustomerId equals customer.Id
            where conversation.TenantId == item.Context.TenantId &&
                customer.TenantId == item.Context.TenantId &&
                customer.Provider == "zernio" && customer.ProviderCustomerId == actorId
            select conversation).ToListAsync(ct);
        foreach (var conversation in conversations)
        {
            conversation.SetProviderControl(item.ControlOwner != "app", item.ChangedAt);
        }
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

    private static string CommentConversationKey(string postId, string commentId) =>
        "comment:" + Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(postId + "\0" + commentId)));
}
