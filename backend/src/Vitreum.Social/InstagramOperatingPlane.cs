using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
namespace Vitreum.Social;
internal sealed class InstagramOperatingPlane(IDbContextProvider<VitreumSocialDbContext> contexts, ICurrentTenant tenant,
    IInstagramProviderOperatingPort provider, SocialCommandExecutor commands, IUnitOfWorkManager units) : IInstagramOperatingPlane
{
    private Guid TenantId => tenant.Id ?? throw new InvalidOperationException("Tenant required.");
    private async Task<InstagramAccountBinding> AccountAsync(CancellationToken ct)
    {
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var tenantId = TenantId;
        var binding = await db.InstagramAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Connected, ct);
        await uow.CompleteAsync(ct);
        return binding ?? throw new SocialProviderException("instagram_connection_required");
    }
    public async Task<InstagramProviderResult> ReadAsync(InstagramRead request, SocialPageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= new(); page.Validate(); var account = await AccountAsync(cancellationToken);
        if (request is ExternalPostsSyncStatus sync)
            await RequireBoundJobAsync(account, sync.JobId, [nameof(SyncExternalPosts), nameof(CreatePostWindow)], "instagram_external_sync_not_found", cancellationToken);
        if (request is PublishingQueueJob queueJob)
            await RequireBoundJobAsync(account, queueJob.JobId,
                [nameof(DeletePublishingQueueCommand), nameof(DeleteAllPublishingQueues), nameof(RescheduleQueuedPosts)],
                "instagram_queue_job_not_found", cancellationToken);
        if (request is MentionsSyncStatus mentions)
            await RequireBoundJobAsync(account, mentions.JobId, [nameof(SyncMentions)], "instagram_mention_sync_not_found", cancellationToken);
        if (request is MediaPreparationStatus media)
            await RequireBoundJobAsync(account, media.JobId, [nameof(PrepareMedia)], "instagram_media_preparation_not_found", cancellationToken);
        if (request is MediaUploadLink link)
            await RequireBoundJobAsync(account, link.UploadLinkId, [nameof(CreateMediaUploadLink)], "instagram_media_upload_not_found", cancellationToken);
        if (request is AutomationJob automationJob)
            await RequireBoundJobAsync(account, automationJob.JobId, [nameof(EnrollAutomationContacts), nameof(ActivateCommentAutomation)],
                "instagram_automation_job_not_found", cancellationToken);
        if (request is Job job)
        {
            if (job.JobId.StartsWith("job_post_", StringComparison.Ordinal) && job.JobId.Length > 9)
            {
                // Publish jobs follow their post; a fresh provider ownership check also supports jobs created outside this worker.
                using var postScope = SocialProviderCallContext.Enter(TenantId);
                provider.Read(account.ProviderAccountId, account.ProviderProfileId, new Post(job.JobId[9..]), new());
            }
            else
                await RequireBoundJobAsync(account, job.JobId,
                    [nameof(SyncExternalPosts), nameof(CreatePostWindow), nameof(DeletePublishingQueueCommand),
                     nameof(DeleteAllPublishingQueues), nameof(RescheduleQueuedPosts), nameof(SyncMentions),
                     nameof(PrepareMedia), nameof(EnrollAutomationContacts), nameof(ActivateCommentAutomation)],
                    "instagram_job_not_found", cancellationToken);
        }
        if (request is WebhookSubscription subscription)
            request = subscription with { ExpectedPlatformUserId = account.PlatformUserId };
        using var scope = SocialProviderCallContext.Enter(TenantId);
        return provider.Read(account.ProviderAccountId, account.ProviderProfileId, request, page);
    }

    private async Task RequireBoundJobAsync(InstagramAccountBinding account, string jobId, string[] operations, string errorCode,
        CancellationToken cancellationToken)
    {
        using var uow = units.Begin(isTransactional: false);
        var db = await contexts.GetDbContextAsync();
        var owned = await db.OutboundCommands.AnyAsync(command => command.TenantId == account.TenantId &&
            command.ProviderAccountId == account.ProviderAccountId && operations.Contains(command.Operation) &&
            (command.Operation == nameof(CreatePostWindow) ? command.State == "awaiting_post_sync" : command.State == "succeeded") &&
            command.ResourceId == jobId, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        if (!owned)
            throw new SocialProviderException(errorCode);
    }
    public async Task<InstagramWriteResult> ExecuteAsync(string commandIdentity, InstagramCommand command, CancellationToken cancellationToken = default)
    {
        var account = await AccountAsync(cancellationToken);
        if (command is CompleteUpload upload)
            await RequireBoundJobAsync(account, upload.UploadId, [nameof(BeginUpload)], "instagram_media_upload_not_found", cancellationToken);
        if (command is RepairWebhookSubscription repair)
            command = repair with { ExpectedPlatformUserId = account.PlatformUserId };
        using var scope = SocialProviderCallContext.Enter(TenantId);
        return await commands.ExecuteAsync(TenantId, commandIdentity, account.ProviderAccountId, command,
            key => provider.Execute(account.ProviderAccountId, account.ProviderProfileId, command, key), cancellationToken);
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
        var account = await AccountAsync(cancellationToken);
        using var scope = SocialProviderCallContext.Enter(TenantId);
        return await commands.ResolveAsync(TenantId, commandIdentity, resourceId,
            () => provider.Read(account.ProviderAccountId, account.ProviderProfileId, new Post(resourceId), new()), cancellationToken);
    }
}
