using Microsoft.AspNetCore.Http;
using Volo.Abp.DependencyInjection;

namespace Vitreum.Identity;

public sealed class VitreumRequestSession : ITransientDependency
{
    private readonly VitreumIdentityService _identity;

    public VitreumRequestSession(VitreumIdentityService identity)
    {
        _identity = identity;
    }

    public static Guid? ReadSessionId(HttpRequest request)
    {
        var raw = request.Cookies[VitreumSessionCookie.Name];
        return Guid.TryParseExact(raw, "N", out var sessionId) ? sessionId : null;
    }

    public async Task<VitreumPrincipal?> ResolveAsync(
        HttpRequest request,
        CancellationToken cancellationToken = default)
    {
        var sessionId = ReadSessionId(request);
        return sessionId is Guid value
            ? await _identity.ResolveSessionAsync(value, cancellationToken)
            : null;
    }
}
