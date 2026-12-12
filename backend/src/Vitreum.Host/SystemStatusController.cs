using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Host;

[Route("api/system")]
public sealed class SystemStatusController : AbpControllerBase
{
    [HttpGet("status")]
    public ActionResult<SystemStatusResponse> GetStatus()
    {
        return Ok(new SystemStatusResponse("ready"));
    }
}

public sealed record SystemStatusResponse(string Status);
