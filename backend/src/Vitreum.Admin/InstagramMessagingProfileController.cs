using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramMessagingSettings(IReadOnlyList<InstagramPersistentMenu> Menu, IReadOnlyList<InstagramIceBreaker> IceBreakers);
public sealed record InstagramMessagingSettingsChange(Guid RequestId, IReadOnlyList<InstagramPersistentMenu>? Menu,
    IReadOnlyList<InstagramIceBreaker>? IceBreakers, bool ClearMenu = false, bool ClearIceBreakers = false);

[ApiController]
[Route("api/admin/instagram/messaging-profile")]
public sealed class InstagramMessagingProfileController(
    VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<InstagramMessagingSettings>> Read(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new MessagingProfile(), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderMessagingProfile profile || profile.Platform.Value != "instagram" ||
                profile.IceBreakers?.Any(item => item.Locale != "default") == true || profile.IceBreakers?.Count > 1)
                return StatusCode(503);
            var menu = new List<InstagramPersistentMenu>();
            foreach (var item in profile.Menu ?? [])
            {
                var buttons = new List<InstagramMenuButton>();
                foreach (var button in item.Buttons)
                {
                    if (ReadMenuButton(button) is not { } parsed)
                        return StatusCode(503);
                    buttons.Add(parsed);
                }
                menu.Add(new(item.Locale, buttons, item.ComposerInputDisabled));
            }
            return new InstagramMessagingSettings(menu, profile.IceBreakers
                ?.SelectMany(item => item.Questions.Select(question => new InstagramIceBreaker(question.Question, question.Payload)))
                .ToArray() ?? []);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPatch]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> Change([FromBody] InstagramMessagingSettingsChange change,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (change.RequestId == Guid.Empty || change.Menu is null && change.IceBreakers is null && !change.ClearMenu && !change.ClearIceBreakers)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.messaging-profile:{change.RequestId:N}",
                new UpdateMessagingProfileSettings(change.Menu, change.IceBreakers, change.ClearMenu, change.ClearIceBreakers), cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    private static InstagramMenuButton? ReadMenuButton(IReadOnlyDictionary<string, JsonElement> button)
    {
        var title = StringValue("title");
        if (string.IsNullOrWhiteSpace(title))
            return null;
        var height = StringValue("webviewHeightRatio");
        InstagramWebviewHeight? webview = height switch
        {
            "compact" => InstagramWebviewHeight.Compact,
            "tall" => InstagramWebviewHeight.Tall,
            "full" => InstagramWebviewHeight.Full,
            _ => null
        };
        return StringValue("type") switch
        {
            "postback" when StringValue("payload") is { Length: > 0 } payload => new(InstagramMessageButtonType.Postback, title, Payload: payload),
            "web_url" when StringValue("url") is { Length: > 0 } url && (height is null || webview is not null) =>
                new(InstagramMessageButtonType.Link, title, url, WebviewHeight: webview),
            _ => null
        };

        string? StringValue(string key) =>
            button.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";
    private static int ProviderStatus(SocialProviderException error) => error.Code switch
    {
        "command_intent_conflict" or "instagram_connection_required" or "reconnect_required" => 409,
        "insufficient_permissions" or "platform_beta_restricted" => 403,
        "rate_limited" => 429,
        _ => error.Details?.RefusedBeforeExecution == true ? 400 : 503
    };
}
