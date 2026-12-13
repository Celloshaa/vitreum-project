using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

public sealed record CustomerDashboardFollowUp(
    Guid Id,
    Guid CustomerId,
    Guid? ConversationId,
    DateTimeOffset DueAt,
    string Reason,
    bool Overdue);

public sealed record CustomerDashboardActivity(
    string Kind,
    Guid? CustomerId,
    DateTimeOffset OccurredAt,
    string? Text);

public sealed record CustomerAdminDashboardSummary(
    long CustomerCount,
    long ConversationCount,
    long AiOwnedConversationCount,
    long HumanOwnedConversationCount,
    long PendingAiConversationCount,
    long PendingFollowUpCount,
    long DueFollowUpCount,
    IReadOnlyList<CustomerDashboardFollowUp> NextFollowUps,
    IReadOnlyList<CustomerDashboardActivity> RecentActivity);

public sealed class CustomerAdminDashboardReadService(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    IDataFilter<IMultiTenant> tenantFilter)
{
    public async Task<CustomerAdminDashboardSummary> GetAsync(
        Guid tenantId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        using var disabled = tenantFilter.Disable();
        var db = await contexts.GetDbContextAsync();

        var customers = db.Customers.AsNoTracking().Where(item => item.TenantId == tenantId);
        var conversations = db.Conversations.AsNoTracking().Where(item => item.TenantId == tenantId);
        var followUps = db.FollowUps.AsNoTracking().Where(item => item.TenantId == tenantId && item.Status == "pending");

        var customerCount = await customers.LongCountAsync(cancellationToken);
        var conversationCount = await conversations.LongCountAsync(cancellationToken);
        var aiOwned = await conversations.LongCountAsync(item => item.Ownership == "ai", cancellationToken);
        var humanOwned = await conversations.LongCountAsync(item => item.Ownership == "human", cancellationToken);
        var pendingAi = await conversations.LongCountAsync(
            item => item.PendingAiRevision != null || item.ProcessingAiRevision != null,
            cancellationToken);
        var pendingFollowUps = await followUps.LongCountAsync(cancellationToken);
        var dueFollowUps = await followUps.LongCountAsync(item => item.DueAt <= now, cancellationToken);

        var nextFollowUps = await followUps
            .OrderBy(item => item.DueAt)
            .Take(6)
            .Select(item => new CustomerDashboardFollowUp(
                item.Id,
                item.CustomerId,
                item.ConversationId,
                item.DueAt,
                item.Reason,
                item.DueAt <= now))
            .ToListAsync(cancellationToken);

        var messageRows = await db.Messages
            .AsNoTracking()
            .Where(item => item.TenantId == tenantId)
            .OrderByDescending(item => item.OccurredAt)
            .Take(8)
            .Select(item => new { item.CustomerId, item.OccurredAt, item.Text, item.Direction, item.Actor })
            .ToListAsync(cancellationToken);

        var socialRows = await db.SocialActivities
            .AsNoTracking()
            .Where(item => item.TenantId == tenantId)
            .OrderByDescending(item => item.OccurredAt)
            .Take(8)
            .Select(item => new { item.CustomerId, item.OccurredAt, item.Text, item.Kind })
            .ToListAsync(cancellationToken);

        var messageActivity = messageRows.Select(item => new CustomerDashboardActivity(
            item.Direction == "inbound" ? "message_inbound" : $"message_outbound_{item.Actor}",
            item.CustomerId,
            item.OccurredAt,
            item.Text));
        var socialActivity = socialRows.Select(item => new CustomerDashboardActivity(
            $"social_{item.Kind.ToString().ToLowerInvariant()}",
            item.CustomerId,
            item.OccurredAt,
            item.Text));

        var recentActivity = messageActivity
            .Concat(socialActivity)
            .OrderByDescending(item => item.OccurredAt)
            .Take(8)
            .ToArray();

        return new(
            customerCount,
            conversationCount,
            aiOwned,
            humanOwned,
            pendingAi,
            pendingFollowUps,
            dueFollowUps,
            nextFollowUps,
            recentActivity);
    }
}
