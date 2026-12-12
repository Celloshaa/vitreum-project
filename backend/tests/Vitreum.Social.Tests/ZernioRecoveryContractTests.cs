using Microsoft.Extensions.Configuration;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class ZernioRecoveryContractTests
{
    [Fact]
    public void RecoverySecretMustBeConfiguredAndMatchExactly()
    {
        var emptyConfiguration = new ConfigurationBuilder().Build();
        var disabled = ZernioRecoveryContract.FromConfiguration(emptyConfiguration);
        Assert.False(disabled.IsConfigured);
        Assert.False(disabled.Matches("anything"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VITREUM_SOCIAL_RECOVERY_SECRET"] = "recovery-secret"
            })
            .Build();
        var enabled = ZernioRecoveryContract.FromConfiguration(configuration);

        Assert.True(enabled.IsConfigured);
        Assert.True(enabled.Matches("recovery-secret"));
        Assert.True(enabled.Matches("  recovery-secret  "));
        Assert.False(enabled.Matches("wrong-secret"));
        Assert.False(enabled.Matches(null));
    }
}
