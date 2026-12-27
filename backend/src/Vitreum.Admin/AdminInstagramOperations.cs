using Volo.Abp.MultiTenancy;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed class AdminInstagramOperations(
    ICurrentTenant currentTenant,
    IInstagramOperatingPlane instagram)
{
    public async Task<InstagramWriteResult> PublishAsync(
        Guid tenantId,
        string commandIdentity,
        InstagramPost post,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.PublishAsync(commandIdentity, post, cancellationToken);
    }

    public async Task<InstagramWriteResult> ExecuteAsync(
        Guid tenantId,
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ExecuteAsync(commandIdentity, command, cancellationToken);
    }

    public async Task<InstagramWriteResult> ExecuteBoundAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        string commandIdentity,
        InstagramCommand command,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ExecuteBoundAsync(
            bindingId,
            bindingGeneration,
            commandIdentity,
            command,
            cancellationToken);
    }

    public async Task<InstagramWriteResult> ResolveCommandAsync(
        Guid tenantId,
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ResolveCommandAsync(
            commandIdentity,
            resourceId,
            cancellationToken);
    }

    public async Task<InstagramWriteResult> ResolveBoundCommandAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        string commandIdentity,
        string resourceId,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ResolveBoundCommandAsync(
            bindingId,
            bindingGeneration,
            commandIdentity,
            resourceId,
            cancellationToken);
    }

    public async Task<InstagramProviderResult> ReadAsync(
        Guid tenantId,
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ReadAsync(request, page, cancellationToken);
    }

    public async Task<InstagramProviderResult> ReadBoundAsync(
        Guid tenantId,
        Guid bindingId,
        long bindingGeneration,
        InstagramRead request,
        SocialPageRequest? page = null,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ReadBoundAsync(bindingId, bindingGeneration, request, page, cancellationToken);
    }

    public async Task<SocialPage<InstagramResource>> ListPostsAsync(
        Guid tenantId,
        Posts request,
        SocialPageRequest page,
        CancellationToken cancellationToken = default)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        return await instagram.ListPostsAsync(request, page, cancellationToken);
    }
}
