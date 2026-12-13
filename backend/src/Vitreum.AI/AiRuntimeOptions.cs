using Microsoft.Extensions.Configuration;

namespace Vitreum.AI;

public sealed record AiRuntimeOptions(
    string Provider,
    string AccountId,
    string ApiToken,
    string ChatModel,
    string EmbeddingModel,
    int EmbeddingDimensions,
    string TranscriptionModel)
{
    public const string RequiredProvider = "cloudflare-workers-ai";

    public Uri OpenAiEndpoint =>
        new($"https://api.cloudflare.com/client/v4/accounts/{AccountId}/ai/v1");

    public Uri RunEndpoint(string model) =>
        new($"https://api.cloudflare.com/client/v4/accounts/{AccountId}/ai/run/{model}");

    public static AiRuntimeOptions From(IConfiguration configuration)
    {
        static string Required(IConfiguration configuration, string key) =>
            string.IsNullOrWhiteSpace(configuration[key])
                ? throw new InvalidOperationException($"Missing required AI configuration '{key}'.")
                : configuration[key]!.Trim();

        var provider = Required(configuration, "AI:Provider");
        if (!string.Equals(provider, RequiredProvider, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Unsupported AI provider '{provider}'. Vitreum currently requires '{RequiredProvider}'.");
        }

        var dimensionsText = Required(configuration, "AI:Models:EmbeddingDimensions");
        if (!int.TryParse(dimensionsText, out var dimensions) || dimensions <= 0)
        {
            throw new InvalidOperationException("AI:Models:EmbeddingDimensions must be a positive integer.");
        }

        return new(
            provider,
            Required(configuration, "AI:Cloudflare:AccountId"),
            Required(configuration, "AI:Cloudflare:ApiToken"),
            Required(configuration, "AI:Models:Chat"),
            Required(configuration, "AI:Models:Embedding"),
            dimensions,
            Required(configuration, "AI:Models:Transcription"));
    }
}
