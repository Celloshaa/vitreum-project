using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Knowledge;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

[ApiController]
[Route("api/media")]
public sealed class PrivateMemoryMediaController(
    VitreumRequestSession sessions,
    ConversationStore conversationStore) : AbpControllerBase
{
    [HttpGet("{mediaId:guid}/content")]
    public async Task<IActionResult> Content(Guid mediaId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        var media = await conversationStore.ReadMediaAsync(
            principal.Value.TenantId,
            principal.Value.UserId,
            mediaId,
            cancellationToken);
        if (media is null)
        {
            return NotFound();
        }

        return File(media.Bytes, media.ContentType);
    }
}
