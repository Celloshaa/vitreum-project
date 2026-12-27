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
        return await ReceiveCore(null, cancellationToken);
    }

    [HttpPost("{alias}")]
    public async Task<ActionResult<SocialWebhookResult>> ReceiveAlias(
        string alias,
        CancellationToken cancellationToken)
    {
        return await ReceiveCore(alias, cancellationToken);
    }

    private async Task<ActionResult<SocialWebhookResult>> ReceiveCore(
        string? alias,
        CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var result = await _ingress.AcceptAsync(
            alias,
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
