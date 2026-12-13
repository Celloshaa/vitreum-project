using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

public sealed record RelationshipFactSnapshot(
    string FactKey,
    string FactValue,
    double Confidence,
    string Source,
    int Version,
    DateTimeOffset EffectiveAt);

public sealed class RelationshipMemoryService(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    IDataFilter<IMultiTenant> filter)
{
    public async Task<Guid> RememberFactAsync(
        Guid tenantId,
        Guid customerId,
        string factKey,
        string factValue,
        double confidence,
        string source,
        CancellationToken cancellationToken = default)
    {
        factKey = Required(factKey, nameof(factKey), 256);
        factValue = Required(factValue, nameof(factValue), 8_000);
        source = Required(source, nameof(source), 64);

        if (confidence is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), "Confidence must be between 0 and 1.");
        }

        using var disabled = filter.Disable();
        var db = await contexts.GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;

        var current = await db.RelationshipFacts
            .Where(x => x.TenantId == tenantId &&
                        x.CustomerId == customerId &&
                        x.FactKey == factKey &&
                        x.Status == "active")
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken);

        if (current is not null &&
            string.Equals(current.FactValue, factValue, StringComparison.Ordinal) &&
            Math.Abs(current.Confidence - confidence) < 0.0001)
        {
            return current.Id;
        }

        var version = (current?.Version ?? 0) + 1;
        current?.Supersede(now);

        var fact = new RelationshipFact(
            Guid.NewGuid(),
            tenantId,
            customerId,
            factKey,
            factValue,
            source,
            confidence,
            now,
            version);

        db.RelationshipFacts.Add(fact);
        await db.SaveChangesAsync(cancellationToken);
        return fact.Id;
    }

    public async Task<IReadOnlyList<RelationshipFactSnapshot>> GetActiveFactsAsync(
        Guid tenantId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        using var disabled = filter.Disable();
        var db = await contexts.GetDbContextAsync();

        return await db.RelationshipFacts
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId &&
                        x.CustomerId == customerId &&
                        x.Status == "active")
            .OrderByDescending(x => x.EffectiveAt)
            .Take(48)
            .OrderBy(x => x.FactKey)
            .Select(x => new RelationshipFactSnapshot(
                x.FactKey,
                x.FactValue,
                x.Confidence,
                x.Source,
                x.Version,
                x.EffectiveAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> ScheduleFollowUpAsync(
        Guid tenantId,
        Guid customerId,
        Guid conversationId,
        long conversationRevision,
        DateTimeOffset dueAt,
        string reason,
        CancellationToken cancellationToken = default)
    {
        reason = Required(reason, nameof(reason), 1_024);
        var now = DateTimeOffset.UtcNow;

        if (dueAt < now.AddMinutes(5) || dueAt > now.AddDays(180))
        {
            throw new ArgumentOutOfRangeException(
                nameof(dueAt),
                "Follow-up must be between 5 minutes and 180 days from now.");
        }

        var idempotencyKey =
            $"agent-followup:{conversationId:N}:r{conversationRevision}:{dueAt.UtcTicks}";

        using var disabled = filter.Disable();
        var db = await contexts.GetDbContextAsync();

        var existing = await db.FollowUps
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.TenantId == tenantId &&
                     x.IdempotencyKey == idempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            return existing.Id;
        }

        var customer = await db.Customers.SingleAsync(
            x => x.TenantId == tenantId && x.Id == customerId,
            cancellationToken);

        var followUp = new AdminFollowUp(
            Guid.NewGuid(),
            tenantId,
            customerId,
            conversationId,
            idempotencyKey,
            dueAt,
            reason);

        db.FollowUps.Add(followUp);
        if (customer.NextFollowUpAt is null || dueAt < customer.NextFollowUpAt)
        {
            customer.NextFollowUpAt = dueAt;
        }

        await db.SaveChangesAsync(cancellationToken);
        return followUp.Id;
    }

    private static string Required(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", parameterName);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"Maximum length is {maxLength}.");
        }

        return trimmed;
    }
}
