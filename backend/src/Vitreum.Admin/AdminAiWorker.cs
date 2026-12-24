using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.Uow;

namespace Vitreum.Admin;

internal sealed record AdminAiClaim(
    Guid TenantId,
    Guid ConversationId,
    long Revision,
    int Attempt);

internal sealed class AdminAiWorker(
    IServiceScopeFactory scopes,
    ILogger<AdminAiWorker> logger) : BackgroundService
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan EmptyQueueDelay = TimeSpan.FromMilliseconds(250);
    private static readonly Action<ILogger, Exception?> LogWorkerLoopFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, nameof(LogWorkerLoopFailed)),
            "Admin AI worker loop failed.");
    private static readonly Action<ILogger, long, Guid, Exception?> LogRevisionFailed =
        LoggerMessage.Define<long, Guid>(
            LogLevel.Warning,
            new EventId(2, nameof(LogRevisionFailed)),
            "Admin AI revision {Revision} failed for conversation {ConversationId}; retrying the same route.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var claim = await TryClaimAsync(stoppingToken);
                if (claim is null)
                {
                    await Task.Delay(EmptyQueueDelay, stoppingToken);
                    continue;
                }

                await ProcessAsync(claim, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogWorkerLoopFailed(logger, exception);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    internal async Task<AdminAiClaim?> TryClaimAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;

        var rows = await db.Conversations
            .FromSqlInterpolated($"""
                SELECT *
                FROM "VitreumAdminConversations"
                WHERE "PendingAiRevision" IS NOT NULL
                  AND "Ownership" = 'ai'
                  AND NOT "ProviderStandby"
                  AND "AutomationBlockedAt" IS NULL
                  AND ("NextAiAttemptAt" IS NULL OR "NextAiAttemptAt" <= {now})
                  AND ("AiLeaseUntil" IS NULL OR "AiLeaseUntil" <= {now})
                ORDER BY COALESCE("NextAiAttemptAt", "UpdatedAt"), "UpdatedAt"
                FOR UPDATE SKIP LOCKED
                LIMIT 1
                """)
            .IgnoreQueryFilters()
            .AsTracking()
            .ToListAsync(cancellationToken);

        var conversation = rows.SingleOrDefault();
        if (conversation is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var tenantId = conversation.TenantId
            ?? throw new InvalidOperationException("Admin conversation tenant is required.");

        var revision = conversation.ClaimPendingAi(now, LeaseDuration);
        var attempt = conversation.AiAttemptCount;

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new(tenantId, conversation.Id, revision, attempt);
    }

    internal async Task ProcessAsync(
        AdminAiClaim claim,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            using var unitOfWork = scope.ServiceProvider
                .GetRequiredService<IUnitOfWorkManager>()
                .Begin(requiresNew: true, isTransactional: false);
            var coordinator = scope.ServiceProvider.GetRequiredService<AdminConversationCoordinator>();

            _ = await coordinator.DraftAndSendAsync(
                claim.TenantId,
                claim.ConversationId,
                claim.Revision,
                cancellationToken);
            await unitOfWork.CompleteAsync(cancellationToken);

            await CompleteClaimAsync(claim, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogRevisionFailed(
                logger,
                claim.Revision,
                claim.ConversationId,
                exception);

            await RetryClaimAsync(claim, cancellationToken);
        }
    }

    private async Task CompleteClaimAsync(
        AdminAiClaim claim,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();

        var conversation = await db.Conversations
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(
                x => x.Id == claim.ConversationId &&
                     x.TenantId == claim.TenantId,
                cancellationToken);

        if (conversation is null)
        {
            return;
        }

        conversation.CompleteAi(claim.Revision, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RetryClaimAsync(
        AdminAiClaim claim,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();

        var conversation = await db.Conversations
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(
                x => x.Id == claim.ConversationId &&
                     x.TenantId == claim.TenantId,
                cancellationToken);

        if (conversation is null)
        {
            return;
        }

        var exponent = Math.Min(claim.Attempt, 8);
        var delaySeconds = Math.Min(300, 1 << exponent);
        conversation.RetryAi(
            claim.Revision,
            DateTimeOffset.UtcNow,
            TimeSpan.FromSeconds(delaySeconds));

        await db.SaveChangesAsync(cancellationToken);
    }
}
