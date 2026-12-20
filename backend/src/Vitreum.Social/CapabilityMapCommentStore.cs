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

public class CapabilityMapCommentStore(
    IDbContextProvider<VitreumSocialDbContext> contexts,
    IGuidGenerator guids,
    IDataFilter<IMultiTenant> tenantFilter) : ITransientDependency
{
    [UnitOfWork]
    public virtual async Task<IReadOnlyList<CapabilityMapCommentView>> ListAsync(
        Guid tenantId,
        string? itemType,
        string? itemId,
        CancellationToken cancellationToken)
    {
        using (tenantFilter.Disable())
        {
            var db = await contexts.GetDbContextAsync();
            var query = db.CapabilityMapComments.AsNoTracking().Where(comment => comment.TenantId == tenantId);
            if (itemType is not null)
            {
                query = query.Where(comment => comment.ItemType == itemType && comment.ItemId == itemId);
            }

            return await query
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
    }

    [UnitOfWork]
    public virtual async Task<CapabilityMapCommentView> AddAsync(
        Guid tenantId,
        string itemType,
        string itemId,
        string body,
        Guid authorUserId,
        string authorLabel,
        CancellationToken cancellationToken)
    {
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
            return new CapabilityMapCommentView(
                comment.Id,
                comment.ItemType,
                comment.ItemId,
                comment.Body,
                comment.AuthorUserId,
                comment.AuthorLabel,
                comment.CreatedAtUtc);
        }
    }
}
