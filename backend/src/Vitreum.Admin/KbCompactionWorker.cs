using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Vitreum.Admin;

public sealed record KbCompactionRequest(Guid TenantId, Guid OwnerId, Guid RequestId);

internal sealed class KbCompactionWorker(
    Channel<KbCompactionRequest> queue,
    IServiceScopeFactory scopes,
    ILogger<KbCompactionWorker> logger) : BackgroundService
{
    private static readonly Action<ILogger, double, Exception?> LogCompleted =
        LoggerMessage.Define<double>(LogLevel.Information, new EventId(1, nameof(LogCompleted)),
            "KB background compaction completed in {ElapsedMs} ms.");
    private static readonly Action<ILogger, string, double, Exception?> LogFailed =
        LoggerMessage.Define<string, double>(LogLevel.Warning, new EventId(2, nameof(LogFailed)),
            "KB background compaction failed ({ExceptionType}) after {ElapsedMs} ms.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.Reader.ReadAllAsync(stoppingToken))
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ConversationCore>()
                    .CompactKbHistoryInBackgroundAsync(request, stoppingToken);
                LogCompleted(logger, Stopwatch.GetElapsedTime(started).TotalMilliseconds, null);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Raw conversation records and the published summary remain intact.
                // A later qualifying turn can enqueue again; no background retry loop.
                LogFailed(logger, exception.GetType().Name, Stopwatch.GetElapsedTime(started).TotalMilliseconds, null);
            }
        }
    }
}
