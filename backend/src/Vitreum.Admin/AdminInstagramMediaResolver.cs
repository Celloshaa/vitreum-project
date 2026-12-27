using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Vitreum.AI;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed record ResolvedMessageContent(
    string Text,
    string? Transcript,
    IReadOnlyList<ChannelConversationMedia> Media,
    IReadOnlyList<ConversationMediaWrite> Writes);

internal sealed class AdminInstagramMediaResolver(
    AdminInstagramOperations operations,
    IAiTranscriptionService transcription,
    VitreumAiExecutionContextAccessor aiContext,
    IHttpClientFactory httpClients,
    ILogger<AdminInstagramMediaResolver> logger)
{
    private static readonly Action<ILogger, string, Exception?> LogTranscriptionFailed =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogTranscriptionFailed)),
            "Instagram inbound voice transcription failed for message {ProviderMessageId}.");

    public async Task<ResolvedMessageContent> ResolveAsync(
        Guid tenantId,
        string providerConversationId,
        InstagramProviderMessageOutput message,
        string? storedText,
        string? storedTranscript,
        IReadOnlyList<ConversationMediaSnapshot> storedMedia,
        string labelPrefix,
        CancellationToken cancellationToken = default)
    {
        var text = message.ContentNotRetained == true
            ? string.Empty
            : message.Message?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            text = storedText?.Trim() ?? string.Empty;
        }

        var providerTranscript = ReadString(message.Metadata, "transcript")?.Trim();
        var transcript = string.IsNullOrWhiteSpace(providerTranscript)
            ? storedTranscript?.Trim()
            : providerTranscript;
        text = AppendTranscript(text, transcript);
        var messageTranscript = string.IsNullOrWhiteSpace(transcript) ? null : transcript;

        var media = new List<ChannelConversationMedia>();
        var writes = new List<ConversationMediaWrite>();
        var attachments = message.Attachments ?? [];
        for (var ordinal = 0; ordinal < attachments.Count; ordinal++)
        {
            var attachment = attachments[ordinal];
            var existing = storedMedia.FirstOrDefault(item => item.Ordinal == ordinal);
            var id = existing?.Id ?? Guid.NewGuid();
            var kind = existing?.Kind ?? Classify(attachment);
            var contentType = existing?.ContentType ?? NormalizeContentType(attachment.MimeType);
            var bytes = existing?.Bytes;
            var providerAttachmentId = existing?.ProviderAttachmentId ?? attachment.Id;
            var unavailableReason = existing?.UnavailableReason;
            string? audioTranscript = null;
            if (unavailableReason is null && bytes is null)
            {
                if (kind is not ("image" or "audio"))
                {
                    unavailableReason = "unsupported_media";
                }
                else if (attachment.RequiresExternalView == true)
                {
                    unavailableReason = "external_view_only";
                }
                else
                {
                    try
                    {
                        var refreshed = await operations.ReadAsync(
                            tenantId,
                            new Attachment(providerConversationId, message.Id, ordinal),
                            cancellationToken: cancellationToken);
                        if (refreshed.Payload is not InstagramProviderMessageAttachment mediaLink ||
                            string.IsNullOrWhiteSpace(mediaLink.Url) ||
                            !Uri.TryCreate(mediaLink.Url, UriKind.Absolute, out var address) ||
                            address.Scheme != Uri.UriSchemeHttps ||
                            address.UserInfo.Length != 0)
                        {
                            unavailableReason = "attachment_url_invalid";
                        }
                        else
                        {
                            var downloaded = await DownloadAsync(address, cancellationToken);
                            if (downloaded is null)
                            {
                                unavailableReason = "attachment_download_failed";
                            }
                            else
                            {
                                var downloadedType = NormalizeContentType(downloaded.Value.ContentType) ?? contentType;
                                if (kind == "image" &&
                                    downloadedType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
                                {
                                    unavailableReason = "attachment_download_failed";
                                }
                                else
                                {
                                    contentType = downloadedType;
                                    bytes = downloaded.Value.Bytes;
                                }
                            }
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (SocialProviderException exception) when (IsMissingAttachment(exception.Code))
                    {
                        unavailableReason = "attachment_unavailable";
                    }
                    catch (SocialProviderException)
                    {
                        throw;
                    }
                    catch (HttpRequestException)
                    {
                        unavailableReason = "attachment_download_failed";
                    }
                }
            }

            if (kind == "audio" &&
                bytes is { Length: > 0 } audioBytes &&
                string.IsNullOrWhiteSpace(messageTranscript) &&
                unavailableReason is null)
            {
                var transcription = await TranscribeAsync(
                    contentType,
                    tenantId,
                    message.Id,
                    audioBytes,
                    cancellationToken);
                audioTranscript = transcription.Transcript;
                unavailableReason = transcription.UnavailableReason;
                if (!string.IsNullOrWhiteSpace(audioTranscript))
                {
                    messageTranscript = string.IsNullOrWhiteSpace(messageTranscript)
                        ? audioTranscript
                        : messageTranscript + "\n" + audioTranscript;
                }
            }

            writes.Add(new ConversationMediaWrite(
                id,
                ordinal,
                kind,
                contentType,
                bytes,
                providerAttachmentId,
                existing?.SourceReference,
                unavailableReason));

            if (kind == "image")
            {
                media.Add(new ChannelConversationMedia(
                    providerAttachmentId ?? ordinal.ToString(CultureInfo.InvariantCulture),
                    $"{labelPrefix}:{message.Id}:{ordinal}",
                    contentType,
                    bytes));
            }
            else if (kind == "audio")
            {
                text = AppendTranscript(text, audioTranscript);
                if (string.IsNullOrWhiteSpace(audioTranscript))
                {
                    media.Add(new ChannelConversationMedia(
                        providerAttachmentId ?? ordinal.ToString(CultureInfo.InvariantCulture),
                        $"{labelPrefix}-audio:{message.Id}:{ordinal}",
                        contentType,
                        null));
                }
            }
            else
            {
                media.Add(new ChannelConversationMedia(
                    providerAttachmentId ?? ordinal.ToString(CultureInfo.InvariantCulture),
                    $"{labelPrefix}-{kind}:{message.Id}:{ordinal}",
                    contentType,
                    null));
            }
        }

        return new(text, messageTranscript, media, writes);
    }

    public async Task<IReadOnlyList<ChannelConversationMedia>> ResolvePostMediaAsync(
        string postId,
        IReadOnlyList<InstagramProviderPostMediaItem> items,
        CancellationToken cancellationToken = default)
    {
        var media = new List<ChannelConversationMedia>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var contentType = NormalizeContentType(item.MimeType);
            var isImage = contentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true ||
                          string.Equals(item.Type, "image", StringComparison.OrdinalIgnoreCase);
            byte[]? bytes = null;
            if (isImage &&
                Uri.TryCreate(item.Url, UriKind.Absolute, out var address) &&
                address.Scheme == Uri.UriSchemeHttps &&
                address.UserInfo.Length == 0)
            {
                try
                {
                    var downloaded = await DownloadAsync(address, cancellationToken);
                    if (downloaded is not null)
                    {
                        bytes = downloaded.Value.Bytes;
                        contentType ??= downloaded.Value.ContentType;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (HttpRequestException)
                {
                    // The post remains available as text; an unavailable media item stays explicit in the prompt.
                }
            }

            media.Add(new ChannelConversationMedia(
                item.Id ?? index.ToString(CultureInfo.InvariantCulture),
                $"post:{postId}:{index}",
                contentType,
                bytes));
        }

        return media;
    }

    internal static string? ReadQuotedMessageId(
        IReadOnlyDictionary<string, JsonElement>? metadata,
        string? storedQuotedMessageId)
    {
        var value = ReadString(metadata, "quotedMessageId");
        if (string.IsNullOrWhiteSpace(value) && metadata is not null)
        {
            foreach (var pair in metadata)
            {
                if (!string.Equals(pair.Key, "quotedMessage", StringComparison.OrdinalIgnoreCase) ||
                    pair.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                value = ReadObjectString(pair.Value, "platformMessageId") ??
                        ReadObjectString(pair.Value, "messageId");
                if (!string.IsNullOrWhiteSpace(value))
                {
                    break;
                }
            }
        }

        return string.IsNullOrWhiteSpace(value) ? storedQuotedMessageId : value.Trim();
    }

    private async Task<(string? Transcript, string? UnavailableReason)> TranscribeAsync(
        string? rowContentType,
        Guid tenantId,
        string providerMessageId,
        byte[] audio,
        CancellationToken cancellationToken)
    {
        var contentType = NormalizeContentType(rowContentType);
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return (null, "audio_type_missing");
        }

        try
        {
            using var execution = aiContext.Begin(VitreumAiExecutionContext.System(
                tenantId,
                "instagram.dm.transcription",
                AiLogicalModels.TranscriptionPrimary,
                resourceId: providerMessageId,
                correlationId: providerMessageId));
            var result = await transcription.TranscribeAsync(
                new AiTranscriptionRequest(audio, contentType),
                cancellationToken);
            if (string.IsNullOrWhiteSpace(result))
            {
                return (null, "transcription_empty");
            }

            return (result.Trim(), null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogTranscriptionFailed(logger, providerMessageId, exception);
            return (null, "transcription_failed");
        }
    }

    private async Task<(byte[] Bytes, string? ContentType)?> DownloadAsync(
        Uri address,
        CancellationToken cancellationToken)
    {
        using var client = httpClients.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.TryAddWithoutValidation("User-Agent", "Vitreum-Instagram-Media/1.0");
        using var response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return bytes.Length == 0
            ? null
            : (bytes, SniffImageContentType(bytes) ?? NormalizeContentType(response.Content.Headers.ContentType?.MediaType));
    }

    private static bool IsMissingAttachment(string code) => code is
        "instagram_attachment_not_found" or
        "attachment_not_found" or
        "provider_not_found" or
        "resource_not_found";

    private static string Classify(InstagramProviderMessageOutputAttachmentsItem attachment)
    {
        var contentType = NormalizeContentType(attachment.MimeType);
        if (contentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true ||
            string.Equals(attachment.Type, "image", StringComparison.OrdinalIgnoreCase))
        {
            return "image";
        }

        if (contentType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) == true ||
            string.Equals(attachment.Type, "audio", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(attachment.Type, "voice", StringComparison.OrdinalIgnoreCase))
        {
            return "audio";
        }

        if (contentType?.StartsWith("video/", StringComparison.OrdinalIgnoreCase) == true ||
            string.Equals(attachment.Type, "video", StringComparison.OrdinalIgnoreCase))
        {
            return "video";
        }

        return "other";
    }

    private static string? NormalizeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return null;
        }

        var value = contentType.Split(';', 2)[0].Trim().ToLowerInvariant();
        return value.Length == 0 ? null : value;
    }

    private static string? SniffImageContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";
        if (bytes.Length >= 6 &&
            (bytes[..6].SequenceEqual("GIF87a"u8) || bytes[..6].SequenceEqual("GIF89a"u8)))
            return "image/gif";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";
        return null;
    }

    internal static string AppendTranscript(string text, string? transcript)
    {
        if (string.IsNullOrWhiteSpace(transcript))
        {
            return text;
        }

        var trimmed = transcript.Trim();
        if (string.IsNullOrWhiteSpace(text) ||
            text.Contains(trimmed, StringComparison.Ordinal))
        {
            return string.IsNullOrWhiteSpace(text) ? trimmed : text;
        }

        return text + "\n" + trimmed;
    }

    private static string? ReadString(
        IReadOnlyDictionary<string, JsonElement>? metadata,
        string key)
    {
        if (metadata is null)
        {
            return null;
        }

        foreach (var pair in metadata)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value.ValueKind switch
                {
                    JsonValueKind.String => pair.Value.GetString(),
                    JsonValueKind.Number => pair.Value.GetRawText(),
                    _ => null
                };
            }
        }

        return null;
    }

    private static string? ReadObjectString(JsonElement value, string key)
    {
        foreach (var property in value.EnumerateObject())
        {
            if (!string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind == JsonValueKind.String
                ? property.Value.GetString()
                : null;
        }

        return null;
    }
}
