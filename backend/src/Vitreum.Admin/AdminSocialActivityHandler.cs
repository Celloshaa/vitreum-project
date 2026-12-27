using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminSocialActivityHandler(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICancellationTokenProvider cancellation,
    IAccountBindingReader bindings,
    ConversationStore conversations,
    InstagramPostObservationStore? postObservations = null)
    : IDistributedEventHandler<SocialCommentReceivedEto>,
      IDistributedEventHandler<SocialMentionReceivedEto>,
      IDistributedEventHandler<SocialReactionReceivedEto>,
      IDistributedEventHandler<SocialReferralReceivedEto>,
      IDistributedEventHandler<SocialConversationEventEto>,
      IDistributedEventHandler<SocialPublishingEventEto>,
      ITransientDependency
{
    public Task HandleEventAsync(SocialCommentReceivedEto item) =>
        HandleCommentAsync(item, cancellation.Token);

    public Task HandleEventAsync(SocialMentionReceivedEto item) =>
        RecordAsync(item.Context, () => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            DeliveryId = item.Context.DeliveryId,
            Kind = SocialActivityKind.Mention,
            ResourceId = item.CommentId ?? item.MentionId,
            PlatformPostId = item.MediaId,
            Text = item.Text,
            OccurredAt = item.PublishedAt
        });

    public Task HandleEventAsync(SocialReactionReceivedEto item) =>
        RecordAsync(item.Context, () => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            DeliveryId = item.Context.DeliveryId,
            Kind = item.Removed ? SocialActivityKind.ReactionRemoved : SocialActivityKind.ReactionAdded,
            ResourceId = item.PlatformMessageId,
            ConversationId = item.ConversationId,
            ReactionEmoji = item.Emoji,
            OccurredAt = item.ReactedAt
        });

    public Task HandleEventAsync(SocialReferralReceivedEto item) =>
        RecordAsync(item.Context, () => new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = item.Context.TenantId,
            AccountBindingId = item.Context.AccountBindingId,
            DeliveryId = item.Context.DeliveryId,
            Kind = SocialActivityKind.Referral,
            ConversationId = item.ConversationId,
            ReferralReference = item.Reference,
            ReferralSource = item.Source,
            OccurredAt = item.ReceivedAt
        });

    public Task HandleEventAsync(SocialPublishingEventEto item) =>
        HandlePublishingAsync(item, cancellation.Token);

    public async Task HandleEventAsync(SocialConversationEventEto item)
    {
        if (item.Change != SocialConversationChange.ControlChanged ||
            item.Context.TenantId == Guid.Empty ||
            item.Context.AccountBindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(item.PlatformConversationId))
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

        await conversations.SetProviderControlForThreadAsync(
            item.Context.TenantId,
            binding.Id,
            binding.AuthorizationGeneration,
            item.PlatformConversationId,
            item.ControlOwner != "app",
            item.ChangedAt,
            cancellation.Token);
    }

    private async Task HandleCommentAsync(
        SocialCommentReceivedEto item,
        CancellationToken cancellationToken)
    {
        var ctx = item.Context;
        if (item.IsOwnAccount)
        {
            if (ctx.TenantId == Guid.Empty ||
                ctx.AccountBindingId == Guid.Empty ||
                string.IsNullOrWhiteSpace(item.ActorId) ||
                string.IsNullOrWhiteSpace(item.PlatformPostId) ||
                string.IsNullOrWhiteSpace(item.CommentId) ||
                string.IsNullOrWhiteSpace(item.ParentCommentId) ||
                !InstagramChannelEvidenceReader.HasTextContent(item.Text))
            {
                return;
            }

            var ownBinding = await bindings.GetByBindingAsync(
                ctx.TenantId,
                ctx.AccountBindingId,
                cancellationToken);
            if (ownBinding is null || !ownBinding.Connected)
            {
                return;
            }

            var parent = await conversations.FindProviderMessageAsync(
                ctx.TenantId,
                ownBinding.Id,
                ownBinding.AuthorizationGeneration,
                providerThreadId: null,
                item.ParentCommentId.Trim(),
                cancellationToken);
            if (parent is null ||
                !string.Equals(parent.Projection.PostId, item.PlatformPostId, StringComparison.Ordinal))
            {
                return;
            }

            var ownNamespace = AdminSocialInboundConsumer.CounterpartyNamespace(ownBinding);
            await conversations.AppendNativeMessageAsync(
                new ConversationAppendRequest(
                    ctx.TenantId,
                    ownBinding.OwnerUserId,
                    ownBinding.Id,
                    ownBinding.AuthorizationGeneration,
                    ownBinding.Platform,
                    parent.Conversation.CounterpartyNamespace,
                    parent.Conversation.CounterpartyNativeId,
                    ConversationInteractionTypes.Comment,
                    Guid.NewGuid(),
                    $"comment:{item.CommentId}",
                    ConversationActors.Page,
                    ownNamespace,
                    item.ActorId.Trim(),
                    item.Text,
                    Transcript: null,
                    item.CreatedAt,
                    DateTimeOffset.UtcNow,
                    ProviderThreadId: null,
                    item.CommentId,
                    item.PlatformPostId,
                    ParentProviderMessageId: item.ParentCommentId.Trim(),
                    ReplyToMessageId: null,
                    ContentState: ConversationContentStates.Observed,
                    Visibility: ConversationVisibilities.Visible,
                    SourceUpdatedAt: null,
                    ResultReferences: null,
                    Media: null,
                    ScheduleWork: false,
                    CompareMedia: false),
                cancellationToken);
            return;
        }

        var db = await contexts.GetDbContextAsync();
        db.SocialActivities.Add(new AdminSocialActivity(Guid.NewGuid())
        {
            TenantId = ctx.TenantId,
            AccountBindingId = ctx.AccountBindingId,
            DeliveryId = ctx.DeliveryId,
            Kind = SocialActivityKind.Comment,
            ResourceId = item.CommentId,
            PlatformPostId = item.PlatformPostId,
            Text = item.Text,
            OccurredAt = item.CreatedAt
        });
        await db.SaveChangesAsync(cancellationToken);

        if (ctx.TenantId == Guid.Empty ||
            ctx.AccountBindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(item.ActorId) ||
            string.IsNullOrWhiteSpace(item.PlatformPostId) ||
            string.IsNullOrWhiteSpace(item.CommentId) ||
            !InstagramChannelEvidenceReader.HasTextContent(item.Text))
        {
            return;
        }

        var binding = await bindings.GetByBindingAsync(
            ctx.TenantId,
            ctx.AccountBindingId,
            cancellationToken);
        if (binding is null ||
            !binding.Connected)
        {
            return;
        }

        var namespaceId = AdminSocialInboundConsumer.CounterpartyNamespace(binding);
        var actorId = item.ActorId.Trim();
        await conversations.AppendNativeMessageAsync(
            new ConversationAppendRequest(
                ctx.TenantId,
                binding.OwnerUserId,
                binding.Id,
                binding.AuthorizationGeneration,
                binding.Platform,
                namespaceId,
                actorId,
                ConversationInteractionTypes.Comment,
                Guid.NewGuid(),
                $"comment:{item.CommentId}",
                ConversationActors.Customer,
                namespaceId,
                actorId,
                item.Text,
                Transcript: null,
                item.CreatedAt,
                DateTimeOffset.UtcNow,
                ProviderThreadId: null,
                item.CommentId,
                item.PlatformPostId,
                ParentProviderMessageId: string.IsNullOrWhiteSpace(item.ParentCommentId)
                    ? null
                    : item.ParentCommentId.Trim(),
                ReplyToMessageId: null,
                ContentState: ConversationContentStates.Observed,
                Visibility: ConversationVisibilities.Visible,
                SourceUpdatedAt: null,
                ResultReferences: null,
                Media: null,
                ScheduleWork: item.Actionable && !item.Historical,
                CompareMedia: false),
            cancellationToken);
    }

    private async Task RecordAsync(
        SocialEventContext context,
        Func<AdminSocialActivity> build)
    {
        var db = await contexts.GetDbContextAsync();
        db.SocialActivities.Add(build());
        await db.SaveChangesAsync(cancellation.Token);
    }

    private async Task HandlePublishingAsync(
        SocialPublishingEventEto item,
        CancellationToken cancellationToken)
    {
        if (postObservations is null ||
            item.Context.TenantId == Guid.Empty ||
            item.Context.AccountBindingId == Guid.Empty ||
            item.Change is not (SocialPublishingChange.ExternalCreated
                or SocialPublishingChange.ExternalUpdated
                or SocialPublishingChange.ExternalDeleted
                or SocialPublishingChange.PlatformDeleted))
        {
            return;
        }

        var postId = item.PlatformPostId ?? item.PostId;
        if (string.IsNullOrWhiteSpace(postId))
        {
            return;
        }

        var binding = await bindings.GetByBindingAsync(
            item.Context.TenantId,
            item.Context.AccountBindingId,
            cancellationToken);
        if (binding is null)
        {
            return;
        }

        var unavailable = item.Change is SocialPublishingChange.ExternalDeleted
            or SocialPublishingChange.PlatformDeleted;
        await postObservations.InvalidateAsync(
            binding.TenantId,
            binding.OwnerUserId,
            binding.Id,
            binding.AuthorizationGeneration,
            binding.Platform,
            postId,
            unavailable,
            item.Change.ToString(),
            item.Context.GeneratedAt,
            cancellationToken);
    }
}
