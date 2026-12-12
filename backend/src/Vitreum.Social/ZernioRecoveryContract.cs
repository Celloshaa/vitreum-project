using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Vitreum.Social;

public sealed class ZernioRecoveryContract
{
    private readonly string _secret;

    internal ZernioRecoveryContract(string secret)
    {
        _secret = secret;
    }

    internal bool IsConfigured => !string.IsNullOrWhiteSpace(_secret);

    internal bool Matches(string? candidate)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(_secret);
        var actual = Encoding.UTF8.GetBytes(candidate.Trim());
        return expected.Length == actual.Length &&
               CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    internal static ZernioRecoveryContract FromConfiguration(IConfiguration configuration)
    {
        return new ZernioRecoveryContract(
            (configuration["VITREUM_SOCIAL_RECOVERY_SECRET"] ?? string.Empty).Trim());
    }
}
