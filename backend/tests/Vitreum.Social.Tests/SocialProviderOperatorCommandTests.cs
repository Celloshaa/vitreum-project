using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class SocialProviderOperatorCommandTests
{
    private const string OutputPath = "/tmp/vitreum-operator-test-output.json";
    private const string ProfileJson = """{"id":"profile-1","name":"Vitreum","description":null,"color":null,"timezone":"UTC","externalId":null,"isDefault":true,"createdBy":"operator","contentRetention":"all","effectiveContentRetention":"standard","maxOutboundCallsPerHour":null,"maxDailyCallSpendUsd":null,"maxForwardedMinutesPerDay":null,"createdAt":"2026-12-11T00:00:00Z","updatedAt":"2026-12-11T00:00:00Z"}""";
    private const string EmptyPage = """{"data":[],"pagination":{"nextCursor":null,"hasMore":false}}""";
    private const string WebhookJson = """{"id":"hook","name":"Instagram ingress","url":"https://vitreum.example/ingress","events":["message.received"],"isActive":true,"hasSecret":true,"payloadVersion":2,"customHeaderNames":["X-Owner"],"disabledResourceGroups":[],"profileIds":["profile"],"accountIds":["account"],"lastFiredAt":null,"failureCount":0,"disabledAt":null,"disabledReason":null}""";
    private const string OAuthAppJson = """{"id":"app-1","platform":"instagram","label":"Vitreum Instagram","clientId":"client-1","metaAppId":null,"hasSlackSigningSecret":false,"scopeAreas":["posting","messaging"],"status":"unchecked","lastCheckedAt":null,"lastError":null,"accountCount":0,"redirectUri":"https://connect.vitreum.example/oauth/callback","callbackOnConnectDomain":true,"webhook":null,"sharedWebhookUrl":null,"slackEvents":null,"createdAt":"2026-12-10T00:00:00Z"}""";
    private const string DomainJson = """{"id":"domain-1","hostname":"connect.vitreum.example","zone":"vitreum.example","status":"pending","connectEnabled":false,"ownershipVerified":false,"records":[{"type":"CNAME","name":"connect.vitreum.example","host":"connect","value":"connect.zernio.com"}],"activatedAt":null,"createdAt":"2026-12-10T00:00:00Z"}""";
    private const string SettingsJson = """{"welcomeScreen":{"showByDefault":false,"brandName":"Vitreum","logoUrl":null,"theme":{"heading":"Connect","cornerRadius":8}}}""";
    private const string AutomationV1 = """{"id":"automation","kind":"event","name":"Failure recovery","status":"paused","version":"v1","createdAt":"2026-12-15T00:00:00Z","updatedAt":"2026-12-15T00:00:00Z","trigger":{"type":"event"},"lastCheckAt":null,"nextCheckAt":null}""";
    private const string AutomationV2 = """{"id":"automation","kind":"event","name":"Updated recovery","status":"paused","version":"v2","createdAt":"2026-12-15T00:00:00Z","updatedAt":"2026-12-15T00:00:00Z","trigger":{"type":"event"},"lastCheckAt":null,"nextCheckAt":null}""";

    [Fact]
    public void OperatorParserIsClosedAndRequiresExplicitWriteConfirmation()
    {
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse([]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(["unknown", "--output", OutputPath]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(["getWebhookCredentials", "--id", "hook"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["getConnectionSettings", "--output", OutputPath, "--confirm-write"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["deleteOAuthApp", "--output", OutputPath, "--id", "app-1"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["deleteOAuthApp", "--output", OutputPath, "--id", "app-1", "--confirm-write", "--idempotency-key", "key"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["getConnectionSettings", "--output", OutputPath, "--id", "extra"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["createWebhookRedelivery", "--output", OutputPath, "--id", "hook", "--idempotency-key", "key", "--confirm-write"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["createWebhookRedelivery", "--output", OutputPath, "--id", "hook", "--delivery-id", "delivery",
             "--idempotency-key", "key", "--confirm-write", "--id", "duplicate"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["updateAutomation", "--output", OutputPath, "--id", "automation", "--confirm-write", "--expected-version", "v1",
             "--input", "input.json", "--confirm-write"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["updateAutomation", "--output", OutputPath, "--id", "automation", "--confirm-write", "--expected-version", "v1",
             "--input", "input.json", "--unknown", "value"]));
        Assert.Throws<ArgumentException>(() => SocialProviderOperatorCommand.Parse(
            ["getWebhook", "--output", OutputPath, "--id", "bad\nid"]));

        var read = SocialProviderOperatorCommand.Parse(["getWebhook", "--output", OutputPath, "--id", "hook/a"]);
        Assert.Equal("getWebhook", read.Operation);
        Assert.Equal("hook/a", read.ResourceId);
        Assert.False(read.ConfirmWrite);
        var write = SocialProviderOperatorCommand.Parse(
            ["createWebhookRedelivery", "--output", OutputPath, "--id", "hook/a", "--delivery-id", "delivery/b",
             "--idempotency-key", "stable-key", "--confirm-write"]);
        Assert.Equal("delivery/b", write.DeliveryId);
        Assert.Equal("stable-key", write.IdempotencyKey);
        Assert.True(write.ConfirmWrite);
        var update = SocialProviderOperatorCommand.Parse(
            ["updateAutomation", "--output", OutputPath, "--id", "automation", "--confirm-write", "--expected-version", "v1",
             "--input", "input.json"]);
        Assert.Equal("v1", update.ExpectedVersion);
        Assert.Equal("input.json", update.InputPath);
    }

    [Fact]
    public void OperatorCommandExecutesEveryWiredGatewayOperation()
    {
        var fixture = CreateFixture();
        var cases = new List<OperatorCase>
        {
            new("getConnectionSettings", null, null, null, null, null, null, SettingsJson, HttpStatusCode.OK, "GET", "/connections/settings"),
            new("getProfile", "profile-1", null, null, null, null, null, ProfileJson, HttpStatusCode.OK, "GET", "/profiles/profile-1"),
            new("listProfiles", null, null, null, null, """{"page":{"cursor":"c","size":10},"filter":{"name":"Workspace","externalId":"tenant-1","includeOverLimit":true,"includeAccounts":true,"includeQueues":true}}""", null, EmptyPage, HttpStatusCode.OK, "GET", "/profiles?"),
            new("getOAuthApp", "app-1", null, null, null, null, null, OAuthAppJson, HttpStatusCode.OK, "GET", "/connections/oauth-apps/app-1"),
            new("listOAuthApps", null, null, null, null, """{"cursor":"c","size":7}""", null, """{"data":[],"pagination":{"nextCursor":null,"hasMore":false},"meta":{"platforms":[]}}""", HttpStatusCode.OK, "GET", "/connections/oauth-apps?"),
            new("getConnectionDomain", "domain-1", null, null, null, null, null, DomainJson, HttpStatusCode.OK, "GET", "/connections/domains/domain-1"),
            new("getWebhook", "hook", null, null, null, null, null, WebhookJson, HttpStatusCode.OK, "GET", "/webhooks/hook"),
            new("listWebhooks", null, null, null, null, """{"cursor":"c","size":5}""", null, EmptyPage, HttpStatusCode.OK, "GET", "/webhooks?"),
            new("getWebhookCredentials", "hook/a", null, null, null, null, null, """{"secret":"test-only-signing-key","customHeaders":{"X-Owner":"test-only-header"}}""", HttpStatusCode.OK, "GET", "/webhooks/hook%2Fa/credentials"),
            new("listWebhookDeliveries", "hook", null, null, null, """{"page":{"cursor":"c","size":10}}""", null, EmptyPage, HttpStatusCode.OK, "GET", "/webhooks/hook/deliveries?"),
            new("listTeamWebhookDeliveries", null, null, null, null, """{"page":{"cursor":"c","size":10}}""", null, EmptyPage, HttpStatusCode.OK, "GET", "/webhook-deliveries?"),
            new("getAutomationSettings", null, null, null, null, null, null, """{"commentLinkTrackingEnabled":true}""", HttpStatusCode.OK, "GET", "/automations/settings"),
            new("getAutomationCatalog", null, null, null, null, null, null, """{"schema":{"type":"object"},"triggers":[]}""", HttpStatusCode.OK, "GET", "/automations/catalog"),
            new("getAutomationTemplate", "comment-keyword-dm", null, null, null, null, null, """{"id":"comment-keyword-dm","name":"Comment","description":"Instagram comment","publisher":{"type":"zernio"},"visibility":"public","version":1,"areas":[],"inputs":[],"automations":[],"installs":0,"share":null}""", HttpStatusCode.OK, "GET", "/automations/templates/comment-keyword-dm"),
            new("listAutomationTemplates", null, null, null, null, """{"page":{"cursor":"c","size":10},"providerTemplates":true}""", null, EmptyPage, HttpStatusCode.OK, "GET", "/automations/templates?"),
            new("getAutomationDryRunSample", "automation", null, null, null, null, null, """{"kind":"comment","sample":{"description":"Keyword comment","event":{"text":"price"}}}""", HttpStatusCode.OK, "GET", "/automations/automation/dry-runs/sample"),
            new("createConnectionDomain", null, null, null, null, """{"hostname":"connect.vitreum.example"}""", null, DomainJson, HttpStatusCode.Created, "POST", "/connections/domains"),
            new("updateConnectionDomain", "domain-1", null, null, null, """{"connectEnabled":true}""", null, DomainJson, HttpStatusCode.OK, "PATCH", "/connections/domains/domain-1"),
            new("deleteConnectionDomain", "domain-1", null, null, null, null, null, "", HttpStatusCode.NoContent, "DELETE", "/connections/domains/domain-1"),
            new("createConnectionDomainCheck", "domain-1", null, null, null, null, null, DomainJson, HttpStatusCode.OK, "POST", "/connections/domains/domain-1/checks"),
            new("createOAuthApp", null, null, null, null, """{"label":"Vitreum Instagram","platform":"instagram","clientId":"client-1","clientSecret":"secret-1","scopeAreas":["posting","messaging"],"callbackOnConnectDomain":true}""", null, OAuthAppJson, HttpStatusCode.Created, "POST", "/connections/oauth-apps"),
            new("updateOAuthApp", "app-1", null, null, null, """{"label":"Vitreum"}""", null, OAuthAppJson, HttpStatusCode.OK, "PATCH", "/connections/oauth-apps/app-1"),
            new("deleteOAuthApp", "app-1", null, null, null, null, null, "", HttpStatusCode.NoContent, "DELETE", "/connections/oauth-apps/app-1"),
            new("createOAuthAppCheck", "app-1", null, null, null, null, null, OAuthAppJson, HttpStatusCode.OK, "POST", "/connections/oauth-apps/app-1/checks"),
            new("updateProfile", "profile-1", null, null, null, """{"name":"Updated"}""", null, ProfileJson, HttpStatusCode.OK, "PATCH", "/profiles/profile-1"),
            new("createWebhook", null, "stable-key", null, null, """{"name":"Instagram ingress","url":"https://vitreum.example/ingress","secret":"test-only-signing-key","events":["message.received"],"isActive":true,"customHeaders":{"X-Owner":"test-only-header"},"disabledResourceGroups":[],"profileIds":["profile"],"accountIds":["account"]}""", null, """{"id":"hook","name":"Instagram ingress","url":"https://vitreum.example/ingress","events":["message.received"],"isActive":true,"hasSecret":true,"secret":"test-only-signing-key","payloadVersion":2,"customHeaderNames":["X-Owner"],"disabledResourceGroups":[],"profileIds":["profile"],"accountIds":["account"],"lastFiredAt":null,"failureCount":0,"disabledAt":null,"disabledReason":null}""", HttpStatusCode.Created, "POST", "/webhooks"),
            new("updateWebhook", "hook", null, null, null, """{"isActive":false,"accountIds":["account"]}""", null, WebhookJson, HttpStatusCode.OK, "PATCH", "/webhooks/hook"),
            new("deleteWebhook", "hook", null, null, null, null, null, """{"id":"hook","deleted":true}""", HttpStatusCode.OK, "DELETE", "/webhooks/hook"),
            new("createWebhookTest", "hook", null, null, null, null, null, """{"webhookId":"hook","event":"webhook.test","delivered":false,"errorMessage":null,"statusCode":200}""", HttpStatusCode.OK, "POST", "/webhooks/hook/tests"),
            new("createWebhookRedelivery", "hook/a", "repair-key", "delivery/b", null, null, null, """{"deliveryId":"new-delivery","eventId":"original-event"}""", HttpStatusCode.Created, "POST", "/webhooks/hook%2Fa/deliveries/delivery%2Fb/redeliveries"),
            new("updateAutomationSettings", null, null, null, null, """{"commentLinkTrackingEnabled":false}""", null, """{"commentLinkTrackingEnabled":false}""", HttpStatusCode.OK, "PATCH", "/automations/settings"),
            new("createAccountLeadForm", "instagram-account", "form-key", null, null, """{"request":{"platform":"meta","name":"Instagram enquiries","privacyPolicyUrl":"https://example.test/privacy","pageId":"123","questions":[{"type":"EMAIL","key":"email","inline_context":"Work email"}]},"stage":false}""", null, """{"id":"form-1","name":"Instagram enquiries","platform":"meta","pageId":"123","adAccountId":null}""", HttpStatusCode.Created, "POST", "/accounts/instagram-account/lead-forms?stage=false"),
            new("createLeadFormTestLead", "form-1", "lead-key", null, null, """{"accountId":"instagram-account","fieldData":[{"name":"email","values":["qa@example.test"]}]}""", null, """{"id":"test-lead","formId":"form-1"}""", HttpStatusCode.Created, "POST", "/lead-forms/form-1/test-leads"),
            new("createAutomationDryRun", "automation", null, null, null, """{"event":{"text":"price"}}""", null, """{"decision":{"wouldRun":false,"reason":"paused","matched":[],"plannedSteps":[]}}""", HttpStatusCode.OK, "POST", "/automations/automation/dry-runs"),
            new("startAutomationRun", "automation", "run-key", null, null, """{"conversationId":"thread"}""", null, """{"runId":"run","automationId":"automation","warnings":[{"code":"outside_messaging_window","message":"Wait for the user","lastIncomingAt":null}]}""", HttpStatusCode.OK, "POST", "/automations/automation/run"),
            new("updateAutomation", "automation", null, null, "v1", """{"name":"Updated recovery"}""", null, AutomationV2, HttpStatusCode.OK, "PATCH", "/automations/automation"),
            new("deleteAccount", "account", "disconnect-key", null, null, """{"purge":true}""", null, """{"id":"disconnect-job","type":"account_disconnect","status":"queued","progress":{"done":0,"total":1},"result":null,"errors":[]}""", HttpStatusCode.Accepted, "DELETE", "/accounts/account?purge=true"),
            new("purgeConversations", null, "purge-key", null, null, """{"confirm":true,"profileId":"profile","accountId":"account"}""", null, """{"purged":true,"accountsPurged":1,"deletedConversations":2,"deletedMessages":3}""", HttpStatusCode.OK, "POST", "/conversations/purge"),
            new("updateWorkspaceInboxSync", "workspace", null, null, null, """{"enabled":false}""", null, """{"workspaceId":"workspace","enabled":false}""", HttpStatusCode.OK, "PATCH", "/workspaces/workspace/inbox-sync"),
            new("validatePostJob", null, "validate-key", null, null, """{"csv":"post_content,platforms,profiles,is_draft\nHello,instagram,QA,true\n"}""", null, """{"id":"job-1","type":"post_bulk_validation","status":"queued","progress":{"done":0,"total":1},"result":null,"errors":[]}""", HttpStatusCode.Accepted, "POST", "/post-jobs/validations")
        };

        var covered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            Assert.True(covered.Add(c.Operation), $"Duplicate case {c.Operation}");
            if (c.Operation == "updateAutomation") fixture.Handler.Enqueue(HttpStatusCode.OK, AutomationV1);
            fixture.Handler.Enqueue(c.Status, c.ResponseJson);
            var before = fixture.Handler.Requests.Count;
            var invocation = ParseCall(c);
            var result = SocialProviderOperatorCommand.Execute(fixture.Gateway, invocation, c.Input);
            Assert.Equal(c.Operation, result.Operation);
            Assert.Equal("succeeded", result.State);

            var captured = fixture.Handler.Requests;
            if (c.Operation == "updateAutomation")
            {
                Assert.Equal(before + 2, captured.Count);
                Assert.Equal(HttpMethod.Get, captured[before].Method);
                Assert.EndsWith("/automations/automation", captured[before].Url, StringComparison.Ordinal);
                Assert.Equal("v1", captured[before + 1].ExpectedVersion);
            }
            else
            {
                Assert.Equal(before + 1, captured.Count);
            }
            var request = captured[^1];
            Assert.Equal(new HttpMethod(c.Method), request.Method);
            Assert.Contains(c.PathFragment, request.Url, StringComparison.Ordinal);
            if (c.IdempotencyKey is not null)
                Assert.Equal(c.IdempotencyKey, request.IdempotencyKey);
            if (c.Operation == "getWebhookCredentials")
                Assert.Null(request.Body);
        }

        Assert.Equal(40, covered.Count);
        Assert.Equal(cases.Select(c => c.Operation).Order(StringComparer.Ordinal), covered.Order(StringComparer.Ordinal));
        Assert.Equal(40, cases.Count);
    }

    [Fact]
    public async Task OperatorRunWritesNewPrivateOutputFileAndNeverOverwrites()
    {
        var ct = TestContext.Current.CancellationToken;
        var directory = Path.Combine(Path.GetTempPath(), $"vitreum-operator-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var fixture = CreateFixture();
            fixture.Handler.Enqueue(HttpStatusCode.OK, SettingsJson);
            var services = new ServiceCollection().AddSingleton(fixture.Gateway).BuildServiceProvider();
            var output = Path.Combine(directory, "connection-settings.json");
            Assert.Equal(0, await SocialProviderOperatorCommand.RunAsync(services,
                ["getConnectionSettings", "--output", output], ct));
            Assert.True(File.Exists(output));
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(output));
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(output, ct));
            Assert.Equal("getConnectionSettings", document.RootElement.GetProperty("operation").GetString());
            Assert.True(document.RootElement.GetProperty("data").GetProperty("welcomeScreen").GetProperty("showByDefault").GetBoolean() == false);

            var marker = "do-not-overwrite";
            await File.WriteAllTextAsync(output, marker, ct);
            Assert.Equal(2, await SocialProviderOperatorCommand.RunAsync(services,
                ["getConnectionSettings", "--output", output], ct));
            Assert.Equal(marker, await File.ReadAllTextAsync(output, ct));

            var errorOutput = Path.Combine(directory, "provider-error.json");
            fixture.Handler.Enqueue(HttpStatusCode.Unauthorized, """{"error":"unauthorized"}""");
            Assert.Equal(1, await SocialProviderOperatorCommand.RunAsync(services,
                ["getConnectionSettings", "--output", errorOutput], ct));
            Assert.False(File.Exists(errorOutput));

            Assert.Equal(2, await SocialProviderOperatorCommand.RunAsync(services,
                ["unknown-operation", "--output", Path.Combine(directory, "invalid.json")], ct));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static OperatorInvocation ParseCall(OperatorCase c)
    {
        var args = new List<string> { c.Operation, "--output", OutputPath };
        if (c.Id is not null) { args.Add("--id"); args.Add(c.Id); }
        if (c.IdempotencyKey is not null) { args.Add("--idempotency-key"); args.Add(c.IdempotencyKey); }
        if (c.DeliveryId is not null) { args.Add("--delivery-id"); args.Add(c.DeliveryId); }
        if (c.ExpectedVersion is not null) { args.Add("--expected-version"); args.Add(c.ExpectedVersion); }
        if (c.Input is not null) { args.Add("--input"); args.Add("input.json"); }
        if (c.IsWrite) args.Add("--confirm-write");
        return SocialProviderOperatorCommand.Parse(args.ToArray());
    }

    private sealed record OperatorCase(string Operation, string? Id, string? IdempotencyKey, string? DeliveryId,
        string? ExpectedVersion, string? Input, string? Unused, string ResponseJson, HttpStatusCode Status,
        string Method, string PathFragment)
    {
        public bool IsWrite => Method is not "GET";
    }

    private static Fixture CreateFixture()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ZERNIO_API_KEY"] = "test-key",
            ["ZERNIO_API_BASE"] = "https://api.zernio.com/v2"
        }).Build();
        var contract = ZernioV2Contract.FromConfiguration(configuration);
        var handler = new RecordingHandler();
        var client = new ZernioV2Client(new StubHttpClientFactory(handler), contract);
        return new Fixture(new ZernioRestV2Gateway(client, contract), handler);
    }

    private sealed record Fixture(ZernioRestV2Gateway Gateway, RecordingHandler Handler);

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new();
        internal List<CapturedRequest> Requests { get; } = [];

        internal void Enqueue(HttpStatusCode statusCode, string json)
        {
            _responses.Enqueue(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Capture(request, cancellationToken).GetAwaiter().GetResult();
            return _responses.Count > 0 ? _responses.Dequeue()
                : throw new InvalidOperationException("No fake Zernio response was queued.");
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Capture(request, cancellationToken);
            return _responses.Count > 0 ? _responses.Dequeue()
                : throw new InvalidOperationException("No fake Zernio response was queued.");
        }

        private async Task Capture(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(request.Method, request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null,
                body,
                request.Headers.TryGetValues("If-Match", out var versions) ? versions.Single() : null));
        }
    }

    private sealed record CapturedRequest(HttpMethod Method, string Url, string? Authorization, string? IdempotencyKey,
        string? Body, string? ExpectedVersion);
}
