using Microsoft.AspNetCore.Mvc;
using Vitreum.AI;
using Vitreum.Identity;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

[ApiController]
[Route("api/personalization")]
public sealed class PersonalizationController(
    VitreumRequestSession sessions,
    PersonalizationStore store) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PersonalizationDto>> Read(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            var view = await store.ReadAsync(
                principal.Value.TenantId,
                principal.Value.UserId,
                cancellationToken);
            return ToDto(view);
        }
        catch (PersonalizationConfigurationException)
        {
            return ConfigurationMissing();
        }
    }

    [HttpPatch]
    [Consumes("application/json")]
    public async Task<ActionResult<PersonalizationDto>> Update(
        [FromBody] UpdatePersonalizationRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }
        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            var update = await store.PatchAsync(
                principal.Value.TenantId,
                principal.Value.UserId,
                ToPatch(request),
                cancellationToken: cancellationToken);
            return ToDto(update.View);
        }
        catch (PersonalizationValidationException exception)
        {
            return Error(400, exception.Code, exception.Message);
        }
        catch (PersonalizationConfigurationException)
        {
            return ConfigurationMissing();
        }
    }

    private static PersonalizationPatch ToPatch(UpdatePersonalizationRequest request)
    {
        var channels = new List<PersonalizationChannelPatch>();
        var seenChannels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var channel in request.Channels ?? [])
        {
            var channelKey = channel.ChannelKey?.Trim();
            if (string.IsNullOrWhiteSpace(channelKey))
            {
                throw new PersonalizationValidationException(
                    "personalization.invalid_channel",
                    "Each channel entry requires channelKey.");
            }

            if (!seenChannels.Add(channelKey))
            {
                throw new PersonalizationValidationException(
                    "personalization.invalid_channel",
                    $"Channel '{channelKey}' appears more than once.");
            }

            channels.Add(new PersonalizationChannelPatch
            {
                ChannelKey = channelKey,
                ResponsePolicySpecified = channel.Present.Contains(
                    nameof(UpdatePersonalizationChannelRequest.ResponsePolicy)),
                ResponsePolicy = channel.ResponsePolicy,
                ToneKeySpecified = channel.Present.Contains(
                    nameof(UpdatePersonalizationChannelRequest.ToneKey)),
                ToneKey = channel.ToneKey,
                AllowedCapabilitiesSpecified = channel.Present.Contains(
                    nameof(UpdatePersonalizationChannelRequest.AllowedCapabilities)),
                AllowedCapabilities = channel.AllowedCapabilities
            });
        }

        Dictionary<string, string?>? nodeInstructions = null;
        if (request.NodeInstructions is not null)
        {
            nodeInstructions = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var instruction in request.NodeInstructions)
            {
                if (!instruction.TextSpecified && instruction.Text is null)
                {
                    continue;
                }

                var nodeKey = instruction.NodeKey?.Trim();
                if (string.IsNullOrWhiteSpace(nodeKey))
                {
                    throw new PersonalizationValidationException(
                        "personalization.node_not_editable",
                        "Each node instruction requires nodeKey.");
                }

                if (!PersonalizationNodeRegistry.IsUserEditable(nodeKey))
                {
                    throw new PersonalizationValidationException(
                        "personalization.node_not_editable",
                        $"Instruction '{nodeKey}' is not user-editable.");
                }

                if (!nodeInstructions.TryAdd(nodeKey, instruction.Text))
                {
                    throw new PersonalizationValidationException(
                        "personalization.node_not_editable",
                        $"Instruction '{nodeKey}' appears more than once.");
                }
            }
        }

        return new PersonalizationPatch
        {
            ResponseInstructionSpecified = request.Present.Contains(
                nameof(UpdatePersonalizationRequest.ResponseInstruction)),
            ResponseInstruction = request.ResponseInstruction,
            ToneKeySpecified = request.Present.Contains(nameof(UpdatePersonalizationRequest.ToneKey)),
            ToneKey = request.ToneKey,
            ToneTextSpecified = request.Present.Contains(nameof(UpdatePersonalizationRequest.ToneText)),
            ToneText = request.ToneText,
            WarmthSpecified = request.Present.Contains(nameof(UpdatePersonalizationRequest.Warmth)),
            Warmth = request.Warmth,
            EnthusiasmSpecified = request.Present.Contains(nameof(UpdatePersonalizationRequest.Enthusiasm)),
            Enthusiasm = request.Enthusiasm,
            HeadersAndListsSpecified = request.Present.Contains(
                nameof(UpdatePersonalizationRequest.HeadersAndLists)),
            HeadersAndLists = request.HeadersAndLists,
            EmojiSpecified = request.Present.Contains(nameof(UpdatePersonalizationRequest.Emoji)),
            Emoji = request.Emoji,
            Channels = channels,
            NodeInstructions = nodeInstructions
        };
    }

    private static PersonalizationDto ToDto(PersonalizationView view) =>
        new(
            view.ResponseInstruction,
            view.ToneKey,
            view.ToneText,
            view.Warmth,
            view.Enthusiasm,
            view.HeadersAndLists,
            view.Emoji,
            view.Tones
                .Select(item => new PersonalizationToneDto(
                    item.Key,
                    item.DisplayNameFa,
                    item.Text,
                    item.Overridden))
                .ToArray(),
            view.Channels
                .Select(item => new PersonalizationChannelDto(
                    item.ChannelKey,
                    item.HistoryScope,
                    item.AllowedCapabilities,
                    item.ServerCapabilities,
                    item.ResponsePolicy,
                    item.ResponsePolicyOverridden,
                    item.ToneKey,
                    item.EffectiveToneKey,
                    item.EffectiveToneText))
                .ToArray(),
            view.NodeInstructions
                .Select(item => new PersonalizationNodeInstructionDto(
                    item.NodeKey,
                    item.DisplayNameFa,
                    item.DefaultText,
                    item.OverrideText))
                .ToArray());

    private static ObjectResult ConfigurationMissing() =>
        Error(503, "personalization.configuration_missing", "Assistant settings are not configured yet.");

    private bool CrossSite() =>
        Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static ObjectResult Error(int status, string code, string message) =>
        new(new PersonalizationErrorEnvelopeDto(new PersonalizationErrorDto(code, message)))
        {
            StatusCode = status
        };
}
