using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Social;

[Route("api/zernio/webhook")]
public sealed class ZernioWebhookController : AbpControllerBase
{
    private readonly IZernioWebhookIngress _ingress;

    public ZernioWebhookController(IZernioWebhookIngress ingress)
    {
        _ingress = ingress;
    }

    [HttpPost]
    public async Task<ActionResult<SocialWebhookResult>> Receive(CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var result = await _ingress.AcceptAsync(
            buffer.ToArray(),
            Request.Headers["X-Zernio-Signature"].FirstOrDefault(),
            cancellationToken);

        return result.Disposition switch
        {
            SocialWebhookDisposition.InvalidSignature => Unauthorized(),
            SocialWebhookDisposition.InvalidPayload => BadRequest(result),
            SocialWebhookDisposition.ConflictingDuplicate => Conflict(result),
            SocialWebhookDisposition.Quarantined => Accepted(result),
            _ => Ok(result)
        };
    }
}
