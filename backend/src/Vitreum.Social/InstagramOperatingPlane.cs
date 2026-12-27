using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
namespace Vitreum.Social;
internal sealed class InstagramOperatingPlane(IDbContextProvider<VitreumSocialDbContext> contexts, ICurrentTenant tenant,
    IInstagramProviderOperatingPort provider, SocialCommandExecutor commands, IUnitOfWorkManager units) : IInstagramOperatingPlane
{
    private Guid TenantId => tenant.Id ?? throw new InvalidOperationException("Tenant required.");
    private async Task<(AccountBinding Account, Guid ApiKeyId)> AccountAsync(Guid? bindingId, long? bindingGeneration, CancellationToken ct)
    {
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var tenantId = TenantId;
        AccountBinding? binding;
        if (bindingId is Guid exactBindingId)
        {
            binding = await db.AccountBindings.AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == exactBindingId, ct);
            if (binding is null || !binding.Connected)
                throw new SocialProviderException("instagram_connection_required");
            if (bindingGeneration is not long expectedGeneration ||
                binding.AuthorizationGeneration != expectedGeneration)
                throw new SocialProviderException("instagram_binding_stale");
        }
        else
        {
            binding = await db.AccountBindings
                .AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.Connected)
                .OrderByDescending(x => x.AuthorizationGeneration)
                .FirstOrDefaultAsync(ct);
        }

        var apiKeyId = binding?.UserProviderConnectionId is Guid connectionId
            ? await db.UserProviderConnections
                .Where(connection => connection.Id == connectionId)
                .Select(connection => (Guid?)connection.ApiKeyId)
                .FirstOrDefaultAsync(ct)
            : null;
        await uow.CompleteAsync(ct);
        return binding is not null && apiKeyId is Guid keyId
            ? (binding, keyId)
            : throw new SocialProviderException("instagram_connection_required");
    }
    public async Task<InstagramProviderResult> ReadAsync(InstagramRead request, SocialPageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= new(); page.Validate(); var (account, apiKeyId) = await AccountAsync(null, null, cancellationToken);
        return await ReadForAccountAsync(account, apiKeyId, request, page, cancellationToken);
    }

    public async Task<InstagramProviderResult> ReadBoundAsync(Guid bindingId, long bindingGeneration, InstagramRead request,
        SocialPageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= new(); page.Validate(); var (account, apiKeyId) = await AccountAsync(bindingId, bindingGeneration, cancellationToken);
        return await ReadForAccountAsync(account, apiKeyId, request, page, cancellationToken);
    }

    private async Task<InstagramProviderResult> ReadForAccountAsync(AccountBinding account, Guid apiKeyId, InstagramRead request,
        SocialPageRequest page, CancellationToken cancellationToken)
    {
        if (request is ExternalPostsSyncStatus sync)
            await RequireBoundJobAsync(account, sync.JobId, [nameof(SyncExternalPosts), nameof(CreatePostWindow)], "instagram_external_sync_not_found", cancellationToken);
        if (request is MentionsSyncStatus mentions)
            await RequireBoundJobAsync(account, mentions.JobId, [nameof(SyncMentions)], "instagram_mention_sync_not_found", cancellationToken);
        if (request is MediaPreparationStatus media)
            await RequireBoundJobAsync(account, media.JobId, [nameof(PrepareMedia)], "instagram_media_preparation_not_found", cancellationToken);
        if (request is MediaUploadLink link)
            await RequireBoundJobAsync(account, link.UploadLinkId, [nameof(CreateMediaUploadLink)], "instagram_media_upload_not_found", cancellationToken);
        if (request is Job job)
        {
            if (job.JobId.StartsWith("job_post_", StringComparison.Ordinal) && job.JobId.Length > 9)
            {
                // Publish jobs follow their post; a fresh provider ownership check also supports jobs created outside this worker.
                using var postScope = SocialProviderCallContext.Enter(TenantId, apiKeyId);
                provider.Read(account.ProviderAccountId, account.ProviderProfileId, new Post(job.JobId[9..]), new());
            }
            else
                await RequireBoundJobAsync(account, job.JobId,
                    [nameof(SyncExternalPosts), nameof(CreatePostWindow), nameof(SyncMentions), nameof(PrepareMedia)],
                    "instagram_job_not_found", cancellationToken);
        }
        if (request is WebhookSubscription subscription)
            request = subscription with { ExpectedPlatformUserId = account.PlatformUserId };
        using var scope = SocialProviderCallContext.Enter(TenantId, apiKeyId);
        return provider.Read(account.ProviderAccountId, account.ProviderProfileId, request, page);
    }

    private async Task RequireBoundJobAsync(AccountBinding account, string jobId, string[] operations, string errorCode,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var owned = await db.OutboundCommands.AnyAsync(command => command.TenantId == account.TenantId &&
            command.ProviderAccountId == account.ProviderAccountId && operations.Contains(command.Operation) &&
            (command.BindingId == null || command.BindingId == account.Id) &&
            (command.BindingGeneration == null || command.BindingGeneration == account.AuthorizationGeneration) &&
            (command.Operation == nameof(CreatePostWindow) ? command.State == "awaiting_post_sync" : command.State == "succeeded") &&
            command.ResourceId == jobId, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        if (!owned)
            throw new SocialProviderException(errorCode);
    }
    public async Task<InstagramWriteResult> ExecuteAsync(string commandIdentity, InstagramCommand command, CancellationToken cancellationToken = default)
    {
        var (account, apiKeyId) = await AccountAsync(null, null, cancellationToken);
        return await ExecuteForAccountAsync(account, apiKeyId, commandIdentity, command, cancellationToken);
    }

    public async Task<InstagramWriteResult> ExecuteBoundAsync(Guid bindingId, long bindingGeneration, string commandIdentity,
        InstagramCommand command, CancellationToken cancellationToken = default)
    {
        var (account, apiKeyId) = await AccountAsync(bindingId, bindingGeneration, cancellationToken);
        return await ExecuteForAccountAsync(account, apiKeyId, commandIdentity, command, cancellationToken);
    }

    private async Task<InstagramWriteResult> ExecuteForAccountAsync(AccountBinding account, Guid apiKeyId, string commandIdentity,
        InstagramCommand command, CancellationToken cancellationToken)
    {
        if (command is CompleteUpload upload)
            await RequireBoundJobAsync(account, upload.UploadId, [nameof(BeginUpload)], "instagram_media_upload_not_found", cancellationToken);
        if (command is RepairWebhookSubscription repair)
            command = repair with { ExpectedPlatformUserId = account.PlatformUserId };
        using var scope = SocialProviderCallContext.Enter(TenantId, apiKeyId);
        return await commands.ExecuteAsync(TenantId, account.Id, account.AuthorizationGeneration, commandIdentity, account.ProviderAccountId, command,
            key => provider.Execute(account.ProviderAccountId, account.ProviderProfileId, command, key), cancellationToken,
            (request, page) => provider.Read(account.ProviderAccountId, account.ProviderProfileId, request, page));
    }
    public Task<InstagramWriteResult> PublishAsync(string commandIdentity, InstagramPost post, CancellationToken cancellationToken = default) =>
        ExecuteAsync(commandIdentity, new CreatePost(post), cancellationToken);
    public async Task<SocialPage<InstagramResource>> ListPostsAsync(Posts request, SocialPageRequest page, CancellationToken cancellationToken = default)
    {
        var result = await ReadAsync(request, page, cancellationToken);
        var response = result.RequirePayload<InstagramProviderListPostsResponse>();
        return new(
            response.Data
                .Select(post => new InstagramResource(post.Id, post.Status, post.Content, null))
                .ToArray(),
            response.Pagination.NextCursor);
    }
    public async Task<InstagramWriteResult> ResolveCommandAsync(string commandIdentity, string resourceId, CancellationToken cancellationToken = default)
    {
        var (account, apiKeyId) = await AccountAsync(null, null, cancellationToken);
        return await ResolveForAccountAsync(account, apiKeyId, commandIdentity, resourceId, cancellationToken);
    }

    public async Task<InstagramWriteResult> ResolveBoundCommandAsync(Guid bindingId, long bindingGeneration,
        string commandIdentity, string resourceId, CancellationToken cancellationToken = default)
    {
        var (account, apiKeyId) = await AccountAsync(bindingId, bindingGeneration, cancellationToken);
        return await ResolveForAccountAsync(account, apiKeyId, commandIdentity, resourceId, cancellationToken);
    }

    private async Task<InstagramWriteResult> ResolveForAccountAsync(AccountBinding account, Guid apiKeyId,
        string commandIdentity, string resourceId, CancellationToken cancellationToken)
    {
        using var scope = SocialProviderCallContext.Enter(TenantId, apiKeyId);
        return await commands.ResolveAsync(TenantId, commandIdentity, resourceId,
            (request, page) => provider.Read(account.ProviderAccountId, account.ProviderProfileId, request, page),
            cancellationToken, account.Id, account.AuthorizationGeneration);
    }
}
