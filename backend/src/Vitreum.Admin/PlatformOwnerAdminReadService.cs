using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Data;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

public sealed record PlatformOwnerAdminOverview(
    long TenantCount,
    long CustomerCount,
    long ConversationCount,
    long PendingAiConversationCount,
    long ProcessingAiConversationCount,
    long RetryingAiConversationCount,
    long ProviderStandbyConversationCount,
    long PendingFollowUpCount,
    long DueFollowUpCount);

public sealed record PlatformOwnerAdminAttentionItem(
    string Kind,
    Guid TenantId,
    Guid CustomerId,
    Guid? ConversationId,
    string State,
    int? AttemptCount,
    DateTimeOffset OccurredAt,
    DateTimeOffset? NextActionAt,
    string? Detail,
    string ResourceId);

public sealed record PlatformOwnerCustomerProfile(
    Guid CustomerId,
    Guid TenantId,
    string Provider,
    string ProviderCustomerId,
    string? Username,
    string? DisplayName,
    string LifecycleState,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastInteractionAt,
    DateTimeOffset? NextFollowUpAt,
    DateTimeOffset UpdatedAt);

public sealed record PlatformOwnerConversationSummary(
    Guid ConversationId,
    string ProviderConversationId,
    string Ownership,
    long Revision,
    DateTimeOffset? LastInboundAt,
    DateTimeOffset? LastOutboundAt,
    long? PendingAiRevision,
    long? ProcessingAiRevision,
    DateTimeOffset? AiLeaseUntil,
    DateTimeOffset? NextAiAttemptAt,
    int AiAttemptCount,
    bool ProviderStandby,
    DateTimeOffset UpdatedAt);

public sealed record PlatformOwnerFollowUpSummary(
    Guid FollowUpId,
    Guid? ConversationId,
    DateTimeOffset DueAt,
    string Reason,
    string Status);

public sealed record PlatformOwnerMessageSummary(
    Guid MessageId,
    Guid ConversationId,
    string Direction,
    string Actor,
    string Text,
    DateTimeOffset OccurredAt,
    string Source,
    string? CommandIdentity,
    string? ProviderEventId,
    string? ProviderMessageId);

public sealed record PlatformOwnerSocialActivitySummary(
    Guid ActivityId,
    string Kind,
    string DeliveryId,
    string? ResourceId,
    string? PlatformPostId,
    string? ConversationId,
    string? Text,
    DateTimeOffset OccurredAt);

public sealed record PlatformOwnerRelationshipFactSummary(
    string FactKey,
    string FactValue,
    string Source,
    double Confidence,
    int Version,
    DateTimeOffset EffectiveAt);

public sealed record PlatformOwnerCustomer360(
    PlatformOwnerCustomerProfile Customer,
    IReadOnlyList<PlatformOwnerConversationSummary> Conversations,
    IReadOnlyList<PlatformOwnerFollowUpSummary> FollowUps,
    IReadOnlyList<PlatformOwnerMessageSummary> RecentMessages,
    IReadOnlyList<PlatformOwnerSocialActivitySummary> RecentSocialActivity,
    IReadOnlyList<PlatformOwnerRelationshipFactSummary> ActiveRelationshipFacts);

public sealed class PlatformOwnerAdminReadService(
    IServiceScopeFactory scopeFactory,
    IDataFilter<IMultiTenant> tenantFilter)
{
    public async Task<PlatformOwnerAdminOverview> GetOverviewAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();
        using (tenantFilter.Disable())
        {
            var tenantCount = await db.Customers.AsNoTracking()
                .Where(item => item.TenantId != null)
                .Select(item => item.TenantId)
                .Distinct()
                .LongCountAsync(cancellationToken);
            var customerCount = await db.Customers.AsNoTracking().LongCountAsync(cancellationToken);
            var conversationCount = await db.Conversations.AsNoTracking().LongCountAsync(cancellationToken);
            var pendingAi = await db.Conversations.AsNoTracking()
                .LongCountAsync(item => item.PendingAiRevision != null, cancellationToken);
            var processingAi = await db.Conversations.AsNoTracking()
                .LongCountAsync(item => item.ProcessingAiRevision != null, cancellationToken);
            var retryingAi = await db.Conversations.AsNoTracking()
                .LongCountAsync(item => item.AiAttemptCount > 0 && item.NextAiAttemptAt != null, cancellationToken);
            var providerStandby = await db.Conversations.AsNoTracking()
                .LongCountAsync(item => item.ProviderStandby, cancellationToken);
            var pendingFollowUps = await db.FollowUps.AsNoTracking()
                .LongCountAsync(item => item.Status == "pending", cancellationToken);
            var dueFollowUps = await db.FollowUps.AsNoTracking()
                .LongCountAsync(item => item.Status == "pending" && item.DueAt <= now, cancellationToken);
            return new(tenantCount, customerCount, conversationCount, pendingAi, processingAi, retryingAi, providerStandby, pendingFollowUps, dueFollowUps);
        }
    }

    public async Task<IReadOnlyList<PlatformOwnerAdminAttentionItem>> GetAttentionAsync(
        DateTimeOffset now,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();
        using (tenantFilter.Disable())
        {
            var conversationRows = await db.Conversations.AsNoTracking()
                .Where(item => item.TenantId != null && (item.ProviderStandby || item.PendingAiRevision != null || item.ProcessingAiRevision != null || item.AiAttemptCount > 0))
                .OrderByDescending(item => item.UpdatedAt)
                .Take(limit)
                .Select(item => new
                {
                    TenantId = item.TenantId!.Value,
                    item.CustomerId,
                    ConversationId = item.Id,
                    item.ProviderStandby,
                    item.PendingAiRevision,
                    item.ProcessingAiRevision,
                    item.AiAttemptCount,
                    item.NextAiAttemptAt,
                    item.UpdatedAt,
                    item.ProviderConversationId
                })
                .ToListAsync(cancellationToken);

            var followUpRows = await db.FollowUps.AsNoTracking()
                .Where(item => item.TenantId != null && item.Status == "pending" && item.DueAt <= now)
                .OrderBy(item => item.DueAt)
                .Take(limit)
                .Select(item => new
                {
                    TenantId = item.TenantId!.Value,
                    item.CustomerId,
                    item.ConversationId,
                    item.Id,
                    item.DueAt,
                    item.Reason
                })
                .ToListAsync(cancellationToken);

            var conversationItems = conversationRows.Select(row =>
            {
                var kind = row.ProviderStandby ? "provider_standby" : row.AiAttemptCount > 0 && row.NextAiAttemptAt != null ? "ai_retry" : row.ProcessingAiRevision != null ? "ai_processing" : "ai_pending";
                var state = row.ProviderStandby ? "standby" : row.ProcessingAiRevision != null ? "processing" : row.AiAttemptCount > 0 ? "retry_wait" : "pending";
                return new PlatformOwnerAdminAttentionItem(
                    kind,
                    row.TenantId,
                    row.CustomerId,
                    row.ConversationId,
                    state,
                    row.AiAttemptCount,
                    row.UpdatedAt,
                    row.NextAiAttemptAt,
                    row.ProviderConversationId,
                    row.ConversationId.ToString("N"));
            });
            var followUpItems = followUpRows.Select(row => new PlatformOwnerAdminAttentionItem(
                "followup_due",
                row.TenantId,
                row.CustomerId,
                row.ConversationId,
                "due",
                null,
                row.DueAt,
                row.DueAt,
                row.Reason,
                row.Id.ToString("N")));
            return conversationItems.Concat(followUpItems)
                .OrderByDescending(item => item.OccurredAt)
                .Take(limit)
                .ToArray();
        }
    }

    public async Task<PlatformOwnerCustomer360?> GetCustomer360Async(
        Guid tenantId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();
        using (tenantFilter.Disable())
        {
            var customer = await db.Customers.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.Id == customerId)
                .Select(item => new PlatformOwnerCustomerProfile(
                    item.Id,
                    tenantId,
                    item.Provider,
                    item.ProviderCustomerId,
                    item.Username,
                    item.DisplayName,
                    item.LifecycleState,
                    item.FirstSeenAt,
                    item.LastInteractionAt,
                    item.NextFollowUpAt,
                    item.UpdatedAt))
                .SingleOrDefaultAsync(cancellationToken);
            if (customer is null) return null;

            var conversations = await db.Conversations.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.CustomerId == customerId)
                .OrderByDescending(item => item.UpdatedAt)
                .Take(25)
                .Select(item => new PlatformOwnerConversationSummary(
                    item.Id,
                    item.ProviderConversationId,
                    item.Ownership,
                    item.Revision,
                    item.LastInboundAt,
                    item.LastOutboundAt,
                    item.PendingAiRevision,
                    item.ProcessingAiRevision,
                    item.AiLeaseUntil,
                    item.NextAiAttemptAt,
                    item.AiAttemptCount,
                    item.ProviderStandby,
                    item.UpdatedAt))
                .ToListAsync(cancellationToken);
            var followUps = await db.FollowUps.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.CustomerId == customerId)
                .OrderBy(item => item.DueAt)
                .Take(25)
                .Select(item => new PlatformOwnerFollowUpSummary(item.Id, item.ConversationId, item.DueAt, item.Reason, item.Status))
                .ToListAsync(cancellationToken);
            var messages = await db.Messages.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.CustomerId == customerId)
                .OrderByDescending(item => item.OccurredAt)
                .Take(25)
                .Select(item => new PlatformOwnerMessageSummary(
                    item.Id,
                    item.ConversationId,
                    item.Direction,
                    item.Actor,
                    item.Text,
                    item.OccurredAt,
                    item.Source,
                    item.CommandIdentity,
                    item.ProviderEventId,
                    item.ProviderMessageId))
                .ToListAsync(cancellationToken);
            var socialRows = await db.SocialActivities.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.CustomerId == customerId)
                .OrderByDescending(item => item.OccurredAt)
                .Take(25)
                .Select(item => new { item.Id, item.Kind, item.DeliveryId, item.ResourceId, item.PlatformPostId, item.ConversationId, item.Text, item.OccurredAt })
                .ToListAsync(cancellationToken);
            var facts = await db.RelationshipFacts.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.CustomerId == customerId && item.Status == "active")
                .OrderByDescending(item => item.EffectiveAt)
                .Take(25)
                .Select(item => new PlatformOwnerRelationshipFactSummary(item.FactKey, item.FactValue, item.Source, item.Confidence, item.Version, item.EffectiveAt))
                .ToListAsync(cancellationToken);
            var social = socialRows.Select(item => new PlatformOwnerSocialActivitySummary(
                item.Id,
                item.Kind.ToString().ToLowerInvariant(),
                item.DeliveryId,
                item.ResourceId,
                item.PlatformPostId,
                item.ConversationId,
                item.Text,
                item.OccurredAt)).ToArray();
            return new(customer, conversations, followUps, messages, social, facts);
        }
    }
}
