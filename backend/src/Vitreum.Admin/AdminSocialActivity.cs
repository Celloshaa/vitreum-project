using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

internal enum SocialActivityKind { Comment, Mention, ReactionAdded, ReactionRemoved, Referral }

internal sealed class AdminSocialActivity : Entity<Guid>, IMultiTenant
{
    internal AdminSocialActivity() { }

    internal AdminSocialActivity(Guid id) : base(id) { }

    public Guid? TenantId { get; init; }
    public Guid AccountBindingId { get; init; }
    public Guid? CustomerId { get; init; }
    public required string DeliveryId { get; init; }
    public SocialActivityKind Kind { get; init; }
    public string? ResourceId { get; init; }
    public string? PlatformPostId { get; init; }
    public string? ConversationId { get; init; }
    public string? Text { get; init; }
    public string? ReactionEmoji { get; init; }
    public string? ReferralReference { get; init; }
    public string? ReferralSource { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}
