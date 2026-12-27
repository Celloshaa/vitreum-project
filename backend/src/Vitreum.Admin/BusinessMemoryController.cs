using System.ClientModel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vitreum.AI;
using Vitreum.Identity;
using Vitreum.Knowledge;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record BusinessMemoryMediaDto(Guid MediaId, string ContentType);

public sealed record BusinessMemoryTurnDto(
    Guid ClientMessageId,
    long Sequence,
    DateTimeOffset CreatedAt,
    string? Text,
    IReadOnlyList<BusinessMemoryMediaDto> Images,
    string? Reply,
    string? ErrorCode,
    bool MemoryChanged);

public sealed record BusinessMemoryConversationDto(
    long Head,
    IReadOnlyList<BusinessMemoryTurnDto> Turns);

public sealed record BusinessMemoryMessageDto(
    long Head,
    BusinessMemoryTurnDto Turn,
    bool MemoryChanged);

public sealed record BusinessMemoryItemDto(Guid Id, string Text, DateTimeOffset UpdatedAt);

public sealed record BusinessMemoryItemsDto(IReadOnlyList<BusinessMemoryItemDto> Items);

public sealed record BusinessMemoryTranscriptionDto(string Text);

public sealed record BusinessMemoryErrorDto(string Code, string Message);

public sealed record BusinessMemoryErrorEnvelopeDto(BusinessMemoryErrorDto Error);

[ApiController]
[Route("api/business-memory")]
public sealed class BusinessMemoryController(
    VitreumRequestSession sessions,
    ConversationCore conversations,
    ConversationStore conversationStore,
    BusinessMemoryStore store,
    IAiTranscriptionService transcription,
    VitreumAiExecutionContextAccessor aiContext) : AbpControllerBase
{
    [HttpGet("conversation")]
    public async Task<ActionResult<BusinessMemoryConversationDto>> Conversation(
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (CrossSite())
        {
            return StatusCode(403);
        }

        var snapshot = await conversationStore.ReadSnapshotAsync(
            principal.Value.TenantId,
            principal.Value.UserId,
            cancellationToken);
        return new BusinessMemoryConversationDto(
            snapshot.Head,
            snapshot.Turns.Select(ToDto).ToArray());
    }

    [HttpPost("conversation/messages")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<BusinessMemoryMessageDto>> Send(
        [FromForm] Guid clientMessageId,
        [FromForm] long observedHead,
        [FromForm] string? text,
        List<IFormFile>? images,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (CrossSite())
        {
            return StatusCode(403);
        }

        var inputs = new List<BusinessMemoryMediaInput>();
        foreach (var file in images ?? [])
        {
            if (file.Length == 0)
            {
                return Error(400, "business.invalid_media", "The image file is empty.");
            }

            await using var stream = new MemoryStream();
            await file.CopyToAsync(stream, cancellationToken);
            inputs.Add(new BusinessMemoryMediaInput(
                Guid.NewGuid(),
                file.ContentType,
                stream.ToArray()));
        }

        try
        {
            var outcome = await conversations.RunOwnerAsync(
                new OwnerConversationRequest(
                    principal.Value.TenantId,
                    principal.Value.UserId,
                    clientMessageId,
                    observedHead,
                    text,
                    inputs),
                cancellationToken);
            if (outcome.ErrorCode is not null)
            {
                return Error(outcome.FailureStatus, outcome.ErrorCode, FailureMessage(outcome.ErrorCode));
            }

            return new BusinessMemoryMessageDto(
                outcome.Head,
                ToDto(outcome.Turn),
                outcome.MemoryChanged);
        }
        catch (BusinessMemoryConflictException exception)
        {
            return Error(409, "business.conversation_conflict", exception.Message);
        }
        catch (BusinessMemoryValidationException exception)
        {
            return Error(400, "business.validation_error", exception.Message);
        }
    }

    [HttpPost("transcriptions")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<BusinessMemoryTranscriptionDto>> Transcribe(
        IFormFile? audio,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (CrossSite())
        {
            return StatusCode(403);
        }
        if (audio is null || audio.Length == 0)
        {
            return Error(400, "business.invalid_media", "Audio input is required.");
        }
        if (!IsSupportedAudio(audio.ContentType))
        {
            return Error(415, "business.unsupported_media", "The audio format is not supported.");
        }

        try
        {
            await using var stream = new MemoryStream();
            await audio.CopyToAsync(stream, cancellationToken);
            using var execution = aiContext.Begin(VitreumAiExecutionContext.User(
                principal.Value.TenantId,
                principal.Value.UserId,
                "business-memory.transcription",
                AiLogicalModels.TranscriptionPrimary,
                correlationId: HttpContext.TraceIdentifier));
            var result = await transcription.TranscribeAsync(
                new AiTranscriptionRequest(stream.ToArray(), audio.ContentType),
                cancellationToken);
            return new BusinessMemoryTranscriptionDto(result);
        }
        catch (ArgumentException exception)
        {
            return Error(400, "business.invalid_media", exception.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ClientResultException exception)
        {
            return exception.Status == 429
                ? Error(429, "business.rate_limited", FailureMessage("business.rate_limited"))
                : Error(503, "business.transcription_failed", FailureMessage("business.transcription_failed"));
        }
        catch (Exception)
        {
            return Error(503, "business.transcription_failed", FailureMessage("business.transcription_failed"));
        }
    }

    [HttpGet("items")]
    public async Task<ActionResult<BusinessMemoryItemsDto>> Items(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await ResolvePrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (CrossSite())
        {
            return StatusCode(403);
        }

        var items = await store.ReadActiveItemsAsync(
            principal.Value.TenantId,
            cancellationToken);
        return new BusinessMemoryItemsDto(items
            .Select(item => new BusinessMemoryItemDto(
                item.ItemId,
                item.Statement,
                item.UpdatedAt))
            .ToArray());
    }

    private async Task<VitreumPrincipal?> ResolvePrincipalAsync(CancellationToken cancellationToken) =>
        await sessions.ResolveAsync(Request, cancellationToken);

    private bool CrossSite() =>
        Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static ObjectResult Error(int status, string code, string message) =>
        new(new BusinessMemoryErrorEnvelopeDto(new BusinessMemoryErrorDto(code, message)))
        {
            StatusCode = status
        };

    private static bool IsSupportedAudio(string contentType)
    {
        var normalized = contentType.Split(';', 2)[0].Trim().ToLowerInvariant();
        return normalized.StartsWith("audio/", StringComparison.Ordinal) ||
               normalized is "video/webm" or "video/ogg" or "video/mp4";
    }

    private static BusinessMemoryTurnDto ToDto(BusinessMemoryTurnRecord turn) =>
        new(
            turn.ClientMessageId,
            turn.Sequence,
            turn.CreatedAt,
            turn.Text,
            turn.Images.Select(image => new BusinessMemoryMediaDto(
                    image.MediaId,
                    image.ContentType))
                .ToArray(),
            turn.Reply,
            turn.ErrorCode,
            turn.MemoryChanged);

    private static string FailureMessage(string code) => code switch
    {
        "business.configuration_missing" => "Assistant configuration is incomplete. Please contact the operator.",
        "business.rate_limited" => "The AI service is busy right now. Please try again.",
        "business.quota_exhausted" => "The AI service limit has been reached. Please try again later.",
        "business.capability_unavailable" => "The configured AI model cannot complete this request.",
        "business.invalid_model_response" => "The AI service returned an unusable response. Please try again.",
        "business.input_capacity" => "The AI context is full. Please shorten this message or start a new topic.",
        "business.output_incomplete" => "The AI service returned an incomplete response. Please try again.",
        "business.conversation_conflict" => "The conversation changed before this message was saved. Review the latest messages and send again.",
        "business.embedding_failed" => "The knowledge service could not prepare this change. Please try again.",
        "business.transcription_failed" => "Voice transcription failed. Your recording is still available to retry or enter as text.",
        _ => "The AI service is unavailable right now. Please try again."
    };
}
