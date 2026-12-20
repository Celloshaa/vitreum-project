using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace Vitreum.Social;

public sealed record CapabilityMapCommentView(
    Guid Id,
    string ItemType,
    string ItemId,
    string Body,
    Guid AuthorUserId,
    string AuthorLabel,
    DateTimeOffset CreatedAtUtc);

public sealed class CapabilityMapCommentStore(
    IDbContextProvider<VitreumSocialDbContext> contexts,
    IGuidGenerator guids,
    IDataFilter<IMultiTenant> tenantFilter,
    IUnitOfWorkManager units) : ITransientDependency
{
    public async Task<IReadOnlyList<CapabilityMapCommentView>> ListAsync(
        Guid tenantId,
        string? itemType,
        string? itemId,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(requiresNew: true, isTransactional: false);
        IReadOnlyList<CapabilityMapCommentView> rows;
        using (tenantFilter.Disable())
        {
            var db = await contexts.GetDbContextAsync();
            var query = db.CapabilityMapComments.AsNoTracking().Where(comment => comment.TenantId == tenantId);
            if (itemType is not null)
            {
                query = query.Where(comment => comment.ItemType == itemType && comment.ItemId == itemId);
            }

            rows = await query
                .OrderBy(comment => comment.CreatedAtUtc)
                .ThenBy(comment => comment.Id)
                .Select(comment => new CapabilityMapCommentView(
                    comment.Id,
                    comment.ItemType,
                    comment.ItemId,
                    comment.Body,
                    comment.AuthorUserId,
                    comment.AuthorLabel,
                    comment.CreatedAtUtc))
                .ToListAsync(cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return rows;
    }

    public async Task<CapabilityMapCommentView> AddAsync(
        Guid tenantId,
        string itemType,
        string itemId,
        string body,
        Guid authorUserId,
        string authorLabel,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(requiresNew: true, isTransactional: false);
        CapabilityMapCommentView created;
        using (tenantFilter.Disable())
        {
            var db = await contexts.GetDbContextAsync();
            var comment = new CapabilityMapComment(
                guids.Create(),
                tenantId,
                itemType,
                itemId,
                body,
                authorUserId,
                authorLabel,
                DateTimeOffset.UtcNow);
            db.CapabilityMapComments.Add(comment);
            await db.SaveChangesAsync(cancellationToken);
            created = new CapabilityMapCommentView(
                comment.Id,
                comment.ItemType,
                comment.ItemId,
                comment.Body,
                comment.AuthorUserId,
                comment.AuthorLabel,
                comment.CreatedAtUtc);
        }

        await uow.CompleteAsync(cancellationToken);
        return created;
    }
}
