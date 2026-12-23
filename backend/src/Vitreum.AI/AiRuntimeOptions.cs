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

    public IReadOnlyDictionary<string, AiChatProfile> ChatProfiles { get; init; } =
        new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> ChatRoutes { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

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

        var chatModel = Required(configuration, "AI:Models:Chat");
        var profiles = new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["default"] = AiChatProfile.Default(chatModel)
        };

        foreach (var section in configuration.GetSection("AI:ChatProfiles").GetChildren())
        {
            profiles[section.Key] = ParseProfile(section, chatModel);
        }

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in configuration.GetSection("AI:ChatRoutes").GetChildren())
        {
            var profileName = section.Value?.Trim();
            if (string.IsNullOrWhiteSpace(profileName))
            {
                throw new InvalidOperationException(
                    $"Required AI chat route '{section.Path}' must name a configured chat profile.");
            }

            if (!profiles.ContainsKey(profileName))
            {
                throw new InvalidOperationException(
                    $"AI chat route '{section.Path}' references unknown chat profile '{profileName}'.");
            }

            routes[section.Key] = profileName;
        }

        return new(
            provider,
            Required(configuration, "AI:Cloudflare:AccountId"),
            Required(configuration, "AI:Cloudflare:ApiToken"),
            chatModel,
            Required(configuration, "AI:Models:Embedding"),
            dimensions,
            Required(configuration, "AI:Models:Transcription"))
        {
            ChatProfiles = profiles,
            ChatRoutes = routes
        };
    }

    private static AiChatProfile ParseProfile(IConfigurationSection section, string defaultModel)
    {
        var name = section.Key;
        var configuredModel = section["Model"]?.Trim();
        string model;
        if (string.Equals(name, "default", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(configuredModel) &&
                !string.Equals(configuredModel, defaultModel, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "AI:ChatProfiles:default:Model must match AI:Models:Chat when both are configured.");
            }

            model = defaultModel;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(configuredModel))
            {
                throw new InvalidOperationException(
                    $"AI:ChatProfiles:{name}:Model is required for a named chat profile.");
            }

            model = configuredModel;
        }

        return new AiChatProfile(
            name,
            model,
            new AiChatInputCapabilities(
                ReadBoolean(section.GetSection("Input"), "Text", defaultValue: true, section.Path),
                ReadBoolean(section.GetSection("Input"), "Images", defaultValue: false, section.Path),
                ReadOptionalPositiveInt(section.GetSection("Input"), "MaxImages", section.Path)),
            new AiChatOutputCapabilities(
                ReadBoolean(section.GetSection("Output"), "Text", defaultValue: true, section.Path),
                ReadBoolean(section.GetSection("Output"), "StructuredJson", defaultValue: false, section.Path)),
            ReadOptionalPositiveLong(section, "ContextWindowTokens"));
    }

    private static bool ReadBoolean(
        IConfigurationSection section,
        string key,
        bool defaultValue,
        string parentPath)
    {
        var raw = section[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        return bool.TryParse(raw, out var value)
            ? value
            : throw new InvalidOperationException($"{parentPath}:{key} must be true or false.");
    }

    private static int? ReadOptionalPositiveInt(
        IConfigurationSection section,
        string key,
        string parentPath)
    {
        var raw = section[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return int.TryParse(raw, out var value) && value > 0
            ? value
            : throw new InvalidOperationException($"{parentPath}:{key} must be a positive integer when configured.");
    }

    private static long? ReadOptionalPositiveLong(IConfigurationSection section, string key)
    {
        var raw = section[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return long.TryParse(raw, out var value) && value > 0
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} must be a positive integer when configured.");
    }
}
