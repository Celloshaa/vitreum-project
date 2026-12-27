using Microsoft.EntityFrameworkCore;
using Volo.Abp.Domain.Entities;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Admin;

internal sealed record InstagramPostObservationSnapshot(
    Guid TenantId,
    Guid OwnerUserId,
    Guid BindingId,
    long BindingGeneration,
    string Platform,
    string PostId,
    string SourceId,
    string? SourceVersion,
    string? Caption,
    string MediaJson,
    DateTimeOffset ObservedAt,
    bool Unavailable,
    string? UnavailableReason,
    DateTimeOffset UpdatedAt);

internal sealed class ConversationPostObservation : Entity<Guid>, IMultiTenant
{
    private ConversationPostObservation()
    {
    }

    internal ConversationPostObservation(
        Guid id,
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string postId,
        string sourceId,
        string? sourceVersion,
        string? caption,
        string mediaJson,
        DateTimeOffset observedAt,
        bool unavailable,
        string? unavailableReason,
        DateTimeOffset updatedAt)
        : base(id)
    {
        TenantId = tenantId;
        OwnerUserId = ownerUserId;
        BindingId = bindingId;
        BindingGeneration = bindingGeneration;
        Platform = platform;
        PostId = postId;
        SourceId = sourceId;
        SourceVersion = sourceVersion;
        Caption = caption;
        MediaJson = mediaJson;
        ObservedAt = observedAt;
        Unavailable = unavailable;
        UnavailableReason = unavailableReason;
        UpdatedAt = updatedAt;
    }

    public Guid? TenantId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid BindingId { get; private set; }
    public long BindingGeneration { get; private set; }
    public string Platform { get; private set; } = string.Empty;
    public string PostId { get; private set; } = string.Empty;
    public string SourceId { get; private set; } = string.Empty;
    public string? SourceVersion { get; private set; }
    public string? Caption { get; private set; }
    public string MediaJson { get; private set; } = "[]";
    public DateTimeOffset ObservedAt { get; private set; }
    public bool Unavailable { get; private set; }
    public string? UnavailableReason { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal void Update(
        string sourceId,
        string? sourceVersion,
        string? caption,
        string mediaJson,
        DateTimeOffset observedAt,
        bool unavailable,
        string? unavailableReason,
        DateTimeOffset updatedAt)
    {
        SourceId = sourceId;
        SourceVersion = sourceVersion;
        Caption = caption;
        MediaJson = mediaJson;
        ObservedAt = observedAt;
        Unavailable = unavailable;
        UnavailableReason = unavailableReason;
        UpdatedAt = updatedAt;
    }

    internal void MarkUnavailable(string reason, DateTimeOffset observedAt)
    {
        Caption = null;
        MediaJson = "[]";
        Unavailable = true;
        UnavailableReason = reason;
        ObservedAt = observedAt;
        UpdatedAt = observedAt;
    }

    internal InstagramPostObservationSnapshot ToSnapshot() => new(
        TenantId!.Value,
        OwnerUserId,
        BindingId,
        BindingGeneration,
        Platform,
        PostId,
        SourceId,
        SourceVersion,
        Caption,
        MediaJson,
        ObservedAt,
        Unavailable,
        UnavailableReason,
        UpdatedAt);
}

internal sealed class InstagramPostObservationStore(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager units)
{
    internal async Task<InstagramPostObservationSnapshot?> GetAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string postId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var row = await db.ConversationPostObservations.AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.TenantId == tenantId &&
                        item.OwnerUserId == ownerUserId &&
                        item.BindingId == bindingId &&
                        item.BindingGeneration == bindingGeneration &&
                        item.Platform == platform &&
                        item.PostId == postId,
                cancellationToken);
        if (uow is not null)
        {
            await uow.CompleteAsync(cancellationToken);
        }

        return row?.ToSnapshot();
    }

    internal async Task SaveAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string postId,
        string sourceId,
        string? sourceVersion,
        string? caption,
        string mediaJson,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var row = await db.ConversationPostObservations.SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    item.BindingId == bindingId &&
                    item.BindingGeneration == bindingGeneration &&
                    item.Platform == platform &&
                    item.PostId == postId,
            cancellationToken);
        if (row is null)
        {
            db.ConversationPostObservations.Add(new ConversationPostObservation(
                Guid.NewGuid(),
                tenantId,
                ownerUserId,
                bindingId,
                bindingGeneration,
                platform,
                postId,
                sourceId,
                sourceVersion,
                caption,
                mediaJson,
                observedAt,
                unavailable: false,
                unavailableReason: null,
                updatedAt: observedAt));
        }
        else
        {
            row.Update(
                sourceId,
                sourceVersion,
                caption,
                mediaJson,
                observedAt,
                unavailable: false,
                unavailableReason: null,
                updatedAt: observedAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    internal async Task InvalidateAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string postId,
        bool unavailable,
        string reason,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var row = await db.ConversationPostObservations.SingleOrDefaultAsync(
            item => item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    item.BindingId == bindingId &&
                    item.BindingGeneration == bindingGeneration &&
                    item.Platform == platform &&
                    item.PostId == postId,
            cancellationToken);
        if (row is not null)
        {
            if (unavailable)
            {
                row.MarkUnavailable(reason, observedAt);
            }
            else
            {
                db.ConversationPostObservations.Remove(row);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        else if (unavailable)
        {
            db.ConversationPostObservations.Add(new ConversationPostObservation(
                Guid.NewGuid(),
                tenantId,
                ownerUserId,
                bindingId,
                bindingGeneration,
                platform,
                postId,
                postId,
                null,
                null,
                "[]",
                observedAt,
                unavailable: true,
                unavailableReason: reason,
                updatedAt: observedAt));
            await db.SaveChangesAsync(cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
    }

    internal async Task RemoveAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        long bindingGeneration,
        string platform,
        string postId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions { IsTransactional = true },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        await db.ConversationPostObservations
            .Where(item => item.TenantId == tenantId &&
                           item.OwnerUserId == ownerUserId &&
                           item.BindingId == bindingId &&
                           item.BindingGeneration == bindingGeneration &&
                           item.Platform == platform &&
                           item.PostId == postId)
            .ExecuteDeleteAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }
}
