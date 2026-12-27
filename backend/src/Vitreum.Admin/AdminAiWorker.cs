using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Volo.Abp.Data;
using Volo.Abp.Uow;

namespace Vitreum.Admin;

internal sealed class AdminAiWorker(
    IServiceScopeFactory scopes,
    ILogger<AdminAiWorker> logger) : BackgroundService
{
    private const string Channel = "vitreum_conversation_work";

    private static readonly Action<ILogger, Exception?> LogWorkerLoopFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, nameof(LogWorkerLoopFailed)),
            "Admin AI worker loop failed.");

    private static readonly Action<ILogger, Guid, Exception?> LogWorkFailed =
        LoggerMessage.Define<Guid>(
            LogLevel.Warning,
            new EventId(2, nameof(LogWorkFailed)),
            "Admin AI work failed for conversation {ConversationId}.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IConnectionStringResolver>();
        await using var listener = new NpgsqlConnection(await resolver.ResolveAsync());
        await listener.OpenAsync(stoppingToken);
        await using (var subscribe = new NpgsqlCommand("LISTEN " + Channel, listener))
        {
            await subscribe.ExecuteNonQueryAsync(stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var claim = await TryClaimAsync(stoppingToken);
                if (claim is null)
                {
                    await listener.WaitAsync(stoppingToken);
                    continue;
                }

                var completed = await ProcessAsync(claim, stoppingToken);
                if (!completed)
                {
                    await listener.WaitAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogWorkerLoopFailed(logger, exception);
                await listener.WaitAsync(stoppingToken);
            }
        }
    }

    internal async Task<AdminAiClaim?> TryClaimAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ConversationStore>();
        return await store.TryClaimWorkAsync(cancellationToken);
    }

    internal async Task<bool> ProcessAsync(
        AdminAiClaim claim,
        CancellationToken cancellationToken)
    {
        var completed = false;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            using var unitOfWork = scope.ServiceProvider
                .GetRequiredService<IUnitOfWorkManager>()
                .Begin(requiresNew: true, isTransactional: false);
            var coordinator = scope.ServiceProvider.GetRequiredService<AdminConversationCoordinator>();

            var result = await coordinator.DraftAndSendAsync(
                claim.TenantId,
                claim.ConversationId,
                claim.Revision,
                claim.SourceTurnId,
                cancellationToken);
            await unitOfWork.CompleteAsync(cancellationToken);

            completed = result.Sent || result.State is
                "sent" or
                "already_sent" or
                "no_reply" or
                "skipped" or
                "no_message" or
                "identity_unresolved" or
                "unsupported_channel";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogWorkFailed(logger, claim.ConversationId, exception);
        }

        await CompleteAsync(claim, completed, CancellationToken.None);
        return completed;
    }

    private async Task CompleteAsync(
        AdminAiClaim claim,
        bool completed,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ConversationStore>();
        await store.CompleteWorkAsync(claim, completed, cancellationToken);
    }
}
