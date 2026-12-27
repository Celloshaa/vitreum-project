using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class VitreumBrowserCdpViewerTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task AwaitLoginSurfaceClicksLandingLoginEntryAndAcceptsForm()
    {
        var viewer = new ScriptedCdpViewer
        {
            OnEvaluate = expression =>
            {
                if (ReferenceEquals(expression, VitreumBrowserCdpViewer.LoginSurfaceWaitScript))
                {
                    return Json(new
                    {
                        href = "https://www.instagram.com/accounts/login/",
                        ready = "complete",
                        login = false,
                        code = false,
                        entry = true,
                    });
                }

                if (ReferenceEquals(expression, VitreumBrowserCdpViewer.LandingLoginButtonScript))
                {
                    return Json(new { x = 120.5, y = 340.25 });
                }

                if (ReferenceEquals(expression, VitreumBrowserCdpViewer.LoginFormWaitScript))
                {
                    return Json(new { login = true, code = false });
                }

                return null;
            },
        };

        await viewer.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, viewer.Commands.Count);
        Assert.All(viewer.Commands, command => Assert.Equal("Input.dispatchMouseEvent", command.Method));
        Assert.Equal("mousePressed", Assert.IsType<string>(viewer.Commands[0].Parameters!["type"]));
        Assert.Equal("mouseReleased", Assert.IsType<string>(viewer.Commands[1].Parameters!["type"]));
        Assert.Equal("left", Assert.IsType<string>(viewer.Commands[0].Parameters!["button"]));
        Assert.Equal(1, Assert.IsType<int>(viewer.Commands[0].Parameters!["clickCount"]));
        Assert.Equal(120.5, Convert.ToDouble(viewer.Commands[0].Parameters!["x"], CultureInfo.InvariantCulture));
        Assert.Equal(340.25, Convert.ToDouble(viewer.Commands[0].Parameters!["y"], CultureInfo.InvariantCulture));
        Assert.Equal(340.25, Convert.ToDouble(viewer.Commands[1].Parameters!["y"], CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task AwaitLoginSurfaceAcceptsDirectFormAndExistingInstagramSession()
    {
        var direct = new ScriptedCdpViewer
        {
            OnEvaluate = _ => Json(new
            {
                href = "https://www.instagram.com/accounts/login/?next=/",
                ready = "complete",
                login = true,
                code = false,
                entry = false,
            }),
        };
        await direct.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(direct.Commands);

        var session = new ScriptedCdpViewer
        {
            OnEvaluate = _ => Json(new
            {
                href = "https://www.instagram.com/",
                ready = "complete",
                login = false,
                code = false,
                entry = false,
            }),
        };
        await session.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(session.Commands);
    }

    [Fact]
    public async Task AwaitLoginSurfaceRejectsIncompleteWrongHostAndMissingForm()
    {
        var incomplete = new ScriptedCdpViewer
        {
            OnEvaluate = _ => Json(new
            {
                href = "https://www.instagram.com/accounts/login/",
                ready = "loading",
                login = true,
            }),
        };
        var incompleteError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => incomplete.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("navigation_timeout", incompleteError.Code);
        Assert.Equal(503, incompleteError.Status);

        var oauth = new ScriptedCdpViewer
        {
            OnEvaluate = _ => Json(new
            {
                href = "https://www.instagram.com/oauth/authorize/",
                ready = "complete",
                login = true,
            }),
        };
        var oauthError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => oauth.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("navigation_timeout", oauthError.Code);

        var missingForm = new ScriptedCdpViewer
        {
            OnEvaluate = expression =>
            {
                if (ReferenceEquals(expression, VitreumBrowserCdpViewer.LoginSurfaceWaitScript))
                {
                    return Json(new
                    {
                        href = "https://www.instagram.com/accounts/login/",
                        ready = "complete",
                        login = false,
                        code = false,
                        entry = true,
                    });
                }

                if (ReferenceEquals(expression, VitreumBrowserCdpViewer.LandingLoginButtonScript))
                {
                    return Json(new { x = 10.0, y = 20.0 });
                }

                return Json(new { login = false, code = false });
            },
        };
        var formError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => missingForm.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("navigation_timeout", formError.Code);

        var timeout = new ScriptedCdpViewer
        {
            OnEvaluate = _ => throw new VitreumBrowserViewerException("cdp_timeout", "timed out", 503),
        };
        var timeoutError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => timeout.AwaitLoginSurfaceAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("navigation_timeout", timeoutError.Code);
    }

    [Fact]
    public async Task CookiesFallbackAndIdentityUsesFirstCookieAndVerifiedApiMatch()
    {
        var viewer = new ScriptedCdpViewer();
        viewer.OnCommand = (method, _) =>
        {
            if (method == "Network.getAllCookies")
            {
                throw new VitreumBrowserViewerException("cdp_error", "failed", 503);
            }

            if (method == "Storage.getCookies")
            {
                return Json(new
                {
                    cookies = new object[]
                    {
                        new { name = "sessionid", value = "session-value", domain = ".instagram.com", path = "/" },
                        new { name = "ds_user_id", value = "42", domain = ".instagram.com", path = "/" },
                    },
                });
            }

            throw new InvalidOperationException(method);
        };
        viewer.OnEvaluate = expression =>
        {
            Assert.Contains("/api/v1/users/42/info/", expression, StringComparison.Ordinal);
            return Json(new { instagramUserId = "42", username = "Alice", metaUserId = "meta-1" });
        };

        Assert.True(await viewer.HasInstagramSessionCookieAsync(cancellationToken: TestContext.Current.CancellationToken));
        var identity = await viewer.AuthenticatedIdentityAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(identity);
        Assert.Equal("42", identity!.InstagramUserId);
        Assert.Equal("Alice", identity.Username);
        Assert.Equal("meta-1", identity.MetaUserId);
        Assert.Contains(viewer.Commands, command => command.Method == "Storage.getCookies");

        var mismatched = new ScriptedCdpViewer
        {
            OnCommand = viewer.OnCommand,
            OnEvaluate = _ => Json(new { instagramUserId = "99", username = "Alice", metaUserId = "" }),
        };
        Assert.Null(await mismatched.AuthenticatedIdentityAsync(cancellationToken: TestContext.Current.CancellationToken));

        var firstCookieWins = new ScriptedCdpViewer
        {
            OnCommand = (method, _) => method == "Network.getAllCookies"
                ? Json(new
                {
                    cookies = new object[]
                    {
                        new { name = "sessionid", value = string.Empty, domain = ".instagram.com", path = "/" },
                        new { name = "sessionid", value = "second", domain = ".instagram.com", path = "/" },
                        new { name = "ds_user_id", value = "42", domain = ".instagram.com", path = "/" },
                    },
                })
                : throw new InvalidOperationException(method),
            OnEvaluate = _ => Json(new { instagramUserId = "42", username = "Alice", metaUserId = "" }),
        };
        Assert.Null(await firstCookieWins.AuthenticatedIdentityAsync(cancellationToken: TestContext.Current.CancellationToken));

        var evaluateFailure = new ScriptedCdpViewer
        {
            OnCommand = viewer.OnCommand,
            OnEvaluate = _ => throw new VitreumBrowserViewerException("cdp_timeout", "timeout", 503),
        };
        Assert.Null(await evaluateFailure.AuthenticatedIdentityAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ClearInstagramAuthRemovesOnlyInstagramCookiesAndClearsBothOrigins()
    {
        var viewer = new ScriptedCdpViewer
        {
            OnCommand = (method, parameters) =>
            {
                if (method == "Network.getAllCookies")
                {
                    return Json(new
                    {
                        cookies = new object[]
                        {
                            new { name = "sessionid", value = "v", domain = ".instagram.com", path = "/" },
                            new { name = "other", value = "v", domain = "example.com", path = "/" },
                        },
                    });
                }

                if (method is "Network.deleteCookies" or "Storage.clearDataForOrigin")
                {
                    return Json(new { });
                }

                throw new InvalidOperationException(method);
            },
        };

        await viewer.ClearInstagramAuthAsync(cancellationToken: TestContext.Current.CancellationToken);

        var deletes = viewer.Commands.Where(command => command.Method == "Network.deleteCookies").ToList();
        Assert.Single(deletes);
        Assert.Equal("sessionid", deletes[0].Parameters!["name"]);
        Assert.Equal(".instagram.com", deletes[0].Parameters!["domain"]);
        Assert.Equal("/", deletes[0].Parameters!["path"]);
        var clears = viewer.Commands.Where(command => command.Method == "Storage.clearDataForOrigin").ToList();
        Assert.Equal(2, clears.Count);
        Assert.Equal("https://www.instagram.com", clears[0].Parameters!["origin"]);
        Assert.Equal("all", clears[0].Parameters!["storageTypes"]);
        Assert.Equal("https://instagram.com", clears[1].Parameters!["origin"]);

        var failing = new ScriptedCdpViewer
        {
            OnCommand = (method, parameters) =>
            {
                if (method == "Storage.clearDataForOrigin")
                {
                    throw new VitreumBrowserViewerException("cdp_error", "failed", 503);
                }

                return ViewerCommand(method, parameters);
            },
        };
        await failing.ClearInstagramAuthAsync(strict: false, cancellationToken: TestContext.Current.CancellationToken);
        var strictError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => failing.ClearInstagramAuthAsync(strict: true, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("auth_clear_failed", strictError.Code);
        Assert.Equal(503, strictError.Status);
    }

    [Fact]
    public async Task CommandAttachesFlattenedSessionAndMapsErrorTimeoutAndInvalidReplies()
    {
        var connection = new FakeCdpConnection();
        var transport = new FakeCdpTransport
        {
            OnGet = (_, path) => path == "/json/version"
                ? "{\"webSocketDebuggerUrl\":\"ws://127.0.0.1:9222/devtools/browser/1\"}"
                : "[{\"type\":\"page\",\"id\":\"page-1\",\"url\":\"https://www.instagram.com/\"}]",
            OnConnect = _ => connection,
        };
        var clock = new ManualCdpClock();
        var viewer = new VitreumBrowserCdpViewer(
            port: 9222,
            timeout: TimeSpan.FromSeconds(6),
            transport: transport,
            clock: clock);

        connection.Responder = payload =>
        {
            var method = payload.GetProperty("method").GetString();
            var id = payload.GetProperty("id").GetInt32();
            return method switch
            {
                "Target.attachToTarget" => $"{{\"id\":{id},\"result\":{{\"sessionId\":\"session-1\"}}}}",
                "Runtime.evaluate" =>
                    $"{{\"id\":{id},\"result\":{{\"result\":{{\"type\":\"string\",\"value\":\"https://www.instagram.com/\"}}}}}}",
                _ => null,
            };
        };

        Assert.Equal("https://www.instagram.com/", await viewer.CurrentUrlAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(2, connection.Sent.Count);
        var attach = connection.Sent[0];
        Assert.Equal("Target.attachToTarget", attach.GetProperty("method").GetString());
        Assert.False(attach.TryGetProperty("sessionId", out _));
        Assert.Equal("page-1", attach.GetProperty("params").GetProperty("targetId").GetString());
        Assert.True(attach.GetProperty("params").GetProperty("flatten").GetBoolean());
        var evaluate = connection.Sent[1];
        Assert.Equal("Runtime.evaluate", evaluate.GetProperty("method").GetString());
        Assert.Equal("session-1", evaluate.GetProperty("sessionId").GetString());

        connection.Responder = payload =>
        {
            var method = payload.GetProperty("method").GetString();
            var id = payload.GetProperty("id").GetInt32();
            return method switch
            {
                "Target.attachToTarget" => $"{{\"id\":{id},\"result\":{{\"sessionId\":\"session-1\"}}}}",
                "Runtime.evaluate" => $"{{\"id\":{id},\"error\":{{\"message\":\"boom\"}}}}",
                _ => null,
            };
        };
        connection.Sent.Clear();
        await viewer.CloseAsync();
        var error = await Assert.ThrowsAsync<VitreumBrowserViewerException>(() => viewer.CurrentUrlAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("cdp_error", error.Code);
        Assert.Equal("boom", error.Message);

        connection.Responder = payload =>
        {
            var method = payload.GetProperty("method").GetString();
            var id = payload.GetProperty("id").GetInt32();
            return method switch
            {
                "Target.attachToTarget" => $"{{\"id\":{id},\"result\":{{\"sessionId\":\"session-1\"}}}}",
                "Runtime.evaluate" => "not-json",
                _ => null,
            };
        };
        await viewer.CloseAsync();
        var invalid = await Assert.ThrowsAsync<VitreumBrowserViewerException>(() => viewer.CurrentUrlAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("cdp_error", invalid.Code);
        Assert.Equal("Invalid browser response", invalid.Message);

        connection.Responder = payload =>
        {
            var method = payload.GetProperty("method").GetString();
            var id = payload.GetProperty("id").GetInt32();
            return method == "Target.attachToTarget"
                ? $"{{\"id\":{id},\"result\":{{\"sessionId\":\"session-1\"}}}}"
                : null;
        };
        connection.OnReceiveEmpty = () => clock.Advance(10);
        await viewer.CloseAsync();
        var timeout = await Assert.ThrowsAsync<VitreumBrowserViewerException>(() => viewer.CurrentUrlAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("cdp_timeout", timeout.Code);
        Assert.Equal("Timed out waiting for CDP command Runtime.evaluate", timeout.Message);
    }

    [Fact]
    public async Task AttachWithoutSessionMapsToSessionUnavailableAndMissingPageReportsPageMissing()
    {
        var connection = new FakeCdpConnection
        {
            Responder = payload =>
            {
                var id = payload.GetProperty("id").GetInt32();
                return $"{{\"id\":{id},\"result\":{{}}}}";
            },
        };
        var transport = new FakeCdpTransport
        {
            OnGet = (_, path) => path == "/json/version"
                ? "{\"webSocketDebuggerUrl\":\"ws://127.0.0.1:9222/devtools/browser/1\"}"
                : "[{\"type\":\"page\",\"id\":\"page-1\",\"url\":\"https://www.instagram.com/\"}]",
            OnConnect = _ => connection,
        };
        var viewer = new VitreumBrowserCdpViewer(port: 9222, transport: transport);
        var error = await Assert.ThrowsAsync<VitreumBrowserViewerException>(() => viewer.CurrentUrlAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("cdp_unavailable", error.Code);
        Assert.Equal("Browser page target session is unavailable", error.Message);

        var emptyTransport = new FakeCdpTransport
        {
            OnGet = (_, path) => path == "/json/version"
                ? "{\"webSocketDebuggerUrl\":\"ws://127.0.0.1:9222/devtools/browser/1\"}"
                : "[{\"type\":\"service_worker\",\"id\":\"sw-1\",\"url\":\"https://example.com/\"}]",
        };
        var missing = new VitreumBrowserCdpViewer(port: 9222, transport: emptyTransport);
        var missingError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => missing.TargetIdAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("page_missing", missingError.Code);
    }

    [Fact]
    public async Task WaitReadyRetriesWithDelayPrefersInstagramPageAndTimesOut()
    {
        var clock = new ManualCdpClock();
        var attempts = 0;
        var transport = new FakeCdpTransport
        {
            OnGet = (_, path) =>
            {
                if (path == "/json/version")
                {
                    attempts++;
                    if (attempts == 1)
                    {
                        throw new InvalidOperationException("starting");
                    }

                    return "{\"webSocketDebuggerUrl\":\"ws://127.0.0.1:9222/devtools/browser/1\"}";
                }

                return "[{\"type\":\"page\",\"id\":\"other\",\"url\":\"about:blank\"}," +
                    "{\"type\":\"page\",\"id\":\"insta\",\"url\":\"https://www.instagram.com/\"}]";
            },
        };
        var delays = new List<TimeSpan>();
        var viewer = new VitreumBrowserCdpViewer(
            port: 9222,
            readyTimeout: TimeSpan.FromSeconds(5),
            readyRetry: TimeSpan.FromMilliseconds(80),
            transport: transport,
            clock: clock,
            delay: (delay, _) =>
            {
                delays.Add(delay);
                clock.Advance(delay.TotalSeconds);
                return Task.CompletedTask;
            });

        await viewer.WaitReadyAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Single(delays);
        Assert.Equal(TimeSpan.FromMilliseconds(80), delays[0]);
        Assert.Equal("insta", await viewer.TargetIdAsync(cancellationToken: TestContext.Current.CancellationToken));

        var neverReady = new FakeCdpTransport
        {
            OnGet = (_, _) => throw new InvalidOperationException("not ready"),
        };
        var timeoutClock = new ManualCdpClock();
        var timeoutViewer = new VitreumBrowserCdpViewer(
            port: 9222,
            readyTimeout: TimeSpan.FromMilliseconds(100),
            readyRetry: TimeSpan.FromMilliseconds(80),
            transport: neverReady,
            clock: timeoutClock,
            delay: (delay, _) =>
            {
                timeoutClock.Advance(delay.TotalSeconds);
                return Task.CompletedTask;
            });
        var error = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => timeoutViewer.WaitReadyAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("cdp_not_ready", error.Code);
    }

    [Fact]
    public async Task ProjectionGatewaySendsPayloadsValidatesAndMapsErrors()
    {
        var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        var gateway = new VitreumBrowserProjectionGateway(
            http,
            "http://127.0.0.1:1812",
            "bridge-secret",
            TimeSpan.FromSeconds(12),
            TimeSpan.FromSeconds(24));

        handler.Responder = (path, body) => path switch
        {
            "/internal/start" => (HttpStatusCode.OK, "{\"projectionPath\":\"/vitreum-browser-projection/" + new string('a', 32) + "\"}"),
            "/internal/navigate" => (HttpStatusCode.OK, "{\"navigated\":true}"),
            "/internal/stop" => (HttpStatusCode.OK, "{\"stopped\":true}"),
            _ => (HttpStatusCode.NotFound, "{}"),
        };

        var projectionPath = await gateway.StartAsync(
            debuggingPort: 9222,
            targetId: "page-1",
            profileId: "profile-1",
            mode: "desktop",
            deviceProfile: null,
            correlationId: "corr-1",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("/vitreum-browser-projection/" + new string('a', 32), projectionPath);
        await gateway.NavigateAsync(projectionPath, "https://www.instagram.com/accounts/login/", cancellationToken: TestContext.Current.CancellationToken);
        await gateway.StopAsync(projectionPath, cancellationToken: TestContext.Current.CancellationToken);
        await gateway.StopAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(4, handler.Requests.Count);
        Assert.All(handler.Requests, request =>
        {
            Assert.Equal("bridge-secret", request.Secret);
            Assert.Equal("POST", request.Method);
        });
        using (var start = JsonDocument.Parse(handler.Requests[0].Body))
        {
            Assert.Equal(9222, start.RootElement.GetProperty("debuggingPort").GetInt32());
            Assert.Equal("page-1", start.RootElement.GetProperty("targetId").GetString());
            Assert.Equal("profile-1", start.RootElement.GetProperty("profileId").GetString());
            Assert.Equal("desktop", start.RootElement.GetProperty("mode").GetString());
            Assert.Equal("corr-1", start.RootElement.GetProperty("correlationId").GetString());
            Assert.False(start.RootElement.TryGetProperty("deviceProfile", out _));
        }

        using (var navigate = JsonDocument.Parse(handler.Requests[1].Body))
        {
            Assert.Equal(projectionPath, navigate.RootElement.GetProperty("projectionPath").GetString());
            Assert.Equal(
                "https://www.instagram.com/accounts/login/",
                navigate.RootElement.GetProperty("url").GetString());
        }

        using (var stop = JsonDocument.Parse(handler.Requests[2].Body))
        {
            Assert.Equal(projectionPath, stop.RootElement.GetProperty("projectionPath").GetString());
        }

        using (var stopAll = JsonDocument.Parse(handler.Requests[3].Body))
        {
            Assert.Empty(stopAll.RootElement.EnumerateObject());
        }

        handler.Responder = (_, _) => (HttpStatusCode.OK, "{\"projectionPath\":\"/wrong\"}");
        var invalidLease = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => gateway.StartAsync(9222, "page-1", "profile-1", "desktop", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("projection_unavailable", invalidLease.Code);

        handler.Responder = (_, _) => (HttpStatusCode.OK, "{\"navigated\":false}");
        var invalidNavigation = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => gateway.NavigateAsync(projectionPath, "https://www.instagram.com/", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("projection_unavailable", invalidNavigation.Code);

        handler.Responder = (_, _) => (HttpStatusCode.InternalServerError, "{}");
        var serverError = await Assert.ThrowsAsync<VitreumBrowserViewerException>(
            () => gateway.StopAsync(projectionPath, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("projection_unavailable", serverError.Code);
        Assert.Equal(503, serverError.Status);
    }

    private static JsonElement Json(object value)
    {
        return JsonSerializer.SerializeToElement(value, WebJson);
    }

    private static JsonElement ViewerCommand(
        string method,
        IReadOnlyDictionary<string, object?>? parameters)
    {
        if (method == "Network.getAllCookies")
        {
            return Json(new
            {
                cookies = new object[]
                {
                    new { name = "sessionid", value = "v", domain = ".instagram.com", path = "/" },
                },
            });
        }

        return Json(new { });
    }

    private sealed class ScriptedCdpViewer : VitreumBrowserCdpViewer
    {
        internal ScriptedCdpViewer()
            : base(0)
        {
        }

        internal Func<string, IReadOnlyDictionary<string, object?>?, JsonElement>? OnCommand { get; set; }

        internal Func<string, JsonElement?>? OnEvaluate { get; set; }

        internal List<(string Method, IReadOnlyDictionary<string, object?>? Parameters)> Commands { get; } = [];

        internal override Task<JsonElement> CommandAsync(
            string method,
            IReadOnlyDictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
        {
            Commands.Add((method, parameters));
            return Task.FromResult(
                OnCommand is not null ? OnCommand(method, parameters) : Json(new { }));
        }

        internal override Task<JsonElement?> EvaluateAsync(
            string expression,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(OnEvaluate?.Invoke(expression));
        }
    }

    private sealed class FakeCdpTransport : IVitreumBrowserCdpTransport
    {
        internal Func<int, string, string>? OnGet { get; set; }

        internal Func<string, IVitreumBrowserCdpConnection>? OnConnect { get; set; }

        public Task<string> GetStringAsync(
            int port,
            string path,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(OnGet!(port, path));
        }

        public Task<IVitreumBrowserCdpConnection> ConnectAsync(
            string webSocketUrl,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(OnConnect!.Invoke(webSocketUrl));
        }
    }

    private sealed class FakeCdpConnection : IVitreumBrowserCdpConnection
    {
        private readonly Queue<string> _replies = new();

        internal Func<JsonElement, string?>? Responder { get; set; }

        internal Action? OnReceiveEmpty { get; set; }

        internal List<JsonElement> Sent { get; } = [];

        public bool Connected { get; private set; } = true;

        public Task SendAsync(string payload, TimeSpan timeout, CancellationToken cancellationToken)
        {
            using var document = JsonDocument.Parse(payload);
            var message = document.RootElement.Clone();
            Sent.Add(message);
            var reply = Responder?.Invoke(message);
            if (reply is not null)
            {
                _replies.Enqueue(reply);
            }

            return Task.CompletedTask;
        }

        public Task<string?> ReceiveAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            if (_replies.Count > 0)
            {
                return Task.FromResult<string?>(_replies.Dequeue());
            }

            OnReceiveEmpty?.Invoke();
            return Task.FromResult<string?>(null);
        }

        public Task CloseAsync()
        {
            Connected = false;
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            Connected = false;
        }
    }

    private sealed class ManualCdpClock : IVitreumBrowserClock
    {
        public double MonotonicSeconds { get; private set; }

        internal void Advance(double seconds)
        {
            MonotonicSeconds += seconds;
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly List<(string Method, string Path, string Secret, string Body)> _requests = [];

        internal Func<string, string, (HttpStatusCode Status, string Body)>? Responder { get; set; }

        internal List<(string Method, string Path, string Secret, string Body)> Requests => _requests;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var secret = request.Headers.TryGetValues("X-Vitreum-Browser-Bridge-Secret", out var values)
                ? string.Join(",", values)
                : string.Empty;
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            _requests.Add((request.Method.Method, path, secret, body));
            var response = Responder?.Invoke(path, body) ?? (HttpStatusCode.NotFound, "{}");
            return new HttpResponseMessage(response.Status)
            {
                Content = new StringContent(response.Body, Encoding.UTF8, "application/json"),
            };
        }
    }
}
