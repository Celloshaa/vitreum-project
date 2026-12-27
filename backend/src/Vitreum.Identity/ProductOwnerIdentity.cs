using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;

namespace Vitreum.Identity;

public interface IProductOwnerIdentity
{
    Task<Guid?> ResolveProductOwnerUserIdAsync(CancellationToken cancellationToken = default);

    Task<bool> IsProductOwnerAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default);
}

internal sealed class ProductOwnerIdentity(
    IConfiguration configuration,
    IDbContextProvider<VitreumIdentityDbContext> dbContextProvider) : IProductOwnerIdentity, ITransientDependency
{
    public async Task<Guid?> ResolveProductOwnerUserIdAsync(CancellationToken cancellationToken = default)
    {
        var configuredId = configuration["Identity:ProductOwnerUserId"]
            ?? configuration["VITREUM_PRODUCT_OWNER_USER_ID"];
        if (Guid.TryParse(configuredId, out var productOwnerUserId) && productOwnerUserId != Guid.Empty)
        {
            return productOwnerUserId;
        }

        var subject = configuration["Identity:ProductOwnerSubject"]
            ?? configuration["VITREUM_PRODUCT_OWNER_SUBJECT"];
        if (string.IsNullOrWhiteSpace(subject))
        {
            return null;
        }

        var provider = (configuration["Identity:ProductOwnerProvider"] ?? "google").Trim().ToLowerInvariant();
        var db = await dbContextProvider.GetDbContextAsync();
        var userId = await db.ExternalIdentities
            .AsNoTracking()
            .Where(identity => identity.Provider == provider && identity.Subject == subject.Trim())
            .Select(identity => (Guid?)identity.UserId)
            .FirstOrDefaultAsync(cancellationToken);
        return userId;
    }

    public async Task<bool> IsProductOwnerAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var productOwnerUserId = await ResolveProductOwnerUserIdAsync(cancellationToken);
        return productOwnerUserId is Guid ownerUserId && ownerUserId == principal.UserId;
    }
}
