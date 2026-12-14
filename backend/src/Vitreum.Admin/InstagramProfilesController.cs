using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

[ApiController]
[Route("api/admin/instagram/profiles")]
public sealed class InstagramProfilesController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("lookup")]
    public async Task<ActionResult<InstagramProfileDiscovery>> Lookup([FromQuery] string username, [FromQuery] string? cursor,
        [FromQuery] int limit = 12, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        var handle = username.StartsWith('@') ? username[1..] : username;
        if (limit is < 1 or > 25 || cursor?.Length > 4096 || string.IsNullOrWhiteSpace(handle))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new AccountProfileLookup(handle), new(cursor, limit), cancellationToken);
            return result.RequirePayload<InstagramProfileDiscovery>();
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_profile_lookup_invalid" => 400,
                "provider_credentials_invalid" => 403,
                "provider_not_found" => 404,
                "instagram_connection_required" or "provider_conflict" => 409,
                "provider_rate_limited" => 429,
                _ => 503
            });
        }
    }
}
