using Microsoft.Extensions.AI;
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
    public const string CloudflareProvider = "cloudflare-workers-ai";
    public const string OpenRouterProvider = "openrouter";

    public string OpenRouterBaseUrl { get; init; } = "https://openrouter.ai/api/v1";

    public string? OpenRouterApiKey { get; init; }

    public IReadOnlyList<AiChatProfile> ChatCandidates { get; init; } = [];

    public IReadOnlyDictionary<string, AiChatProfile> ChatProfiles { get; init; } =
        new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> ChatRoutes { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public Uri OpenAiEndpoint =>
        new($"https://api.cloudflare.com/client/v4/accounts/{AccountId}/ai/v1");

    public Uri OpenRouterEndpoint => new(OpenRouterBaseUrl.TrimEnd('/') + "/");

    public Uri OpenRouterGenerationEndpoint =>
        new(OpenRouterBaseUrl.TrimEnd('/') + "/generation");

    public bool UsesOpenRouterChat =>
        string.Equals(Provider, OpenRouterProvider, StringComparison.Ordinal);

    public string EmbeddingProvider { get; init; } = CloudflareProvider;

    public static bool IsSupportedProvider(string provider) =>
        string.Equals(provider, CloudflareProvider, StringComparison.Ordinal) ||
        string.Equals(provider, OpenRouterProvider, StringComparison.Ordinal);

    public Uri RunEndpoint(string model) =>
        new($"https://api.cloudflare.com/client/v4/accounts/{AccountId}/ai/run/{model}");

    public static AiRuntimeOptions From(IConfiguration configuration)
    {
        static string Required(IConfiguration configuration, string key) =>
            string.IsNullOrWhiteSpace(configuration[key])
                ? throw new InvalidOperationException($"Missing required AI configuration '{key}'.")
                : configuration[key]!.Trim();

        var provider = Required(configuration, "AI:Provider").ToLowerInvariant();
        if (!IsSupportedProvider(provider))
        {
            throw new InvalidOperationException(
                $"Unsupported AI provider '{provider}'. Supported providers are '{CloudflareProvider}' and '{OpenRouterProvider}'.");
        }

        var embeddingProvider = (Optional(configuration, "AI:EmbeddingProvider") ?? CloudflareProvider).ToLowerInvariant();
        if (!string.Equals(embeddingProvider, CloudflareProvider, StringComparison.Ordinal) &&
            !string.Equals(embeddingProvider, OpenRouterProvider, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Unsupported AI embedding provider '{embeddingProvider}'. Supported providers are '{CloudflareProvider}' and '{OpenRouterProvider}'.");
        }

        var openRouterBaseUrl = Optional(configuration, "AI:OpenRouter:BaseUrl")
            ?? "https://openrouter.ai/api/v1";
        if (!Uri.TryCreate(openRouterBaseUrl, UriKind.Absolute, out var openRouterUri) ||
            !string.Equals(openRouterUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("AI:OpenRouter:BaseUrl must be an absolute HTTPS URL.");
        }

        var openRouterApiKey = ReadSecret(
            configuration,
            "AI:OpenRouter:ApiKey",
            "AI:OpenRouter:ApiKeyFile");

        var dimensionsText = Required(configuration, "AI:Models:EmbeddingDimensions");
        if (!int.TryParse(dimensionsText, out var dimensions) || dimensions <= 0)
        {
            throw new InvalidOperationException("AI:Models:EmbeddingDimensions must be a positive integer.");
        }

        var chatModel = Required(configuration, "AI:Models:Chat");
        if (string.Equals(provider, OpenRouterProvider, StringComparison.Ordinal) &&
            string.IsNullOrWhiteSpace(openRouterApiKey))
        {
            throw new InvalidOperationException(
                "Missing required AI configuration 'AI:OpenRouter:ApiKey' or 'AI:OpenRouter:ApiKeyFile' for OpenRouter chat.");
        }

        var profiles = new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["default"] = AiChatProfile.Default(chatModel, provider)
        };

        foreach (var section in configuration.GetSection("AI:ChatProfiles").GetChildren())
        {
            var profile = ParseProfile(section, chatModel, provider);
            if (string.Equals(profile.Provider, OpenRouterProvider, StringComparison.Ordinal) &&
                string.IsNullOrWhiteSpace(openRouterApiKey))
            {
                throw new InvalidOperationException(
                    $"Missing required AI configuration 'AI:OpenRouter:ApiKey' or 'AI:OpenRouter:ApiKeyFile' for chat profile '{section.Key}'.");
            }

            profiles[section.Key] = profile;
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

        var candidateSections = configuration.GetSection("AI:ChatCandidates").GetChildren().ToArray();
        Array.Sort(candidateSections, (left, right) =>
        {
            if (int.TryParse(left.Key, out var leftIndex) && int.TryParse(right.Key, out var rightIndex))
            {
                return leftIndex.CompareTo(rightIndex);
            }

            return StringComparer.Ordinal.Compare(left.Key, right.Key);
        });
        var candidates = candidateSections.Select(section => ParseProfile(section, chatModel, provider)).ToArray();
        if (candidates.Length == 0 && string.Equals(provider, OpenRouterProvider, StringComparison.Ordinal))
        {
            candidates = [.. AiChatRouting.OwnerCandidates(), .. profiles.Values.Where(profile =>
                profile.Name != "default" && profile.Provider == CloudflareProvider)];
        }

        if (candidates.Length > 0 && embeddingProvider != OpenRouterProvider)
        {
            throw new InvalidOperationException("Ordered provider routing requires the owner-approved OpenRouter bge-m3 embedding configuration; no alternate embedding provider is selected.");
        }

        if ((embeddingProvider == OpenRouterProvider || candidates.Any(candidate => candidate.Provider == OpenRouterProvider)) &&
            string.IsNullOrWhiteSpace(openRouterApiKey))
        {
            throw new InvalidOperationException("OpenRouter candidates/embeddings require AI:OpenRouter:ApiKey or AI:OpenRouter:ApiKeyFile.");
        }

        if (embeddingProvider == OpenRouterProvider &&
            (Required(configuration, "AI:Models:Embedding") != "baai/bge-m3" || dimensions != 1024))
        {
            throw new InvalidOperationException("OpenRouter embeddings require baai/bge-m3 with 1024 dimensions.");
        }

        return new(
            provider,
            Required(configuration, "AI:Cloudflare:AccountId"),
            ReadSecret(configuration, "AI:Cloudflare:ApiToken", "AI:Cloudflare:ApiTokenFile")
                ?? throw new InvalidOperationException("Missing required AI configuration 'AI:Cloudflare:ApiToken' or 'AI:Cloudflare:ApiTokenFile'."),
            chatModel,
            Required(configuration, "AI:Models:Embedding"),
            dimensions,
            Required(configuration, "AI:Models:Transcription"))
        {
            ChatProfiles = profiles,
            ChatRoutes = routes,
            OpenRouterBaseUrl = openRouterBaseUrl,
            OpenRouterApiKey = openRouterApiKey,
            ChatCandidates = candidates,
            EmbeddingProvider = embeddingProvider
        };
    }

    private static string? Optional(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? ReadSecret(
        IConfiguration configuration,
        string directKey,
        string fileKey)
    {
        var direct = Optional(configuration, directKey);
        if (direct is not null)
        {
            return direct;
        }

        var file = Optional(configuration, fileKey);
        if (file is null || !File.Exists(file))
        {
            return null;
        }

        var content = File.ReadAllText(file).Trim();
        return content.Length == 0 ? null : content;
    }

    private static AiChatProfile ParseProfile(
        IConfigurationSection section,
        string defaultModel,
        string defaultProvider)
    {
        var name = section.Key;
        var configuredProvider = section["Provider"]?.Trim();
        var provider = string.IsNullOrWhiteSpace(configuredProvider)
            ? defaultProvider
            : configuredProvider.ToLowerInvariant();
        if (!IsSupportedProvider(provider))
        {
            throw new InvalidOperationException(
                $"AI:ChatProfiles:{name}:Provider must be '{CloudflareProvider}' or '{OpenRouterProvider}'.");
        }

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
            ReadOptionalPositiveLong(section, "ContextWindowTokens"))
        {
            Provider = provider,
            CloudflareAccountId = Optional(section, "CloudflareAccountId"),
            CloudflareApiTokenFile = Optional(section, "CloudflareApiTokenFile"),
            ServiceTier = Optional(section, "ServiceTier"),
            ProviderEndpoints = section.GetSection("ProviderEndpoints").GetChildren()
                .Select(endpoint => endpoint.Value?.Trim() ?? string.Empty).ToArray(),
            NetworkTimeout = ReadNetworkTimeout(section),
            ReasoningEffort = ReadOptionalReasoningEffort(section, section.Path)
        };
    }

    private static TimeSpan? ReadNetworkTimeout(IConfigurationSection section)
    {
        var value = Optional(section, "NetworkTimeout");
        return value is null ? null : TimeSpan.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var timeout) && timeout > TimeSpan.Zero
            ? timeout : throw new InvalidOperationException($"{section.Path}:NetworkTimeout must be a positive caller/product-supplied duration.");
    }

    private static ReasoningEffort? ReadOptionalReasoningEffort(
        IConfigurationSection section,
        string parentPath)
    {
        var raw = section["ReasoningEffort"];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            "none" => ReasoningEffort.None,
            "low" => ReasoningEffort.Low,
            "medium" => ReasoningEffort.Medium,
            "high" => ReasoningEffort.High,
            "extrahigh" or "extra_high" or "xhigh" => ReasoningEffort.ExtraHigh,
            _ => throw new InvalidOperationException(
                $"{parentPath}:ReasoningEffort must be none, low, medium, high, or extrahigh.")
        };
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
