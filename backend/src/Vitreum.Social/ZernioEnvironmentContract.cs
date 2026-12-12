using Microsoft.Extensions.Configuration;

namespace Vitreum.Social;

internal sealed record InstagramConnectionEnvironment(string CallbackUrl)
{
    private const string CallbackPath = "/instagram/callback";

    internal static InstagramConnectionEnvironment FromConfiguration(IConfiguration configuration)
    {
        var configuredBase = (configuration["ZERNIO_PUBLIC_BASE"] ?? string.Empty).Trim();
        if (!Uri.TryCreate(configuredBase, UriKind.Absolute, out var publicBase) ||
            !string.Equals(publicBase.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(publicBase.Query) ||
            !string.IsNullOrEmpty(publicBase.Fragment) ||
            publicBase.AbsolutePath != "/")
        {
            throw new InvalidOperationException(
                "ZERNIO_PUBLIC_BASE must be an absolute HTTPS origin without a path, query, or fragment.");
        }

        var origin = publicBase.GetLeftPart(UriPartial.Authority);
        return new InstagramConnectionEnvironment($"{origin}{CallbackPath}");
    }
}
