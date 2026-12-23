using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Knowledge;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record BusinessAssistantStyleDto(string Style);

public sealed record UpdateBusinessAssistantStyleRequest(string? Style);

[ApiController]
[Route("api/business/assistant-style")]
public sealed class BusinessAssistantStyleController(
    VitreumRequestSession sessions,
    BusinessMemoryStore store) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BusinessAssistantStyleDto>> Get(CancellationToken cancellationToken)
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

        var style = await store.GetStyleAsync(principal.Value.TenantId, cancellationToken);
        return new BusinessAssistantStyleDto(style);
    }

    [HttpPatch]
    [Consumes("application/json")]
    public async Task<ActionResult<BusinessAssistantStyleDto>> Update(
        [FromBody] UpdateBusinessAssistantStyleRequest request,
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

        var style = request.Style?.Trim().ToLowerInvariant();
        if (!BusinessMemoryStyles.IsValid(style))
        {
            return Error(400, "business.invalid_style", "Choose one of the available assistant tones.");
        }

        return new BusinessAssistantStyleDto(
            await store.SetStyleAsync(principal.Value.TenantId, style!, cancellationToken));
    }

    private bool CrossSite() =>
        Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static ObjectResult Error(int status, string code, string message) =>
        new(new BusinessMemoryErrorEnvelopeDto(new BusinessMemoryErrorDto(code, message)))
        {
            StatusCode = status
        };
}
