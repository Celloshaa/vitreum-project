using Microsoft.Extensions.Configuration;
using Xunit;

namespace Vitreum.AI.Tests;

public sealed class EmbeddingConfigurationTests
{
    [Fact]
    public void UnsupportedEmbeddingProviderFailsConfiguration()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AiRuntimeOptions.From(
            BuildConfiguration(new Dictionary<string, string?>
            {
                ["AI:Provider"] = AiRuntimeOptions.CloudflareProvider,
                ["AI:Cloudflare:AccountId"] = "account",
                ["AI:Cloudflare:ApiToken"] = "token",
                ["AI:Models:Chat"] = "chat-default",
                ["AI:Models:Embedding"] = "embedding-default",
                ["AI:Models:EmbeddingDimensions"] = "1024",
                ["AI:Models:Transcription"] = "speech-default",
                ["AI:EmbeddingProvider"] = "unknown-embedding-provider"
            })));

        Assert.Contains("Unsupported AI embedding provider", exception.Message, StringComparison.Ordinal);
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
