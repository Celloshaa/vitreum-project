using System.Globalization;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed class InstagramDmDryRun(
    AdminInstagramOperations operations,
    ConversationCore conversations,
    InstagramDryRunEvidenceStore evidence,
    IAccountBindingReader bindings)
{
    public async Task<InstagramDmDryRunResult> RunAsync(
        SocialMessageReceivedEto message,
        CancellationToken cancellationToken = default)
    {
        if (message.TenantId == Guid.Empty ||
            message.AccountBindingId is not Guid bindingId ||
            bindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(message.Provider) ||
            string.IsNullOrWhiteSpace(message.ConversationId) ||
            string.IsNullOrWhiteSpace(message.ProviderMessageId) ||
            string.IsNullOrWhiteSpace(message.SenderId))
        {
            return Skipped("identity_unresolved");
        }

        if (message.Historical)
        {
            return Skipped("historical");
        }

        if (!message.Actionable)
        {
            return Skipped("not_actionable");
        }

        var binding = await bindings.GetByBindingAsync(message.TenantId, bindingId, cancellationToken);
        if (binding is null)
        {
            return Skipped("identity_unresolved");
        }

        var key = new InstagramDmDryRunKey(
            message.TenantId,
            bindingId,
            message.Provider,
            message.ConversationId,
            message.SenderId);
        var providerMessageId = message.ProviderMessageId!;
        if (evidence.HasDmRecord(key, providerMessageId))
        {
            return Skipped("duplicate");
        }

        var read = await ReadMessagesAsync(
            message.TenantId,
            message.ConversationId,
            cancellationToken);
        if (read.ErrorCode is not null || read.Messages is null)
        {
            return Failed(read.ErrorCode ?? "instagram_dm_read_invalid");
        }

        var targetMatches = read.Messages
            .Select((row, index) => new { row, index })
            .Where(item => string.Equals(item.row.Id, providerMessageId, StringComparison.Ordinal))
            .ToArray();
        if (targetMatches.Length == 0)
        {
            return Skipped("inbound_not_found");
        }

        if (targetMatches.Length > 1)
        {
            return Skipped("duplicate");
        }

        var target = targetMatches[0];
        if (!string.Equals(target.row.Direction.Value, "incoming", StringComparison.OrdinalIgnoreCase))
        {
            return Skipped("page_echo");
        }

        if (string.IsNullOrWhiteSpace(target.row.SenderId) ||
            !string.Equals(target.row.SenderId, message.SenderId, StringComparison.Ordinal))
        {
            return Skipped("identity_unresolved");
        }

        var currentText = message.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(currentText) && !string.IsNullOrWhiteSpace(target.row.Message))
        {
            currentText = target.row.Message.Trim();
        }

        var currentMedia = BuildCurrentMedia(
            key,
            target.row,
            out _);
        if (string.IsNullOrWhiteSpace(currentText) && currentMedia.Count == 0)
        {
            return Skipped("non_textual");
        }

        var history = BuildHistory(
            key,
            read.Messages.Take(target.index).ToArray(),
            message.ObservedAt,
            target.index);
        var referent = history
            .Where(item => !string.IsNullOrWhiteSpace(item.Text))
            .Select(item => item.Text.Trim())
            .LastOrDefault();
        var outcome = await conversations.RunDmDraftAsync(
            new ChannelConversationRequest(
                message.TenantId,
                binding.OwnerUserId,
                bindingId,
                ConversationChannel.DirectMessage,
                message.ConversationId,
                message.SenderId,
                providerMessageId,
                ReplyToMessageId: null,
                currentText,
                referent,
                SourcePostText: null,
                history,
                currentMedia,
                SourceMedia: [],
                SourcePostObservedAt: null,
                DryRun: true),
            cancellationToken);
        if (outcome.ErrorCode is not null || string.IsNullOrWhiteSpace(outcome.Text))
        {
            return Failed(outcome.ErrorCode ?? "business.invalid_model_response");
        }

        return evidence.TryStoreDmDraft(key, providerMessageId, outcome.Text)
            ? new InstagramDmDryRunResult(InstagramDryRunOutcome.Draft, outcome.Text, null)
            : Skipped("duplicate");
    }

    private async Task<MessageReadResult> ReadMessagesAsync(
        Guid tenantId,
        string conversationId,
        CancellationToken cancellationToken)
    {
        var rows = new List<InstagramProviderMessageOutput>();
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            InstagramProviderResult result;
            try
            {
                result = await operations.ReadAsync(
                    tenantId,
                    new Messages(
                        conversationId,
                        NewestFirst: false,
                        IncludeMetadata: true),
                    new SocialPageRequest(Cursor: cursor),
                    cancellationToken);
            }
            catch (SocialProviderException exception)
            {
                return new MessageReadResult(null, $"instagram_provider_{exception.Code}");
            }

            if (result.Payload is not InstagramProviderListConversationMessagesResponse page)
            {
                return new MessageReadResult(null, "instagram_dm_read_invalid");
            }

            rows.AddRange(page.Data is null ? [] : page.Data);
            if (!page.Pagination.HasMore)
            {
                return new MessageReadResult(rows, null);
            }

            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
            {
                return new MessageReadResult(null, "instagram_dm_pagination_invalid");
            }

            cursor = next;
        }
    }

    private List<ChannelConversationMedia> BuildCurrentMedia(
        InstagramDmDryRunKey key,
        InstagramProviderMessageOutput message,
        out bool hasRenderableAttachment)
    {
        var media = new List<ChannelConversationMedia>();
        hasRenderableAttachment = false;
        var attachments = message.Attachments ?? [];
        for (var index = 0; index < attachments.Count; index++)
        {
            var attachment = attachments[index];
            var label = $"attachment:{message.Id}:{index}";
            var fixture = attachment.RequiresExternalView == true
                ? null
                : evidence.ReadDmMedia(new InstagramDmFixtureMediaKey(
                    key.TenantId,
                    key.AccountBindingId,
                    key.Provider,
                    key.ConversationId,
                    message.Id,
                    index));
            var contentType = fixture?.ContentType ?? attachment.MimeType;
            var bytes = fixture is not null &&
                        contentType is not null &&
                        contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? fixture.Bytes
                : null;
            hasRenderableAttachment |= bytes is { Length: > 0 };
            media.Add(new ChannelConversationMedia(
                attachment.Id ?? index.ToString(CultureInfo.InvariantCulture),
                label,
                contentType,
                bytes));
        }

        return media;
    }

    private List<ChannelConversationMessage> BuildHistory(
        InstagramDmDryRunKey key,
        InstagramProviderMessageOutput[] messages,
        DateTimeOffset fallbackTime,
        int targetIndex)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var history = new List<ChannelConversationMessage>();
        for (var index = 0; index < messages.Length; index++)
        {
            var message = messages[index];
            if (message.IsDeleted == true || string.IsNullOrWhiteSpace(message.Id) || !seen.Add(message.Id))
            {
                continue;
            }

            var text = message.ContentNotRetained == true
                ? string.Empty
                : message.Message?.Trim() ?? string.Empty;
            var media = new List<ChannelConversationMedia>();
            var attachments = message.Attachments ?? [];
            for (var attachmentIndex = 0; attachmentIndex < attachments.Count; attachmentIndex++)
            {
                var attachment = attachments[attachmentIndex];
                var fixture = attachment.RequiresExternalView == true
                    ? null
                    : evidence.ReadDmMedia(new InstagramDmFixtureMediaKey(
                        key.TenantId,
                        key.AccountBindingId,
                        key.Provider,
                        key.ConversationId,
                        message.Id,
                        attachmentIndex));
                var contentType = fixture?.ContentType ?? attachment.MimeType;
                var bytes = fixture is not null &&
                            contentType is not null &&
                            contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                    ? fixture.Bytes
                    : null;
                media.Add(new ChannelConversationMedia(
                    attachment.Id ?? attachmentIndex.ToString(CultureInfo.InvariantCulture),
                    $"history-attachment:{message.Id}:{attachmentIndex}",
                    contentType,
                    bytes));
            }

            if (string.IsNullOrWhiteSpace(text) && media.Count == 0)
            {
                continue;
            }

            history.Add(new ChannelConversationMessage(
                message.Id,
                string.Equals(message.Direction.Value, "incoming", StringComparison.OrdinalIgnoreCase)
                    ? "customer"
                    : "page",
                text,
                ParseTimestamp(message, fallbackTime.AddMilliseconds(index - targetIndex)),
                media));
        }

        return history;
    }

    private static DateTimeOffset ParseTimestamp(
        InstagramProviderMessageOutput message,
        DateTimeOffset fallback)
    {
        foreach (var value in new[] { message.CreatedAt, message.SentAt })
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private static InstagramDmDryRunResult Skipped(string reason) =>
        new(InstagramDryRunOutcome.Skipped, null, reason);

    private static InstagramDmDryRunResult Failed(string reason) =>
        new(InstagramDryRunOutcome.Failed, null, reason);

    private sealed record MessageReadResult(
        IReadOnlyList<InstagramProviderMessageOutput>? Messages,
        string? ErrorCode);
}
