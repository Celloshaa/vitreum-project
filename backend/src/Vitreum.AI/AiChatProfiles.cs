using System.Collections.Concurrent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using OpenAI;

namespace Vitreum.AI;

public static class AiChatActions
{
    public const string OwnerDecision = "ownerDecision";
    public const string ConsolidationReview = "consolidationReview";
    public const string DmDraft = "dmDraft";
    public const string CommentDecision = "commentDecision";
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
    public static AiChatProfile Default(string model) =>
        new(
            "default",
            model,
            new AiChatInputCapabilities(Text: true, Images: false, MaxImages: null),
            new AiChatOutputCapabilities(Text: true, StructuredJson: false),
            ContextWindowTokens: null);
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

internal sealed class AiChatClientFactory : IAiChatClientFactory
{
    private const string DefaultProfileName = "default";
    private readonly AiRuntimeOptions _options;
    private readonly OpenAIClient _openAiClient;
    private readonly IDistributedCache _cache;
    private readonly VitreumAiExecutionContextAccessor _context;
    private readonly AiCacheTraceAccessor _cacheTrace;
    private readonly VstV1Meter _meter;
    private readonly AiUsageRecorder _recorder;
    private readonly ConcurrentDictionary<string, Lazy<ResolvedAiChatClient>> _clients =
        new(StringComparer.OrdinalIgnoreCase);

    public AiChatClientFactory(
        AiRuntimeOptions options,
        OpenAIClient openAiClient,
        IDistributedCache cache,
        VitreumAiExecutionContextAccessor context,
        AiCacheTraceAccessor cacheTrace,
        VstV1Meter meter,
        AiUsageRecorder recorder)
    {
        _options = options;
        _openAiClient = openAiClient;
        _cache = cache;
        _context = context;
        _cacheTrace = cacheTrace;
        _meter = meter;
        _recorder = recorder;

        Catalog = BuildCatalog(options);
    }

    internal AiChatCatalog Catalog { get; }

    public ResolvedAiChatClient DefaultClient => GetClient(DefaultProfileName);

    public ResolvedAiChatClient Resolve(string action, AiChatRequirements? requirements = null)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("AI chat action is required.", nameof(action));
        }

        requirements ??= new AiChatRequirements();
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
        var provider = _openAiClient
            .GetChatClient(profile.Model)
            .AsIChatClient();
        var cached = new VitreumDistributedCachingChatClient(
            provider,
            _cache,
            _context,
            _cacheTrace,
            profile.Model);
        var metered = new MeteredChatClient(
            cached,
            _context,
            _cacheTrace,
            _meter,
            _recorder,
            profile.Model);
        return new ResolvedAiChatClient(profile, metered);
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
            throw new AiChatCapabilityException(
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
            profiles[DefaultProfileName] = AiChatProfile.Default(options.ChatModel);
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
