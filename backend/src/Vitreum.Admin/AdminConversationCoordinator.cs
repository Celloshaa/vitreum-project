using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record AdminSendResult(
    string CommandIdentity,
    string State,
    string? ProviderResourceId,
    long ConversationRevision,
    bool Sent);

public sealed class AdminConversationCoordinator(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICurrentTenant currentTenant,
    AdminAgentRuntime agent,
    AdminInstagramOperations instagram)
{
    public async Task<AdminSendResult> DraftAndSendAsync(
        Guid tenantId,
        Guid conversationId,
        long? expectedRevision = null,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var db = await contexts.GetDbContextAsync();

        var conversation = await db.Conversations.SingleAsync(
            x => x.Id == conversationId && x.TenantId == tenantId,
            cancellationToken);

        var revision = expectedRevision ?? conversation.Revision;

        if (conversation.Revision != revision)
        {
            return new(
                $"admin.ai.reply:{conversationId:N}:r{revision}",
                "stale",
                null,
                revision,
                Sent: false);
        }

        if (conversation.ProviderStandby || !string.Equals(conversation.Ownership, "ai", StringComparison.Ordinal))
        {
            return new(
                $"admin.ai.reply:{conversationId:N}:r{revision}",
                "human_owned",
                null,
                revision,
                Sent: false);
        }
        var commandIdentity = $"admin.ai.reply:{conversation.Id:N}:r{revision}";

        var existing = await db.Messages.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.CommandIdentity == commandIdentity,
            cancellationToken);

        if (existing is not null)
        {
            return new(
                commandIdentity,
                "already_sent",
                existing.ProviderMessageId,
                revision,
                Sent: true);
        }

        var latestInbound = await db.Messages
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId &&
                        x.ConversationId == conversation.Id &&
                        x.ProviderDeletedAt == null &&
                        x.Direction == "inbound")
            .OrderByDescending(x => x.ConversationRevision)
            .ThenByDescending(x => x.OccurredAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestInbound is null || string.IsNullOrWhiteSpace(latestInbound.Text))
        {
            return new(commandIdentity, "no_message", null, revision, Sent: false);
        }

        var draft = await agent.DraftAsync(
            new AdminAgentRequest(
                tenantId,
                conversation.CustomerId,
                conversation.Id,
                conversation.ProviderConversationId,
                revision,
                latestInbound.Text),
            cancellationToken);

        db = await contexts.GetDbContextAsync();
        await db.Entry(conversation).ReloadAsync(cancellationToken);

        if (db.Entry(conversation).State == EntityState.Detached || conversation.ProviderStandby || conversation.Revision != revision ||
            !string.Equals(conversation.Ownership, "ai", StringComparison.Ordinal))
        {
            return new(commandIdentity, "stale", null, revision, Sent: false);
        }

        var providerResult = await instagram.ExecuteAsync(
            tenantId,
            commandIdentity,
            new SendMessage(conversation.ProviderConversationId, draft.Text),
            cancellationToken);

        var sentAt = DateTimeOffset.UtcNow;
        var message = new AdminMessage(
            Guid.NewGuid(),
            tenantId,
            conversation.Id,
            conversation.CustomerId,
            providerResult.ResourceId,
            providerEventId: null,
            commandIdentity,
            revision,
            "outbound",
            "ai",
            draft.Text,
            sentAt,
            "ai");

        db.Messages.Add(message);
        conversation.RecordOutbound(sentAt);
        await db.SaveChangesAsync(cancellationToken);

        return new(
            commandIdentity,
            providerResult.State,
            providerResult.ResourceId,
            revision,
            Sent: true);
    }

    public async Task<AdminSendResult> DirectHumanSendAsync(
        Guid tenantId,
        Guid conversationId,
        string requestId,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 96)
        {
            throw new ArgumentException("A bounded human request id is required.", nameof(requestId));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Human reply text is required.", nameof(text));
        }

        using var tenantScope = currentTenant.Change(tenantId);
        var db = await contexts.GetDbContextAsync();

        var conversation = await db.Conversations.SingleAsync(
            x => x.Id == conversationId && x.TenantId == tenantId,
            cancellationToken);

        conversation.SetOwnership("human");
        var revision = conversation.Revision;
        var commandIdentity = $"admin.human.reply:{conversation.Id:N}:{requestId.Trim()}";

        var existing = await db.Messages.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.CommandIdentity == commandIdentity,
            cancellationToken);

        if (existing is not null)
        {
            return new(
                commandIdentity,
                "already_sent",
                existing.ProviderMessageId,
                revision,
                Sent: true);
        }

        var providerResult = await instagram.ExecuteAsync(
            tenantId,
            commandIdentity,
            new SendMessage(conversation.ProviderConversationId, text),
            cancellationToken);

        var sentAt = DateTimeOffset.UtcNow;
        db.Messages.Add(new AdminMessage(
            Guid.NewGuid(),
            tenantId,
            conversation.Id,
            conversation.CustomerId,
            providerResult.ResourceId,
            providerEventId: null,
            commandIdentity,
            revision,
            "outbound",
            "human",
            text,
            sentAt,
            "direct-human"));

        conversation.RecordOutbound(sentAt);
        await db.SaveChangesAsync(cancellationToken);

        return new(
            commandIdentity,
            providerResult.State,
            providerResult.ResourceId,
            revision,
            Sent: true);
    }

    public async Task SetAiOwnershipAsync(
        Guid tenantId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var db = await contexts.GetDbContextAsync();
        var conversation = await db.Conversations.SingleAsync(
            x => x.Id == conversationId && x.TenantId == tenantId,
            cancellationToken);

        conversation.SetOwnership("ai");
        conversation.ScheduleAi(conversation.Revision, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }
}
