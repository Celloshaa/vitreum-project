using System.Runtime.CompilerServices;
using System.Text.Json;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;
using ChatCompletionOptions = OpenAI.Chat.ChatCompletionOptions;

namespace Vitreum.AI;

// Candidate configuration/telemetry only. Selection, exhaustion, cancellation and streaming commitment belong to MEAI.
internal static class AiChatRouting
{
    internal const string ProviderProperty = "vitreum.provider";
    internal const string ModelProperty = "vitreum.model";
    internal const string CostProperty = "vitreum.cost";

    internal static OpenAIClientOptions ClientOptions(Uri endpoint, TimeSpan? networkTimeout = null) =>
        new() { Endpoint = endpoint, RetryPolicy = new ClientRetryPolicy(0), NetworkTimeout = networkTimeout };

    internal static OpenAIClient CloudflareClient(string accountId, string apiToken,
        TimeSpan? networkTimeout = null, HttpMessageHandler? transport = null)
    {
        var http = new HttpClient(new CloudflareChatRequestHandler
        {
            InnerHandler = transport ?? new HttpClientHandler()
        });
        var options = ClientOptions(new Uri($"https://api.cloudflare.com/client/v4/accounts/{accountId}/ai/v1"), networkTimeout);
        options.Transport = new HttpClientPipelineTransport(http);
        return new OpenAIClient(new ApiKeyCredential(apiToken), options);
    }

    internal static IChatClient Create(IReadOnlyList<AiChatProfile> candidates, Func<AiChatProfile, IChatClient> createClient)
    {
        ValidateCandidates(candidates);
        var clients = candidates.Select(candidate => Configure(createClient(candidate), candidate)).ToArray();
#pragma warning disable MEAI001 // Owner-approved installed native router; no custom selection/retry/deadline loop.
        return new OrderedFailoverChatClient(clients) { MaximumAttemptsPerRequest = clients.Length };
#pragma warning restore MEAI001
    }

    internal static void ValidateCandidates(IReadOnlyList<AiChatProfile> candidates)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var identities = new HashSet<(string Provider, string Model, string? Tier, string? Account)>();
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate.Name) || string.IsNullOrWhiteSpace(candidate.Model) ||
                !AiRuntimeOptions.IsSupportedProvider(candidate.Provider) || !names.Add(candidate.Name) ||
                !identities.Add((candidate.Provider, candidate.Model, candidate.ServiceTier, candidate.CloudflareAccountId)) ||
                (candidate.CloudflareAccountId is null) != (candidate.CloudflareApiTokenFile is null) ||
                candidate.CloudflareAccountId is not null && candidate.Provider != AiRuntimeOptions.CloudflareProvider ||
                candidate.ProviderEndpoints.Any(string.IsNullOrWhiteSpace) ||
                candidate.Provider != AiRuntimeOptions.OpenRouterProvider && (candidate.ProviderEndpoints.Count > 0 || candidate.FallbackModels.Count > 0) ||
                candidate.ServiceTier is not (null or "flex" or "default") ||
                candidate.NetworkTimeout is { } timeout && timeout <= TimeSpan.Zero)
            {
                throw new InvalidOperationException("Chat candidates require unique names/provider-model-tier-account identities, paired Cloudflare account/credential-file settings, and valid provider/model/tier/timeout configuration.");
            }
        }
    }

    internal static void ValidateRequest(IReadOnlyList<ChatMessage> messages, ChatOptions? options)
    {
        if (options?.MaxOutputTokens is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxOutputTokens must be positive when supplied.");
        }

        // Same native serializer/type metadata as MEAI's OpenAI adapter, before the ordered boundary.
        // Cyclic tool results/arguments must fail here, never once for every billable candidate.
        foreach (var message in messages)
        {
            ArgumentNullException.ThrowIfNull(message);
            foreach (var content in message.Contents)
            {
                ArgumentNullException.ThrowIfNull(content);
                if (content is FunctionCallContent call)
                {
                    var arguments = JsonSerializer.SerializeToUtf8Bytes(call.Arguments,
                        AIJsonUtilities.DefaultOptions.GetTypeInfo(typeof(IDictionary<string, object?>)));
                    _ = OpenAI.Chat.ChatToolCall.CreateFunctionToolCall(call.CallId, call.Name, BinaryData.FromBytes(arguments));
                }
                if (content is FunctionResultContent functionResult)
                {
                    _ = new OpenAI.Chat.ToolChatMessage(functionResult.CallId, string.Empty);
                }
                if (content is FunctionResultContent { Result: not null and not string } result)
                {
                    try
                    {
                        _ = JsonSerializer.Serialize(result.Result, AIJsonUtilities.DefaultOptions.GetTypeInfo(typeof(object)));
                    }
                    catch (NotSupportedException)
                    {
                        // The installed native adapter skips this case; preserve its contract.
                    }
                }
            }
        }

        if (options?.ResponseFormat is ChatResponseFormatJson { Schema: { } schema })
        {
            _ = schema.GetRawText();
        }

        foreach (var tool in options?.Tools?.OfType<AIFunctionDeclaration>() ?? [])
        {
            _ = OpenAI.Chat.ChatTool.CreateFunctionTool(tool.Name, tool.Description,
                BinaryData.FromString(tool.JsonSchema.GetRawText()));
        }
    }

    internal static AiChatProfile[] OwnerCandidates()
    {
        static AiChatProfile Candidate(string name, string model, bool images, string provider = AiRuntimeOptions.OpenRouterProvider,
            ReasoningEffort? reasoning = null, string? tier = null) =>
            new(name, model, new(true, images, null), new(true, true), null)
            { Provider = provider, ReasoningEffort = reasoning, ServiceTier = tier };

        return
        [
            Candidate("deepseek-flex", "deepseek/deepseek-v4.1-flash-20261214", true, tier: "flex") with
            { ContextWindowTokens = 1_048_576, ProviderEndpoints = ["fireworks/flex"] },
            Candidate("deepseek-standard", "deepseek/deepseek-v4.1-flash-20261214", true, tier: "default") with
            { ContextWindowTokens = 1_048_576, ProviderEndpoints = ["morph/fp8"] },
            Candidate("intellect", "prime-intellect/intellect-4:free", false),
            Candidate("glm", "z-ai/glm-5.3:free", false),
            Candidate("ultra", "nvidia/nemotron-3-ultra-550b-a55b:free", false),
            Candidate("super-vl", "nvidia/nemotron-3.5-super-vl:free", true),
            Candidate("particle", "particle-ai/particle-1:free", true),
            Candidate("gemma-31b", "google/gemma-4-31b-it:free", true),
            Candidate("nano-omni", "nvidia/nemotron-3-nano-omni-30b-a3b-reasoning:free", true),
            Candidate("gemma-26b", "google/gemma-4-26b-a4b-it:free", true),
            Candidate("flint", "recursive/flint-v1.1:free", false),
            Candidate("lightning", "nvidia/nemotron-3.5-lightning:free", false),
            Candidate("lfm", "liquid/lfm-3-1.7b:free", false)
        ];
    }

    internal static AiChatProfile[] GroupFreeCandidates(IReadOnlyList<AiChatProfile> candidates)
    {
        var result = new List<AiChatProfile>();
        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            if (candidate.Provider != AiRuntimeOptions.OpenRouterProvider ||
                !candidate.Model.EndsWith(":free", StringComparison.Ordinal) || candidate.ProviderEndpoints.Count != 0)
            {
                result.Add(candidate);
                continue;
            }

            var models = new List<string> { candidate.Model };
            while (index + 1 < candidates.Count && candidates[index + 1] is var next &&
                next.Provider == AiRuntimeOptions.OpenRouterProvider && next.Model.EndsWith(":free", StringComparison.Ordinal) &&
                next.ProviderEndpoints.Count == 0 && next.ReasoningEffort == candidate.ReasoningEffort &&
                next.ServiceTier == candidate.ServiceTier && next.NetworkTimeout == candidate.NetworkTimeout)
            {
                models.Add(next.Model);
                index++;
            }

            result.Add(candidate with { FallbackModels = models });
        }

        return result.ToArray();
    }

    internal static IChatClient Configure(IChatClient client, AiChatProfile candidate) =>
        new ChatClientBuilder(client)
            .Use(async (messages, options, inner, ct) =>
            {
                var response = await inner.GetResponseAsync(messages, options, ct).ConfigureAwait(false);
                // Required text/tool output contract only; semantic/style validation and tool execution stay outside.
                // MEAI 11.0.1 does not validate successful responses. OpenRouter zero-completion insurance
                // concerns billing (zero tokens/error finish), not a 2-token stop with no usable output.
                if (!response.Messages.SelectMany(message => message.Contents).Any(content =>
                    content is FunctionCallContent || content is TextContent text && !string.IsNullOrWhiteSpace(text.Text)))
                {
                    throw new JsonException("The chat candidate returned neither text nor a function call.");
                }
                response.AdditionalProperties ??= [];
                response.AdditionalProperties[ProviderProperty] = candidate.Provider;
                response.AdditionalProperties[ModelProperty] = response.ModelId ?? candidate.Model;
                return response;
            }, (messages, options, inner, ct) => ObserveStream(messages, options, inner, candidate, ct))
            .ConfigureOptions(options =>
            {
                options.ModelId = candidate.Model;
                options.Reasoning = candidate.ReasoningEffort is { } effort ? new ReasoningOptions { Effort = effort } : null;
                // Fresh SDK options per invocation; never reuse caller/provider raw options across candidates.
                options.RawRepresentationFactory = _ => CreateNativeOptions(candidate);
            })
            .UseOpenTelemetry()
            .Build();

    private static ChatCompletionOptions CreateNativeOptions(AiChatProfile candidate)
    {
        var options = new ChatCompletionOptions();
#pragma warning disable SCME0001 // OpenAI 2.15.0's native extension-field API.
        if (candidate.ServiceTier is { } tier)
        {
            options.Patch.Set("$.service_tier"u8, tier);
        }

        if (candidate.ProviderEndpoints.Count > 0)
        {
            options.Patch.Set("$.provider.order"u8, BinaryData.FromObjectAsJson(candidate.ProviderEndpoints));
            options.Patch.Set("$.provider.only"u8, BinaryData.FromObjectAsJson(candidate.ProviderEndpoints));
            options.Patch.Set("$.provider.allow_fallbacks"u8, false);
        }
        else if (candidate.Provider == AiRuntimeOptions.OpenRouterProvider && candidate.Model.EndsWith(":free", StringComparison.Ordinal))
        {
            // OpenRouter-native routing, not MEAI latency selection. No probes or guessed thresholds.
            options.Patch.Set("$.provider.sort.by"u8, "latency");
            options.Patch.Set("$.provider.sort.partition"u8, "none");
            if (candidate.FallbackModels.Count > 0)
            {
                options.Patch.Set("$.models"u8, BinaryData.FromObjectAsJson(candidate.FallbackModels));
            }
        }
#pragma warning restore SCME0001

        return options;
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> ObserveStream(
        IEnumerable<ChatMessage> messages, ChatOptions? options, IChatClient client, AiChatProfile candidate,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var update in client.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            update.AdditionalProperties ??= [];
            update.AdditionalProperties[ProviderProperty] = candidate.Provider;
            update.AdditionalProperties[ModelProperty] = update.ModelId ?? candidate.Model;
            yield return update;
        }
    }
}
