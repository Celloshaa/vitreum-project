using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using OpenAI;
using Xunit;

namespace Vitreum.AI.Tests;

public sealed class AiChatRoutingTests
{
    private static readonly string[] VisionOrder = ["deepseek-flex", "deepseek-standard", "super-vl", "particle", "gemma-31b", "nano-omni", "gemma-26b"];
    private static readonly string[] FireworksFlexEndpoints = ["fireworks/flex"];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CloudflareAccountsAdvanceOnceOnNativeFailureAndRestartAtAccountTwo(int failedAccounts)
    {
        var first = AiChatProfile.Default("@cf/qwen/qwen3.8-27b") with
        {
            Name = "cloudflare-two", CloudflareAccountId = "account-two",
            CloudflareApiTokenFile = "unused-test-file", Input = new(true, true, null), Output = new(true, true)
        };
        var second = first with { Name = "cloudflare-one", CloudflareAccountId = "account-one" };
        var tail = AiChatRouting.OwnerCandidates().First(candidate => candidate.Model.EndsWith(":free", StringComparison.Ordinal));
        var candidates = new[] { first, second, tail };
        var calls = new List<string>();
        using var router = AiChatRouting.Create(candidates, candidate =>
        {
            var handler = new Handler(async (request, ct) =>
            {
                calls.Add(candidate.Name);
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                Assert.Equal(candidate.Model, json.RootElement.GetProperty("model").GetString());
                Assert.False(json.RootElement.TryGetProperty("reasoning_effort", out _));
                if (candidate.CloudflareAccountId is { } account)
                {
                    Assert.Contains($"/accounts/{account}/ai/v1/chat/completions", request.RequestUri!.AbsoluteUri);
                    Assert.False(json.RootElement.GetProperty("chat_template_kwargs").GetProperty("enable_thinking").GetBoolean());
                }
                var index = Array.IndexOf(candidates, candidate);
                return index < failedAccounts ? Error(index == 0 ? 429 : 503) : Success();
            });
            var sdk = candidate.CloudflareAccountId is { } account
                ? AiChatRouting.CloudflareClient(account, "test-only", transport: handler)
                : new OpenAIClient(new ApiKeyCredential("test-only"), new OpenAIClientOptions
                {
                    Endpoint = new Uri("https://example.invalid/v1/"), RetryPolicy = new ClientRetryPolicy(0),
                    Transport = new HttpClientPipelineTransport(new HttpClient(handler))
                });
            return sdk.GetChatClient(candidate.Model).AsIChatClient();
        });
        for (var turn = 0; turn < 2; turn++)
        {
            Assert.Equal("سلام", (await router.GetResponseAsync([new(ChatRole.User, "سلام")],
                cancellationToken: TestContext.Current.CancellationToken)).Text);
        }
        Assert.Equal(Enumerable.Range(0, 2).SelectMany(_ => candidates.Take(failedAccounts + 1).Select(c => c.Name)), calls);
        Assert.Throws<InvalidOperationException>(() => AiChatRouting.ValidateCandidates([first, second with { CloudflareAccountId = first.CloudflareAccountId }]));
        Assert.Throws<InvalidOperationException>(() => AiChatRouting.ValidateCandidates([first with { CloudflareApiTokenFile = null }]));
    }

    [Fact]
    public async Task RequiredEmptyOutputAdvancesButToolCallsAndNonemptySemanticFailuresDoNot()
    {
        foreach (var kind in new[] { "empty", "whitespace", "tool", "nonempty" })
        {
            var calls = 0;
            using var router = AiChatRouting.Create(TwoCandidates(), candidate => new Client(_ =>
            {
                calls++;
                var response = candidate.Name == "second" ? new ChatResponse(new ChatMessage(ChatRole.Assistant, "fallback"))
                    : kind == "tool" ? new ChatResponse(new ChatMessage(ChatRole.Assistant,
                        [new FunctionCallContent("call", "complete_result", new Dictionary<string, object?>())]))
                    : new ChatResponse(new ChatMessage(ChatRole.Assistant, kind == "nonempty" ? "{}" : kind == "whitespace" ? " \n" : ""));
                return Task.FromResult(response);
            }));
            var result = await router.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(kind is "empty" or "whitespace" ? 2 : 1, calls);
            if (kind is "empty" or "whitespace") Assert.Equal("fallback", result.Text);
            if (kind == "tool") Assert.IsType<FunctionCallContent>(Assert.Single(result.Messages[0].Contents));
            if (kind == "nonempty") Assert.Equal("{}", result.Text);
        }
    }

    [Fact]
    public async Task FreePoolUsesOpenRouterNativeLatencySelectionWithoutProviderLocks()
    {
        var catalog = AiChatRouting.OwnerCandidates();
        var grouped = AiChatRouting.GroupFreeCandidates(catalog);
        Assert.Equal(3, grouped.Length);
        Assert.Equal(catalog.Skip(2).Select(profile => profile.Model), grouped[2].FallbackModels);
        var vision = AiChatRouting.GroupFreeCandidates(catalog.Where(profile => profile.Input.Images).ToArray());
        Assert.Equal(catalog.Skip(2).Where(profile => profile.Input.Images).Select(profile => profile.Model), vision[2].FallbackModels);
        using var http = new HttpClient(new Handler(async (request, ct) =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = json.RootElement;
            Assert.False(root.TryGetProperty("service_tier", out _));
            Assert.Equal(grouped[2].FallbackModels, root.GetProperty("models").EnumerateArray().Select(value => value.GetString()));
            var provider = root.GetProperty("provider");
            Assert.Equal("latency", provider.GetProperty("sort").GetProperty("by").GetString());
            Assert.Equal("none", provider.GetProperty("sort").GetProperty("partition").GetString());
            Assert.False(provider.TryGetProperty("only", out _));
            Assert.False(provider.TryGetProperty("allow_fallbacks", out _));
            return Success();
        }));
        var sdk = Sdk(http);
        using var client = AiChatRouting.Configure(sdk.GetChatClient(grouped[2].Model).AsIChatClient(), grouped[2]);
        var response = await client.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("test-model", response.AdditionalProperties![AiChatRouting.ModelProperty]);
    }

    [Fact]
    public async Task NativeSdkPinsFireworksFlexAtRequestLevel()
    {
        var runtime = new AiRuntimeOptions(AiRuntimeOptions.OpenRouterProvider,
            "test-account", "test-token", "deepseek/deepseek-v4.1-flash-20261214", "baai/bge-m3", 1024, "test-speech");
        var calls = 0;
        using var http = new HttpClient(new Handler(async (request, ct) =>
        {
            calls++;
            Assert.Equal("https://openrouter.ai/api/v1/chat/completions",
                request.RequestUri!.AbsoluteUri);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("flex", json.RootElement.GetProperty("service_tier").GetString());
            var provider = json.RootElement.GetProperty("provider");
            Assert.Equal(FireworksFlexEndpoints, provider.GetProperty("only").EnumerateArray().Select(value => value.GetString()));
            Assert.Equal(provider.GetProperty("only").GetRawText(), provider.GetProperty("order").GetRawText());
            Assert.False(provider.GetProperty("allow_fallbacks").GetBoolean());
            return Success();
        }));
        var sdkOptions = AiChatRouting.ClientOptions(runtime.OpenRouterEndpoint);
        sdkOptions.Transport = new HttpClientPipelineTransport(http);
        var sdk = new OpenAIClient(new ApiKeyCredential("test-only"), sdkOptions);
        using var router = AiChatRouting.Create(AiChatRouting.OwnerCandidates().Take(1).ToArray(),
            candidate => sdk.GetChatClient(candidate.Model).AsIChatClient());
        Assert.Equal("سلام", (await router.GetResponseAsync([new(ChatRole.User, "سلام")],
            cancellationToken: TestContext.Current.CancellationToken)).Text);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task NativeSdkUsesFlexStandardFreeOnceAndRestartsAtPrimaryWithIsolatedOptions()
    {
        var candidates = AiChatRouting.OwnerCandidates().Take(3).ToArray();
        var calls = new List<(string Model, string? Tier, string? Reasoning)>();
        using var http = new HttpClient(new Handler(async (request, ct) =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = json.RootElement;
            Assert.Contains(root.GetProperty("messages").EnumerateArray(), message =>
                message.GetProperty("role").GetString() is "system" or "developer" &&
                message.GetProperty("content").GetString() == "Use only supplied evidence.");
            var tier = root.TryGetProperty("service_tier", out var tierValue) ? tierValue.GetString() : null;
            var provider = root.GetProperty("provider");
            if (tier is not null)
            {
                Assert.False(provider.GetProperty("allow_fallbacks").GetBoolean());
                Assert.Equal(tier == "flex" ? "fireworks/flex" : "morph/fp8", provider.GetProperty("only")[0].GetString());
            }
            else
            {
                Assert.False(provider.TryGetProperty("only", out _));
                Assert.False(provider.TryGetProperty("order", out _));
                Assert.Equal("latency", provider.GetProperty("sort").GetProperty("by").GetString());
            }
            calls.Add((root.GetProperty("model").GetString()!, tier,
                root.TryGetProperty("reasoning_effort", out var reasoning) ? reasoning.GetString() : null));
            return tier is null ? Success() : Error(tier == "flex" ? 429 : 503);
        }));
        var sdk = Sdk(http);
        using var router = AiChatRouting.Create(candidates, profile => sdk.GetChatClient(profile.Model).AsIChatClient());
        var original = new ChatOptions
        {
            Instructions = "Use only supplied evidence.",
            Reasoning = new ReasoningOptions { Effort = ReasoningEffort.High }
        };
        for (var request = 0; request < 2; request++)
        {
            var response = await router.GetResponseAsync([new(ChatRole.User, "سلام")], original, TestContext.Current.CancellationToken);
            Assert.Equal("سلام", response.Text);
            Assert.Equal(AiRuntimeOptions.OpenRouterProvider, response.AdditionalProperties![AiChatRouting.ProviderProperty]);
        }

        Assert.Equal(ReasoningEffort.High, original.Reasoning!.Effort);
        Assert.Equal(6, calls.Count);
        Assert.Equal(new[] { "flex", "default", null, "flex", "default", null }, calls.Select(call => call.Tier));
        Assert.All(calls, call => Assert.Null(call.Reasoning));
        Assert.All(calls.Where(call => call.Tier is null), call => Assert.Equal("prime-intellect/intellect-4:free", call.Model));
    }

    [Fact]
    public async Task SlowResponseReleasedBeforeNativeTimeoutSucceedsWithoutFailover()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completion = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var http = new HttpClient(new Handler((_, ct) =>
        {
            calls++;
            entered.SetResult();
            return completion.Task.WaitAsync(ct);
        }));
        var sdk = Sdk(http);
        using var router = AiChatRouting.Create(TwoCandidates(), profile => sdk.GetChatClient(profile.Model).AsIChatClient());
        var response = router.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(response.IsCompleted);
        Assert.Equal(1, calls);
        completion.SetResult(Success());
        Assert.Equal("سلام", (await response).Text);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(402)]
    [InlineData(429)]
    [InlineData(503)]
    [InlineData(500)]
    public async Task NativeProviderFailureAdvancesWithoutSdkRetry(int status)
    {
        var calls = 0;
        using var http = new HttpClient(new Handler((_, _) => Task.FromResult(++calls == 1 ? Error(status) : Success())));
        var sdk = Sdk(http);
        using var router = AiChatRouting.Create(TwoCandidates(), profile => sdk.GetChatClient(profile.Model).AsIChatClient());
        Assert.Equal("سلام", (await router.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken)).Text);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task TransportTimeoutBeforeOutputAdvancesButCallerCancellationDoesNot()
    {
        var calls = 0;
        using var http = new HttpClient(new Handler((_, _) => ++calls == 1
            ? Task.FromException<HttpResponseMessage>(new TaskCanceledException("Native transport timeout", new TimeoutException()))
            : Task.FromResult(Success())));
        var sdk = Sdk(http);
        using var router = AiChatRouting.Create(TwoCandidates(), profile => sdk.GetChatClient(profile.Model).AsIChatClient());
        await router.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, calls);

        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        calls = 0;
        using var cancelledHttp = new HttpClient(new Handler((_, ct) =>
        {
            calls++;
            caller.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(Success());
        }));
        var cancelledSdk = Sdk(cancelledHttp);
        using var cancelledRouter = AiChatRouting.Create(TwoCandidates(), profile => cancelledSdk.GetChatClient(profile.Model).AsIChatClient());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledRouter.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: caller.Token));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeStreamingCommitsFirstUpdateAndNeverSwitchesAfterIt(bool commit)
    {
        var fallbackCalls = 0;
        using var router = AiChatRouting.Create(TwoCandidates(), candidate => candidate.Name == "first"
            ? new Client(stream: ct => FailingStream(commit, ct))
            : new Client(stream: ct => SuccessfulStream(() => fallbackCalls++, ct)));
        var received = new List<string>();
        async Task Consume()
        {
            await foreach (var update in router.GetStreamingResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken))
            {
                received.Add(update.Text);
            }
        }

        if (commit)
        {
            await Assert.ThrowsAsync<TimeoutException>(Consume);
            Assert.Collection(received, text => Assert.Equal("شروع", text));
            Assert.Equal(0, fallbackCalls);
        }
        else
        {
            await Consume();
            Assert.Collection(received, text => Assert.Equal("سلام", text));
            Assert.Equal(1, fallbackCalls);
        }
    }

    [Fact]
    public async Task LedgerFailureAfterSuccessCannotReenterRouterAndInvalidRequestNeverEntersIt()
    {
        var calls = 0;
        using var router = AiChatRouting.Create(TwoCandidates(), _ => new Client(response: _ =>
        {
            calls++;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "سلام")));
        }));
        var context = new VitreumAiExecutionContextAccessor();
        var store = new Store { FailUpdates = true };
        using var execution = context.Begin(VitreumAiExecutionContext.System(Guid.NewGuid(), "test.routing", AiLogicalModels.ChatPrimary));
        using var metered = new MeteredChatClient(router, context, new VstV1Meter(),
            new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance), "ordered");
        await Assert.ThrowsAsync<InvalidOperationException>(() => metered.GetResponseAsync([new(ChatRole.User, "سلام")], cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => metered.GetResponseAsync(
            [new(ChatRole.User, "سلام")], new ChatOptions { MaxOutputTokens = 0 }, TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
        Assert.Equal(1, store.Begins);
    }

    [Fact]
    public void OwnerRegistryPreservesVisionOrderAndNativeTimeoutIsUnsetUnlessSupplied()
    {
        var candidates = AiChatRouting.OwnerCandidates();
        Assert.Equal(VisionOrder,
            candidates.Where(candidate => candidate.Input.Images).Select(candidate => candidate.Name));
        Assert.All(candidates, candidate => Assert.Null(candidate.NetworkTimeout));
        Assert.Null(AiChatRouting.ClientOptions(new Uri("https://example.invalid/v1/")).NetworkTimeout);
        Assert.Throws<InvalidOperationException>(() => AiChatRouting.ValidateCandidates([candidates[0], candidates[0]]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SpeechUsesOnlyFishAfterCloudflareFailureAndNeverRetries(bool fishFails)
    {
        var models = new List<string>();
        using var cloudflare = new HttpClient(new Handler((_, _) => Task.FromResult(Error(503))));
        using var audio = new HttpClient(new Handler(async (request, ct) =>
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            Assert.Contains("fish-audio/transcribe-2-pro:free", body, StringComparison.Ordinal);
            models.Add("fish-audio/transcribe-2-pro:free");
            Assert.Contains("audio.wav", body, StringComparison.Ordinal);
            return fishFails && models.Count == 1 ? Error(429) : new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("{\"text\":\"سلام، برای مشاوره پیام دادم\"}", Encoding.UTF8, "application/json") };
        }));
        var context = new VitreumAiExecutionContextAccessor();
        var store = new Store();
        var options = new AiRuntimeOptions(AiRuntimeOptions.OpenRouterProvider, "account", "test-only", "chat", "baai/bge-m3", 1024, "@cf/openai/whisper-large-v3-turbo");
        var service = new CloudflareWorkersTranscriptionService(options, context, new VstV1Meter(),
            new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance), cloudflare, Sdk(audio));
        using var execution = context.Begin(VitreumAiExecutionContext.System(Guid.NewGuid(), "test.speech", AiLogicalModels.TranscriptionPrimary));
        if (fishFails)
            await Assert.ThrowsAsync<ClientResultException>(() => service.TranscribeAsync(new("RIFF0000WAVE"u8.ToArray(), "audio/wav"), TestContext.Current.CancellationToken));
        else
            Assert.Equal("سلام، برای مشاوره پیام دادم", await service.TranscribeAsync(new("RIFF0000WAVE"u8.ToArray(), "audio/wav"), TestContext.Current.CancellationToken));
        Assert.Single(models);
        Assert.Equal("fish-audio/transcribe-2-pro:free", models[0]);
        Assert.Equal(2, store.Begins);
    }

    private static AiChatProfile[] TwoCandidates() =>
    [AiChatProfile.Default("first") with { Name = "first", Provider = AiRuntimeOptions.OpenRouterProvider },
     AiChatProfile.Default("second") with { Name = "second", Provider = AiRuntimeOptions.OpenRouterProvider }];

    [Fact]
    public async Task MissingOpenRouterCredentialStopsBeforeAnOpenRouterAttempt()
    {
        using var cloudflare = new HttpClient(new Handler((_, _) => Task.FromResult(Error(503))));
        var context = new VitreumAiExecutionContextAccessor();
        var store = new Store();
        var options = new AiRuntimeOptions(AiRuntimeOptions.OpenRouterProvider, "account", "test-only", "chat", "baai/bge-m3", 1024, "whisper");
        var service = new CloudflareWorkersTranscriptionService(options, context, new VstV1Meter(),
            new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance), cloudflare);
        using var execution = context.Begin(VitreumAiExecutionContext.System(Guid.NewGuid(), "test.audio.key", AiLogicalModels.TranscriptionPrimary));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.TranscribeAsync(
            new("RIFF0000WAVE"u8.ToArray(), "audio/wav"), TestContext.Current.CancellationToken));
        Assert.Contains("OpenRouter credential", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, store.Begins);
    }

    [Fact]
    public async Task SpeechAdvanceUsesEachConfiguredCloudflareAccountThenFish()
    {
        var calls = new List<string>();
        using var cloudflare = new HttpClient(new Handler((request, _) =>
        {
            calls.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(Error(503));
        }));
        using var audio = new HttpClient(new Handler(async (request, ct) =>
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            Assert.Contains("fish-audio/transcribe-2-pro:free", body, StringComparison.Ordinal);
            calls.Add("fish");
            return new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("{\"text\":\"سلام\"}", Encoding.UTF8, "application/json") };
        }));
        var context = new VitreumAiExecutionContextAccessor();
        var store = new Store();
        // The token file is resolved only when present; write a temporary private token for the second account.
        var tokenFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tokenFile, "token-two", TestContext.Current.CancellationToken);
            var options = new AiRuntimeOptions(AiRuntimeOptions.OpenRouterProvider, "account-one", "token-one", "chat", "baai/bge-m3", 1024, "whisper")
            {
                OpenRouterApiKey = "test-only",
                ChatCandidates =
                [
                    AiChatProfile.Default("cloudflare-two", AiRuntimeOptions.CloudflareProvider) with
                    {
                        CloudflareAccountId = "account-two", CloudflareApiTokenFile = tokenFile
                    }
                ]
            };
            var service = new CloudflareWorkersTranscriptionService(options, context, new VstV1Meter(),
                new AiUsageRecorder(store, NullLogger<AiUsageRecorder>.Instance), cloudflare, Sdk(audio));
            using var execution = context.Begin(VitreumAiExecutionContext.System(Guid.NewGuid(), "test.audio.accounts", AiLogicalModels.TranscriptionPrimary));
            Assert.Equal("سلام", await service.TranscribeAsync(new("RIFF0000WAVE"u8.ToArray(), "audio/wav"), TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(tokenFile);
        }

        Assert.Equal(["account-one", "account-two", "fish"], calls.Select(item => item.Contains("account-one") ? "account-one" : item.Contains("account-two") ? "account-two" : item));
        Assert.Equal(3, store.Begins);
    }

    [Fact]
    public void CyclicToolPayloadFailsPreflightOutsideCandidateBoundary()
    {
        var value = new Dictionary<string, object?>();
        value["cycle"] = value;
        Assert.Throws<JsonException>(() => AiChatRouting.ValidateRequest(
            [new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call", "tool", value)])], null));
        Assert.Throws<JsonException>(() => AiChatRouting.ValidateRequest(
            [new ChatMessage(ChatRole.Tool, [new FunctionResultContent("call", value)])], null));
    }

    private static OpenAIClient Sdk(HttpClient http) => new(new ApiKeyCredential("test-only"), new OpenAIClientOptions
    { Endpoint = new Uri("https://example.invalid/v1/"), RetryPolicy = new ClientRetryPolicy(0), Transport = new HttpClientPipelineTransport(http) });

    private static HttpResponseMessage Success() => new(HttpStatusCode.OK)
    { Content = new StringContent("{\"id\":\"test\",\"object\":\"chat.completion\",\"created\":0,\"model\":\"test-model\",\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"سلام\"},\"finish_reason\":\"stop\"}]}", Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Error(int status) => new((HttpStatusCode)status)
    { Content = new StringContent("{\"error\":{\"message\":\"provider unavailable\",\"type\":\"provider_error\"}}", Encoding.UTF8, "application/json") };

    private static async IAsyncEnumerable<ChatResponseUpdate> FailingStream(bool commit, [EnumeratorCancellation] CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await Task.CompletedTask;
        if (commit) yield return new(ChatRole.Assistant, "شروع");
        throw new TimeoutException("native transport timeout");
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> SuccessfulStream(Action entered, [EnumeratorCancellation] CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        entered();
        await Task.CompletedTask;
        yield return new(ChatRole.Assistant, "سلام");
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    private sealed class Client(Func<CancellationToken, Task<ChatResponse>>? response = null,
        Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>? stream = null) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => response!(cancellationToken);
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => stream!(cancellationToken);
        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed class Store : IAiUsageLedgerStore
    {
        private readonly Dictionary<Guid, AiUsageLedger> _ledgers = [];
        public int Begins { get; private set; }
        public bool FailUpdates { get; init; }
        public Task<Guid> BeginAsync(VitreumAiExecutionContext context, AiModality modality, long? vstInputUnits, long? audioInputMilliseconds, CancellationToken cancellationToken)
        {
            Begins++;
            var id = Guid.NewGuid();
            _ledgers[id] = new(id, context, modality, vstInputUnits, audioInputMilliseconds, DateTimeOffset.UtcNow);
            return Task.FromResult(id);
        }
        public Task UpdateAsync(Guid invocationId, Action<AiUsageLedger> update, CancellationToken cancellationToken)
        {
            if (FailUpdates) throw new InvalidOperationException("ledger unavailable");
            update(_ledgers[invocationId]);
            return Task.CompletedTask;
        }
    }
}
