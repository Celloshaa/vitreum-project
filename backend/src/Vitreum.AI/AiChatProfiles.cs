using System.Collections.Concurrent;
using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Vitreum.AI;

public static class AiChatActions
{
    public const string ActionNeed = "conversation.actionNeed";
    public const string KnowledgeRead = "knowledge.read";
    public const string KnowledgeUpdate = "knowledge.update";
    public const string Calendar = "calendar";
    public const string Settings = "settings";
    public const string Response = "conversation.response";
    public const string Compaction = "kb_chat.compaction";
    public const string ImageSuffix = ".image";
}

public static class AiEmbeddingServices
{
    public const string ApprovedFacts = "approved-facts";
    public const string TransientQuery = "transient-query";
}

public sealed record AiChatInputCapabilities(bool Text, bool Images, int? MaxImages);

public sealed record AiChatOutputCapabilities(bool Text, bool StructuredJson);

public sealed record AiChatProfile(
    string Name,
    string Model,
    AiChatInputCapabilities Input,
    AiChatOutputCapabilities Output,
    long? ContextWindowTokens)
{
    public string Provider { get; init; } = AiRuntimeOptions.CloudflareProvider;

    public string? CloudflareAccountId { get; init; }

    public string? CloudflareApiTokenFile { get; init; }

    public ReasoningEffort? ReasoningEffort { get; init; }

    public string? ServiceTier { get; init; }

    // OpenRouter endpoint slugs, applied as both order and only with fallbacks disabled.
    public IReadOnlyList<string> ProviderEndpoints { get; init; } = [];

    // Capability-filtered free pool; OpenRouter, not the application, sorts available endpoints.
    public IReadOnlyList<string> FallbackModels { get; init; } = [];

    // Absent means the installed SDK default, never an application-chosen latency threshold.
    public TimeSpan? NetworkTimeout { get; init; }

    public static AiChatProfile Default(
        string model,
        string provider = AiRuntimeOptions.CloudflareProvider) =>
        new(
            "default",
            model,
            new AiChatInputCapabilities(Text: true, Images: false, MaxImages: null),
            new AiChatOutputCapabilities(Text: true, StructuredJson: false),
            ContextWindowTokens: null)
        {
            Provider = provider
        };
}

public sealed record AiChatRequirements(
    bool RequiresText = true,
    bool RequiresStructuredJson = false,
    int ImageCount = 0,
    long? InputTokens = null);

public sealed record ResolvedAiChatClient(AiChatProfile Profile, IChatClient Client);

public sealed class AiChatCapabilityException : InvalidOperationException
{
    public AiChatCapabilityException(string message)
        : base(message)
    {
    }
}

public interface IAiChatClientFactory
{
    ResolvedAiChatClient DefaultClient { get; }

    ResolvedAiChatClient Resolve(
        string action,
        AiChatRequirements? requirements = null);
}

internal sealed class AiChatClientFactory : IAiChatClientFactory, IDisposable
{
    private const string DefaultProfileName = "default";
    private readonly AiRuntimeOptions _options;
    private readonly OpenAIClient _cloudflareClient;
    private readonly VitreumAiExecutionContextAccessor _context;
    private readonly VstV1Meter _meter;
    private readonly AiUsageRecorder _recorder;
    private readonly IOpenRouterGenerationUsageClient _generationUsage;
    private readonly Lazy<OpenAIClient> _openRouterClient;
    private readonly ConcurrentDictionary<string, Lazy<ResolvedAiChatClient>> _clients =
        new(StringComparer.OrdinalIgnoreCase);

    public AiChatClientFactory(
        AiRuntimeOptions options,
        OpenAIClient cloudflareClient,
        VitreumAiExecutionContextAccessor context,
        VstV1Meter meter,
        AiUsageRecorder recorder,
        IOpenRouterGenerationUsageClient generationUsage)
    {
        _options = options;
        AiChatRouting.ValidateCandidates(options.ChatCandidates);
        _cloudflareClient = cloudflareClient;
        _context = context;
        _meter = meter;
        _recorder = recorder;
        _generationUsage = generationUsage;
        _openRouterClient = new Lazy<OpenAIClient>(
            BuildOpenRouterClient,
            LazyThreadSafetyMode.ExecutionAndPublication);

        Catalog = BuildCatalog(options);
    }

    internal AiChatCatalog Catalog { get; }

    public ResolvedAiChatClient DefaultClient => _options.ChatCandidates.Count > 0
        ? GetRoutedClient(new AiChatRequirements())
        : GetClient(DefaultProfileName);

    public ResolvedAiChatClient Resolve(string action, AiChatRequirements? requirements = null)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("AI chat action is required.", nameof(action));
        }

        requirements ??= new AiChatRequirements();
        if (_options.ChatCandidates.Count > 0)
        {
            return GetRoutedClient(requirements);
        }

        var baseAction = action.EndsWith(AiChatActions.ImageSuffix, StringComparison.OrdinalIgnoreCase)
            ? action[..^AiChatActions.ImageSuffix.Length]
            : action;
        var profileName = ResolveProfileName(baseAction, requirements.ImageCount > 0);
        var resolved = GetClient(profileName);
        Validate(resolved.Profile, requirements);
        return resolved;
    }

    private string ResolveProfileName(string baseAction, bool hasImages)
    {
        if (hasImages &&
            Catalog.Routes.TryGetValue(baseAction + AiChatActions.ImageSuffix, out var imageProfile))
        {
            return imageProfile;
        }

        return Catalog.Routes.TryGetValue(baseAction, out var profileName)
            ? profileName
            : DefaultProfileName;
    }

    private ResolvedAiChatClient GetClient(string profileName) =>
        _clients.GetOrAdd(
                profileName,
                name => new Lazy<ResolvedAiChatClient>(() => BuildClient(Catalog.Profiles[name]),
                    LazyThreadSafetyMode.ExecutionAndPublication))
            .Value;

    private ResolvedAiChatClient BuildClient(AiChatProfile profile)
    {
        var isOpenRouter = string.Equals(
            profile.Provider,
            AiRuntimeOptions.OpenRouterProvider,
            StringComparison.Ordinal);
        var openAiClient = profile.Provider switch
        {
            AiRuntimeOptions.OpenRouterProvider => profile.NetworkTimeout is null ? _openRouterClient.Value : new OpenAIClient(
                new ApiKeyCredential(_options.OpenRouterApiKey ?? throw new InvalidOperationException("OpenRouter credential is missing.")),
                AiChatRouting.ClientOptions(_options.OpenRouterEndpoint, profile.NetworkTimeout)),
            AiRuntimeOptions.CloudflareProvider => BuildCloudflareClient(profile),
            _ => throw new InvalidOperationException("Unsupported chat profile provider.")
        };
        var provider = AiChatRouting.Configure(openAiClient
            .GetChatClient(profile.Model)
            .AsIChatClient(), profile);
        var metered = new MeteredChatClient(
            provider,
            _context,
            _meter,
            _recorder,
            profile.Provider,
            profile.Model,
            isOpenRouter ? _generationUsage : null);
        return new ResolvedAiChatClient(profile, metered);
    }

    private OpenAIClient BuildOpenRouterClient()
    {
        if (string.IsNullOrWhiteSpace(_options.OpenRouterApiKey))
        {
            throw new InvalidOperationException(
                "OpenRouter chat requires AI:OpenRouter:ApiKey or AI:OpenRouter:ApiKeyFile.");
        }

        return new OpenAIClient(
            new ApiKeyCredential(_options.OpenRouterApiKey),
            AiChatRouting.ClientOptions(_options.OpenRouterEndpoint));
    }

    private OpenAIClient BuildCloudflareClient(AiChatProfile profile) =>
        profile.CloudflareAccountId is null && profile.NetworkTimeout is null
            ? _cloudflareClient
            : AiChatRouting.CloudflareClient(
                profile.CloudflareAccountId ?? _options.AccountId,
                profile.CloudflareApiTokenFile is { } file
                    ? File.ReadAllText(file).Trim()
                    : _options.ApiToken,
                profile.NetworkTimeout);

    private ResolvedAiChatClient GetRoutedClient(AiChatRequirements requirements)
    {
        if (requirements.ImageCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requirements));
        }

        var candidates = AiChatRouting.GroupFreeCandidates(_options.ChatCandidates.Where(candidate =>
            (!requirements.RequiresText || candidate.Input.Text) &&
            (requirements.ImageCount == 0 || candidate.Input.Images) &&
            (candidate.Input.MaxImages is not int maxImages || requirements.ImageCount <= maxImages) &&
            (!requirements.RequiresStructuredJson || candidate.Output.StructuredJson) &&
            (requirements.InputTokens is not long tokens || candidate.ContextWindowTokens is not long capacity || tokens < capacity))
            .ToArray());
        if (candidates.Length == 0)
        {
            throw new AiChatCapabilityException("No configured chat candidate supports this request.");
        }

        var key = "ordered:" + string.Join('\0', candidates.Select(candidate =>
            candidate.Name + ":" + string.Join(',', candidate.FallbackModels)));
        return _clients.GetOrAdd(key, _ => new Lazy<ResolvedAiChatClient>(() =>
        {
            var router = AiChatRouting.Create(candidates, candidate =>
            {
                var sdk = candidate.Provider switch
                {
                    AiRuntimeOptions.OpenRouterProvider => candidate.NetworkTimeout is null ? _openRouterClient.Value : new OpenAIClient(
                        new ApiKeyCredential(_options.OpenRouterApiKey ?? throw new InvalidOperationException("OpenRouter credential is missing.")),
                        AiChatRouting.ClientOptions(_options.OpenRouterEndpoint, candidate.NetworkTimeout)),
                    AiRuntimeOptions.CloudflareProvider => BuildCloudflareClient(candidate),
                    _ => throw new InvalidOperationException("Unsupported chat candidate provider.")
                };
                return sdk.GetChatClient(candidate.Model).AsIChatClient();
            });
            // Ledger and function execution must never run inside the transport failover boundary.
            var metered = new MeteredChatClient(router, _context, _meter, _recorder, "ordered", generationUsage: _generationUsage);
            return new ResolvedAiChatClient(candidates[0], metered);
        }, LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    public void Dispose()
    {
        foreach (var client in _clients.Values.Where(client => client.IsValueCreated))
        {
            client.Value.Client.Dispose();
        }
    }

    private static void Validate(AiChatProfile profile, AiChatRequirements requirements)
    {
        if (requirements.RequiresText && !profile.Input.Text)
        {
            throw new AiChatCapabilityException(
                $"AI chat profile '{profile.Name}' for model '{profile.Model}' does not accept text input.");
        }

        if (requirements.ImageCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requirements), "ImageCount cannot be negative.");
        }

        if (requirements.ImageCount > 0 && !profile.Input.Images)
        {
            throw new AiChatCapabilityException(
                $"AI chat profile '{profile.Name}' for model '{profile.Model}' does not accept image input.");
        }

        if (profile.Input.MaxImages is int maxImages && requirements.ImageCount > maxImages)
        {
            throw new AiChatCapabilityException(
                $"AI chat profile '{profile.Name}' for model '{profile.Model}' accepts at most {maxImages} images.");
        }

        if (requirements.RequiresStructuredJson && !profile.Output.StructuredJson)
        {
            throw new AiChatCapabilityException(
                $"AI chat profile '{profile.Name}' for model '{profile.Model}' does not declare structured JSON output support.");
        }

        if (requirements.InputTokens is long inputTokens &&
            profile.ContextWindowTokens is long contextWindow &&
            inputTokens >= contextWindow)
        {
            throw new AiInputCapacityException(
                $"AI chat request uses {inputTokens} tokens, which leaves no output allowance in profile '{profile.Name}' context window {contextWindow}.");
        }
    }

    private static AiChatCatalog BuildCatalog(AiRuntimeOptions options)
    {
        var profiles = new Dictionary<string, AiChatProfile>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in options.ChatProfiles.Values)
        {
            if (string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.Model))
            {
                throw new InvalidOperationException("Every AI chat profile requires a name and model.");
            }

            profiles[profile.Name] = profile;
        }

        if (!profiles.TryGetValue(DefaultProfileName, out var defaultProfile))
        {
            profiles[DefaultProfileName] = AiChatProfile.Default(options.ChatModel, options.Provider);
        }
        else if (!string.Equals(
                     defaultProfile.Model,
                     options.ChatModel,
                     StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The default AI chat profile must use AI:Models:Chat as its model authority.");
        }

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var route in options.ChatRoutes)
        {
            if (string.IsNullOrWhiteSpace(route.Value) || !profiles.ContainsKey(route.Value))
            {
                throw new InvalidOperationException(
                    $"AI chat route '{route.Key}' references unknown profile '{route.Value}'.");
            }

            routes[route.Key] = route.Value;
        }

        return new AiChatCatalog(profiles, routes);
    }
}

internal sealed record AiChatCatalog(
    IReadOnlyDictionary<string, AiChatProfile> Profiles,
    IReadOnlyDictionary<string, string> Routes);
