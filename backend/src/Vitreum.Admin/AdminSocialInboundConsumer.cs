using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class AdminSocialInboundConsumer(
    ICancellationTokenProvider cancellationTokens,
    IAccountBindingReader bindings,
    ConversationStore conversations,
    AdminInstagramOperations instagram,
    ILogger<AdminSocialInboundConsumer> logger,
    IServiceScopeFactory? scopeFactory = null)
    : IDistributedEventHandler<SocialMessageReceivedEto>,
      IDistributedEventHandler<SocialMessageLifecycleEto>,
      ISocialReadReceiptApplier,
      ITransientDependency
{
    private static readonly Action<ILogger, Guid, string, Exception?> LogMarkReadFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogMarkReadFailed)),
            "Instagram ingress mark-read failed for binding {BindingId} with code {FailureCode}.");

    public Task HandleEventAsync(SocialMessageReceivedEto item) =>
        HandleMessageReceivedAsync(item, cancellationTokens.Token);

    public Task HandleEventAsync(SocialMessageLifecycleEto item) =>
        HandleMessageLifecycleAsync(item, cancellationTokens.Token);

    private async Task HandleMessageReceivedAsync(
        SocialMessageReceivedEto item,
        CancellationToken cancellationToken)
    {
        if (item.TenantId == Guid.Empty ||
            item.AccountBindingId is not Guid bindingId ||
            bindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(item.SenderId))
        {
            return;
        }

        var binding = await bindings.GetByBindingAsync(item.TenantId, bindingId, cancellationToken);
        if (binding is null ||
            !binding.Connected)
        {
            return;
        }

        var outgoing = item.Outgoing;
        var counterpartyId = string.IsNullOrWhiteSpace(item.CounterpartyId)
            ? outgoing ? null : item.SenderId.Trim()
            : item.CounterpartyId.Trim();
        if (string.IsNullOrWhiteSpace(counterpartyId) ||
            !outgoing && !string.Equals(counterpartyId, item.SenderId.Trim(), StringComparison.Ordinal))
        {
            return;
        }

        if (item.Actionable &&
            !item.Historical &&
            !outgoing &&
            !string.IsNullOrWhiteSpace(item.ConversationId))
        {
            StartMarkRead(binding, item);
        }

        var namespaceId = CounterpartyNamespace(binding);
        await conversations.AppendNativeMessageAsync(
            new ConversationAppendRequest(
                item.TenantId,
                binding.OwnerUserId,
                binding.Id,
                binding.AuthorizationGeneration,
                binding.Platform,
                namespaceId,
                counterpartyId,
                ConversationInteractionTypes.Dm,
                Guid.NewGuid(),
                string.IsNullOrWhiteSpace(item.ProviderMessageId)
                    ? $"provider-event:{item.ProviderEventId}"
                    : $"provider-message:{item.ProviderMessageId}",
                outgoing ? ConversationActors.Page : ConversationActors.Customer,
                namespaceId,
                item.SenderId.Trim(),
                item.Text ?? string.Empty,
                item.Transcript,
                item.ObservedAt,
                DateTimeOffset.UtcNow,
                item.ConversationId,
                string.IsNullOrWhiteSpace(item.ProviderMessageId) ? null : item.ProviderMessageId.Trim(),
                PostId: null,
                ParentProviderMessageId: string.IsNullOrWhiteSpace(item.QuotedMessageId)
                    ? null
                    : item.QuotedMessageId.Trim(),
                ReplyToMessageId: null,
                ContentState: ConversationContentStates.Observed,
                Visibility: ConversationVisibilities.Visible,
                SourceUpdatedAt: null,
                ResultReferences: null,
                Media: null,
                ScheduleWork: item.Actionable && !item.Historical && !outgoing,
                CompareMedia: false),
            cancellationToken);
    }

    public async Task<bool> TryApplyAsync(
        SocialReadReceiptMatch receipt,
        CancellationToken cancellationToken = default)
    {
        var binding = await bindings.GetByBindingAsync(
            receipt.TenantId,
            receipt.AccountBindingId,
            cancellationToken);
        if (binding is null ||
            !binding.Connected ||
            binding.ProviderApiKeyId != receipt.ApiKeyId)
        {
            return false;
        }

        return await conversations.RecordProviderReadAsync(
            receipt.TenantId,
            binding.Id,
            binding.AuthorizationGeneration,
            receipt.ConversationId,
            receipt.PlatformMessageId,
            receipt.StatusAt,
            cancellationToken);
    }

    private void StartMarkRead(
        VitreumAccountBinding binding,
        SocialMessageReceivedEto item)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                if (scopeFactory is not null)
                {
                    using var scope = scopeFactory.CreateScope();
                    var operations = scope.ServiceProvider.GetRequiredService<AdminInstagramOperations>();
                    await TryMarkReadAsync(operations, binding, item, CancellationToken.None);
                }
                else
                {
                    await TryMarkReadAsync(instagram, binding, item, CancellationToken.None);
                }
            }
            catch (Exception exception)
            {
                LogMarkReadFailed(logger, binding.Id, exception.GetType().Name, exception);
            }
        });
    }

    private async Task TryMarkReadAsync(
        AdminInstagramOperations operations,
        VitreumAccountBinding binding,
        SocialMessageReceivedEto item,
        CancellationToken cancellationToken)
    {
        var identity = $"admin.ingress.mark-read:{binding.Id:N}:{item.ProviderMessageId ?? item.ProviderEventId}";
        try
        {
            await operations.ExecuteBoundAsync(
                binding.TenantId,
                binding.Id,
                binding.AuthorizationGeneration,
                identity,
                new MarkRead(item.ConversationId!),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SocialProviderException exception)
        {
            LogMarkReadFailed(logger, binding.Id, exception.Code, null);
        }
        catch (Exception exception)
        {
            LogMarkReadFailed(logger, binding.Id, exception.GetType().Name, exception);
        }
    }

    private async Task HandleMessageLifecycleAsync(
        SocialMessageLifecycleEto item,
        CancellationToken cancellationToken)
    {
        if (item.Change == SocialMessageChange.Sent)
        {
            return;
        }

        var tenantId = item.Context.TenantId;
        var bindingId = item.Context.AccountBindingId;
        if (tenantId == Guid.Empty ||
            bindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(item.PlatformMessageId))
        {
            return;
        }

        var binding = await bindings.GetByBindingAsync(tenantId, bindingId, cancellationToken);
        if (binding is null)
        {
            return;
        }

        if (item.Change == SocialMessageChange.Read)
        {
            await conversations.RecordProviderReadAsync(
                tenantId,
                bindingId,
                binding.AuthorizationGeneration,
                item.ConversationId,
                item.PlatformMessageId,
                item.ChangedAt,
                cancellationToken);
            return;
        }

        var existing = await conversations.FindProviderMessageAsync(
            tenantId,
            bindingId,
            binding.AuthorizationGeneration,
            item.ConversationId,
            item.PlatformMessageId,
            cancellationToken);
        if (existing is null)
        {
            return;
        }

        var root = existing.Conversation;
        var projection = existing.Projection;
        var deleted = item.Change == SocialMessageChange.Deleted;
        var sourceWasDeleted = projection.ContentState == ConversationContentStates.Deleted;
        var sourceUpdatedAt = projection.SourceUpdatedAt ?? DateTimeOffset.MinValue;
        await conversations.AppendNativeMessageAsync(
            new ConversationAppendRequest(
                tenantId,
                root.OwnerUserId,
                root.BindingId!.Value,
                root.BindingGeneration!.Value,
                root.Platform,
                root.CounterpartyNamespace,
                root.CounterpartyNativeId,
                root.InteractionType,
                Guid.NewGuid(),
                $"lifecycle:{item.Context.DeliveryId}:{item.Change}:{item.ChangedAt.ToUniversalTime():O}",
                projection.Actor,
                projection.AuthorIdentityNamespace,
                projection.AuthorNativeId,
                deleted ? string.Empty : item.EditedText ?? projection.Text,
                projection.Transcript,
                projection.OccurredAt,
                DateTimeOffset.UtcNow,
                projection.ProviderThreadId,
                projection.ProviderMessageId,
                projection.PostId,
                projection.ParentProviderMessageId,
                projection.ReplyToMessageId,
                ContentState: deleted
                    ? ConversationContentStates.Deleted
                    : ConversationContentStates.Edited,
                Visibility: projection.Visibility,
                SourceUpdatedAt: item.ChangedAt,
                ResultReferences: null,
                Media: null,
                ScheduleWork: false,
                CompareMedia: false),
            cancellationToken);

        if (!sourceWasDeleted &&
            !(item.Change == SocialMessageChange.Edited && item.ChangedAt < sourceUpdatedAt))
        {
            await conversations.CancelUnfinishedWorkForSourceAsync(
                tenantId,
                root.Id,
                projection.Id,
                cancellationToken);
        }
    }

    internal static string CounterpartyNamespace(VitreumAccountBinding binding) =>
        $"{binding.Platform}:{binding.ProviderAccountId}";
}
