using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Vitreum.Social;

internal sealed record VitreumBrowserObservedIdentity(
    string InstagramUserId,
    string Username,
    string MetaUserId);

internal interface IVitreumBrowserCdpConnection : IDisposable
{
    bool Connected { get; }

    Task SendAsync(string payload, TimeSpan timeout, CancellationToken cancellationToken);

    Task<string?> ReceiveAsync(TimeSpan timeout, CancellationToken cancellationToken);

    Task CloseAsync();
}

internal interface IVitreumBrowserCdpTransport
{
    Task<string> GetStringAsync(int port, string path, TimeSpan timeout, CancellationToken cancellationToken);

    Task<IVitreumBrowserCdpConnection> ConnectAsync(
        string webSocketUrl,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}

internal interface IVitreumBrowserCdpViewer
{
    Task WaitReadyAsync(CancellationToken cancellationToken = default);

    Task<string> TargetIdAsync(CancellationToken cancellationToken = default);

    Task AwaitLoginSurfaceAsync(CancellationToken cancellationToken = default);

    Task<string> CurrentUrlAsync(CancellationToken cancellationToken = default);

    Task<bool> HasInstagramSessionCookieAsync(CancellationToken cancellationToken = default);

    Task<bool> VisibleLoginFormAsync(CancellationToken cancellationToken = default);

    Task<bool> VisibleChallengeAsync(CancellationToken cancellationToken = default);

    Task<VitreumBrowserObservedIdentity?> AuthenticatedIdentityAsync(CancellationToken cancellationToken = default);

    Task ClearInstagramAuthAsync(bool strict = false, CancellationToken cancellationToken = default);

    Task CloseAsync();
}

internal sealed class VitreumBrowserCdpHttpTransport : IVitreumBrowserCdpTransport
{
    private static readonly HttpClient SharedHttp = new() { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<string> GetStringAsync(
        int port,
        string path,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        using var response = await SharedHttp
            .GetAsync($"http://127.0.0.1:{port}{path}", timeoutSource.Token)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(timeoutSource.Token).ConfigureAwait(false);
    }

    public async Task<IVitreumBrowserCdpConnection> ConnectAsync(
        string webSocketUrl,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            await socket.ConnectAsync(new Uri(webSocketUrl), timeoutSource.Token).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return new VitreumBrowserClientWebSocketConnection(socket);
    }

    private sealed class VitreumBrowserClientWebSocketConnection : IVitreumBrowserCdpConnection
    {
        private readonly ClientWebSocket _socket;
        private readonly byte[] _buffer = new byte[4096];

        public VitreumBrowserClientWebSocketConnection(ClientWebSocket socket)
        {
            _socket = socket;
        }

        public bool Connected => _socket.State == WebSocketState.Open;

        public async Task SendAsync(string payload, TimeSpan timeout, CancellationToken cancellationToken)
        {
            var bytes = Encoding.UTF8.GetBytes(payload);
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);
            await _socket.SendAsync(
                bytes.AsMemory(),
                WebSocketMessageType.Text,
                endOfMessage: true,
                timeoutSource.Token).ConfigureAwait(false);
        }

        public async Task<string?> ReceiveAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);
            try
            {
                using var message = new MemoryStream();
                while (true)
                {
                    var result = await _socket.ReceiveAsync(_buffer.AsMemory(), timeoutSource.Token)
                        .ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return string.Empty;
                    }

                    message.Write(_buffer, 0, result.Count);
                    if (result.EndOfMessage)
                    {
                        return Encoding.UTF8.GetString(message.ToArray());
                    }
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        public async Task CloseAsync()
        {
            try
            {
                if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    using var timeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await _socket.CloseOutputAsync(
                        WebSocketCloseStatus.NormalClosure,
                        statusDescription: string.Empty,
                        timeoutSource.Token).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _socket.Dispose();
            }
        }

        public void Dispose()
        {
            _socket.Dispose();
        }
    }
}

internal class VitreumBrowserCdpViewer : IVitreumBrowserCdpViewer, IDisposable
{
    internal const string LoginSurfaceScript = """
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const username = [...document.querySelectorAll(
    'input[name="username"],input[name="email"],input[autocomplete~="username"]'
  )].find(visible);
  const password = [...document.querySelectorAll('input[type="password"]')].find(visible);
  const code = [...document.querySelectorAll(
    'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
    'input[name="security_code"],input[inputmode="numeric"]'
  )].find(visible);
  const entry = [...document.querySelectorAll('button, [role="button"]')].find((el) => {
    if (!visible(el)) return false;
    const label = (el.innerText || el.getAttribute("aria-label") || "")
      .replace(/\s+/g, " ").trim().toLowerCase();
    return label === "log in";
  });
  return {
    href: location.href,
    ready: document.readyState,
    login: Boolean(username && password),
    code: Boolean(code),
    entry: Boolean(entry),
  };
})()
""";

    internal const string LoginSurfaceWaitScript = """
(() => new Promise((resolve) => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const inspect = () => {
    const username = [...document.querySelectorAll(
      'input[name="username"],input[name="email"],input[autocomplete~="username"]'
    )].find(visible);
    const password = [...document.querySelectorAll('input[type="password"]')].find(visible);
    const code = [...document.querySelectorAll(
      'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
      'input[name="security_code"],input[inputmode="numeric"]'
    )].find(visible);
    const entry = [...document.querySelectorAll('button, [role="button"]')].find((el) => {
      if (!visible(el)) return false;
      const label = (el.innerText || el.getAttribute("aria-label") || "")
        .replace(/\s+/g, " ").trim().toLowerCase();
      return label === "log in";
    });
    return {
      href: location.href,
      ready: document.readyState,
      instagram: location.hostname === "www.instagram.com",
      loginPath: location.pathname.startsWith("/accounts/login"),
      login: Boolean(username && password),
      code: Boolean(code),
      entry: Boolean(entry),
    };
  };
  let observer = null;
  const cleanup = () => {
    if (observer) observer.disconnect();
    document.removeEventListener("readystatechange", check);
  };
  const check = () => {
    const state = inspect();
    if (
      state.ready === "complete" && state.instagram &&
      (state.login || state.code || state.entry || !state.loginPath)
    ) {
      cleanup();
      resolve(state);
      return true;
    }
    return false;
  };
  observer = new MutationObserver(check);
  document.addEventListener("readystatechange", check);
  if (!check()) {
    observer.observe(document.documentElement || document, {
      childList: true,
      subtree: true,
      attributes: true,
    });
  }
}))()
""";

    internal const string LandingLoginButtonScript = """
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const button = [...document.querySelectorAll('button, [role="button"]')].find((el) => {
    if (!visible(el)) return false;
    const label = (el.innerText || el.getAttribute("aria-label") || "")
      .replace(/\s+/g, " ").trim().toLowerCase();
    return label === "log in";
  });
  if (!button) return null;
  const rect = button.getBoundingClientRect();
  return { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 };
})()
""";

    internal const string LoginFormWaitScript = """
(() => new Promise((resolve) => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const inspect = () => {
    const username = [...document.querySelectorAll(
      'input[name="username"],input[name="email"],input[autocomplete~="username"]'
    )].find(visible);
    const password = [...document.querySelectorAll('input[type="password"]')].find(visible);
    const code = [...document.querySelectorAll(
      'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
      'input[name="security_code"],input[inputmode="numeric"]'
    )].find(visible);
    return { login: Boolean(username && password), code: Boolean(code) };
  };
  let observer = null;
  const settle = () => {
    const state = inspect();
    if (!state.login && !state.code) return false;
    if (observer) observer.disconnect();
    resolve(state);
    return true;
  };
  observer = new MutationObserver(settle);
  if (!settle()) {
    observer.observe(document.documentElement, {
      childList: true,
      subtree: true,
      attributes: true,
    });
  }
})()
""";

    internal const string VisibleChallengeScript = """
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== 'hidden' && style.display !== 'none' &&
      rect.width > 0 && rect.height > 0;
  };
  const code = [...document.querySelectorAll(
    'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
    'input[name="security_code"],input[inputmode="numeric"]'
  )].find(visible);
  const captchaFrame = [...document.querySelectorAll(
    'iframe[src*="recaptcha" i],iframe[src*="hcaptcha" i],iframe[src*="arkose" i],' +
    'iframe[src*="funcaptcha" i],iframe[src*="challenges.cloudflare.com" i],' +
    'iframe[title*="captcha" i],iframe[title*="challenge" i]'
  )].some(visible);
  const captchaElement = [...document.querySelectorAll(
    '[class*="captcha" i],[id*="captcha" i],[data-testid*="captcha" i]'
  )].some(visible);
  const text = (document.body?.innerText || '').toLowerCase();
  const challengePhrases = [
    'check your whatsapp',
    'enter the code',
    'verification code',
    'security code',
    'confirmation code',
    'we sent a code',
    'confirm it’s you',
    "confirm it's you",
    'help us confirm',
    'captcha',
    'verify you are human',
    'verify that you are human',
    "i'm not a robot",
    'i’m not a robot',
    'complete the captcha',
    'enter the characters you see',
    'security check'
  ];
  return !!code || captchaFrame || captchaElement ||
    challengePhrases.some((phrase) => text.includes(phrase));
})()
""";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Dictionary<string, object?> EmptyParameters = new();
    private static readonly JsonElement EmptyObject = JsonSerializer.SerializeToElement(
        new Dictionary<string, object?>());

    private readonly int _port;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _readyTimeout;
    private readonly TimeSpan _readyRetry;
    private readonly IVitreumBrowserCdpTransport _transport;
    private readonly IVitreumBrowserClock _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _commandLock = new(1, 1);
    private bool _disposed;
    private long _sequence;
    private string? _browserWebSocketUrl;
    private string? _pageTargetId;
    private string? _sessionId;
    private IVitreumBrowserCdpConnection? _connection;

    internal VitreumBrowserCdpViewer(
        int port,
        TimeSpan? timeout = null,
        TimeSpan? readyTimeout = null,
        TimeSpan? readyRetry = null,
        IVitreumBrowserCdpTransport? transport = null,
        IVitreumBrowserClock? clock = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _port = port;
        _timeout = timeout ?? TimeSpan.FromSeconds(6);
        _readyTimeout = readyTimeout ?? TimeSpan.FromSeconds(12);
        _readyRetry = readyRetry ?? TimeSpan.FromSeconds(0.08);
        ValidatePositive(_timeout, "timeout");
        ValidatePositive(_readyTimeout, "ready_timeout");
        ValidatePositive(_readyRetry, "ready_retry");
        _transport = transport ?? new VitreumBrowserCdpHttpTransport();
        _clock = clock ?? new SystemVitreumBrowserClock();
        _delay = delay ?? ((delayValue, cancellationToken) => Task.Delay(delayValue, cancellationToken));
    }

    public async Task WaitReadyAsync(CancellationToken cancellationToken = default)
    {
        var deadline = _clock.MonotonicSeconds + _readyTimeout.TotalSeconds;
        while (_clock.MonotonicSeconds < deadline)
        {
            try
            {
                await DiscoverBrowserWebSocketUrlAsync(cancellationToken).ConfigureAwait(false);
                await DiscoverPageTargetAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                if (_clock.MonotonicSeconds >= deadline)
                {
                    break;
                }

                await _delay(_readyRetry, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new VitreumBrowserViewerException("cdp_not_ready", "Browser viewer did not become ready", 503);
    }

    public async Task<string> TargetIdAsync(CancellationToken cancellationToken = default)
    {
        return await DiscoverPageTargetAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AwaitLoginSurfaceAsync(CancellationToken cancellationToken = default)
    {
        JsonElement? observedSurface;
        try
        {
            observedSurface = await EvaluateAsync(LoginSurfaceWaitScript, cancellationToken).ConfigureAwait(false);
        }
        catch (VitreumBrowserViewerException exception) when (exception.Code == "cdp_timeout")
        {
            throw NavigationTimeout(exception);
        }

        var surface = observedSurface is { ValueKind: JsonValueKind.Object } observedElement
            ? observedElement
            : EmptyObject;
        var current = VitreumBrowserJson.GetString(surface, "href") ?? string.Empty;
        if (!(current.StartsWith("https://www.instagram.com/", StringComparison.Ordinal) &&
              !current.Contains("zernio.com", StringComparison.Ordinal) &&
              !current.Contains("/oauth/", StringComparison.Ordinal) &&
              string.Equals(VitreumBrowserJson.GetString(surface, "ready"), "complete", StringComparison.Ordinal)))
        {
            throw NavigationTimeout();
        }

        if (VitreumBrowserJson.GetBool(surface, "login") || VitreumBrowserJson.GetBool(surface, "code"))
        {
            return;
        }

        if (current.StartsWith("https://www.instagram.com/accounts/login", StringComparison.Ordinal))
        {
            if (VitreumBrowserJson.GetBool(surface, "entry") &&
                await ClickLandingLoginEntryAsync(cancellationToken).ConfigureAwait(false))
            {
                JsonElement? observedForm;
                try
                {
                    observedForm = await EvaluateAsync(LoginFormWaitScript, cancellationToken).ConfigureAwait(false);
                }
                catch (VitreumBrowserViewerException exception) when (exception.Code == "cdp_timeout")
                {
                    throw NavigationTimeout(exception);
                }

                if (observedForm is { ValueKind: JsonValueKind.Object } formElement &&
                    (VitreumBrowserJson.GetBool(formElement, "login") ||
                     VitreumBrowserJson.GetBool(formElement, "code")))
                {
                    return;
                }
            }

            throw NavigationTimeout();
        }
    }

    internal virtual async Task<JsonElement> CommandAsync(
        string method,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        await _commandLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _sequence++;
            var messageId = _sequence;
            var deadline = _clock.MonotonicSeconds + _timeout.TotalSeconds;
            try
            {
                var connection = await GetConnectionLockedAsync(cancellationToken).ConfigureAwait(false);
                var payload = new Dictionary<string, object?>
                {
                    ["id"] = messageId,
                    ["method"] = method,
                    ["params"] = parameters ?? EmptyParameters,
                };
                if (!string.IsNullOrEmpty(_sessionId))
                {
                    payload["sessionId"] = _sessionId;
                }

                await connection.SendAsync(JsonSerializer.Serialize(payload, JsonOptions), _timeout, cancellationToken)
                    .ConfigureAwait(false);
                while (_clock.MonotonicSeconds < deadline)
                {
                    var raw = await connection.ReceiveAsync(_timeout, cancellationToken).ConfigureAwait(false);
                    if (string.IsNullOrEmpty(raw))
                    {
                        continue;
                    }

                    var reply = ParseReply(raw, out var parseFailed);
                    if (parseFailed)
                    {
                        await DropConnectionLockedAsync().ConfigureAwait(false);
                        throw new VitreumBrowserViewerException("cdp_error", "Invalid browser response", 503);
                    }

                    if (reply.ValueKind != JsonValueKind.Object ||
                        !reply.TryGetProperty("id", out var replyId) ||
                        replyId.ValueKind != JsonValueKind.Number ||
                        !replyId.TryGetDouble(out var replyIdValue) ||
                        replyIdValue != messageId)
                    {
                        continue;
                    }

                    if (reply.TryGetProperty("error", out var error))
                    {
                        throw new VitreumBrowserViewerException("cdp_error", ErrorMessage(error), 503);
                    }

                    if (reply.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object)
                    {
                        return result.Clone();
                    }

                    return EmptyObject;
                }

                await DropConnectionLockedAsync().ConfigureAwait(false);
                throw new VitreumBrowserViewerException(
                    "cdp_timeout",
                    $"Timed out waiting for CDP command {method}",
                    503);
            }
            catch (VitreumBrowserViewerException)
            {
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                await DropConnectionLockedAsync().ConfigureAwait(false);
                throw new VitreumBrowserViewerException(
                    "cdp_unavailable",
                    "Browser viewer is unavailable",
                    503,
                    exception);
            }
        }
        finally
        {
            _commandLock.Release();
        }
    }

    internal virtual async Task<JsonElement?> EvaluateAsync(
        string expression,
        CancellationToken cancellationToken = default)
    {
        var result = await CommandAsync(
            "Runtime.evaluate",
            new Dictionary<string, object?>
            {
                ["expression"] = expression,
                ["returnByValue"] = true,
                ["awaitPromise"] = true,
            },
            cancellationToken).ConfigureAwait(false);
        if (result.TryGetProperty("result", out var remote) &&
            remote.ValueKind == JsonValueKind.Object &&
            remote.TryGetProperty("value", out var value))
        {
            return value.Clone();
        }

        return null;
    }

    public async Task<string> CurrentUrlAsync(CancellationToken cancellationToken = default)
    {
        var value = await EvaluateAsync("location.href", cancellationToken).ConfigureAwait(false);
        if (value is null)
        {
            return string.Empty;
        }

        return value.Value.ValueKind switch
        {
            JsonValueKind.String => value.Value.GetString() ?? string.Empty,
            JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.False => string.Empty,
            JsonValueKind.Number => value.Value.GetRawText(),
            JsonValueKind.True => "True",
            _ => value.Value.GetRawText(),
        };
    }

    public async Task<bool> HasInstagramSessionCookieAsync(CancellationToken cancellationToken = default)
    {
        var result = await GetAllCookiesAsync(fallback: true, cancellationToken).ConfigureAwait(false);
        foreach (var cookie in EnumerateCookies(result))
        {
            if (string.Equals(VitreumBrowserJson.GetString(cookie, "name"), "sessionid", StringComparison.Ordinal) &&
                (VitreumBrowserJson.GetString(cookie, "domain") ?? string.Empty)
                    .Contains("instagram.com", StringComparison.Ordinal) &&
                cookie.TryGetProperty("value", out var value) &&
                VitreumBrowserJson.IsTruthy(value))
            {
                return true;
            }
        }

        return false;
    }

    public async Task<bool> VisibleLoginFormAsync(CancellationToken cancellationToken = default)
    {
        var surface = await EvaluateAsync(LoginSurfaceScript, cancellationToken).ConfigureAwait(false);
        if (surface is not { ValueKind: JsonValueKind.Object } element)
        {
            return false;
        }

        return VitreumBrowserJson.GetBool(element, "login") || VitreumBrowserJson.GetBool(element, "code");
    }

    public async Task<bool> VisibleChallengeAsync(CancellationToken cancellationToken = default)
    {
        var value = await EvaluateAsync(VisibleChallengeScript, cancellationToken).ConfigureAwait(false);
        return VitreumBrowserJson.IsTruthy(value);
    }

    public async Task<VitreumBrowserObservedIdentity?> AuthenticatedIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        var result = await GetAllCookiesAsync(fallback: true, cancellationToken).ConfigureAwait(false);
        var session = string.Empty;
        var cookieUserId = string.Empty;
        var sessionFound = false;
        var cookieUserIdFound = false;
        foreach (var cookie in EnumerateCookies(result))
        {
            var domain = VitreumBrowserJson.GetString(cookie, "domain") ?? string.Empty;
            if (!domain.Contains("instagram.com", StringComparison.Ordinal))
            {
                continue;
            }

            var name = VitreumBrowserJson.GetString(cookie, "name") ?? string.Empty;
            var cookieValue = (VitreumBrowserJson.GetString(cookie, "value") ?? string.Empty).Trim();
            if (!sessionFound && string.Equals(name, "sessionid", StringComparison.Ordinal))
            {
                session = cookieValue;
                sessionFound = true;
            }

            if (!cookieUserIdFound && string.Equals(name, "ds_user_id", StringComparison.Ordinal))
            {
                cookieUserId = cookieValue;
                cookieUserIdFound = true;
            }
        }

        if (session.Length == 0 || cookieUserId.Length == 0)
        {
            return null;
        }

        var expression = $$"""
(async () => {
  try {
    const response = await fetch('/api/v1/users/{{cookieUserId}}/info/', {
      credentials: 'include',
      cache: 'no-store',
      headers: { 'X-Requested-With': 'XMLHttpRequest' }
    });
    if (!response.ok) return null;
    const payload = await response.json();
    const user = payload?.user || payload;
    const instagramUserId = user?.pk ?? user?.id;
    const username = user?.username;
    if (instagramUserId == null || username == null) return null;
    return {
      instagramUserId: String(instagramUserId),
      username: String(username),
      metaUserId: user?.fbid_v2 == null ? '' : String(user.fbid_v2)
    };
  } catch {
    return null;
  }
})()
""";
        JsonElement? value;
        try
        {
            value = await EvaluateAsync(expression, cancellationToken).ConfigureAwait(false);
        }
        catch (VitreumBrowserViewerException)
        {
            return null;
        }

        if (value is not { ValueKind: JsonValueKind.Object } element)
        {
            return null;
        }

        var instagramUserId = (VitreumBrowserJson.GetString(element, "instagramUserId") ?? string.Empty).Trim();
        var username = (VitreumBrowserJson.GetString(element, "username") ?? string.Empty).Trim();
        var metaUserId = (VitreumBrowserJson.GetString(element, "metaUserId") ?? string.Empty).Trim();
        if (!string.Equals(instagramUserId, cookieUserId, StringComparison.Ordinal) || username.Length == 0)
        {
            return null;
        }

        return new VitreumBrowserObservedIdentity(instagramUserId, username, metaUserId);
    }

    public async Task ClearInstagramAuthAsync(
        bool strict = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await GetAllCookiesAsync(fallback: false, cancellationToken).ConfigureAwait(false);
            foreach (var cookie in EnumerateCookies(result))
            {
                var domain = VitreumBrowserJson.GetString(cookie, "domain") ?? string.Empty;
                if (!domain.Contains("instagram.com", StringComparison.Ordinal))
                {
                    continue;
                }

                await CommandAsync(
                    "Network.deleteCookies",
                    new Dictionary<string, object?>
                    {
                        ["name"] = VitreumBrowserJson.GetString(cookie, "name") ?? string.Empty,
                        ["domain"] = domain,
                        ["path"] = VitreumBrowserJson.GetString(cookie, "path") ?? "/",
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            foreach (var origin in new[] { "https://www.instagram.com", "https://instagram.com" })
            {
                await CommandAsync(
                    "Storage.clearDataForOrigin",
                    new Dictionary<string, object?>
                    {
                        ["origin"] = origin,
                        ["storageTypes"] = "all",
                    },
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (strict)
            {
                throw new VitreumBrowserViewerException(
                    "auth_clear_failed",
                    "Instagram login state could not be cleared",
                    503,
                    exception);
            }
        }
    }

    public async Task CloseAsync()
    {
        await _commandLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await DropConnectionLockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _commandLock.Release();
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            _commandLock.Dispose();
        }

        _disposed = true;
    }

    private static void ValidatePositive(TimeSpan value, string name)
    {
        if (value <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be positive");
        }
    }

    private static VitreumBrowserViewerException NavigationTimeout(Exception? inner = null)
    {
        return inner is null
            ? new VitreumBrowserViewerException(
                "navigation_timeout",
                "Instagram login page did not become ready",
                503)
            : new VitreumBrowserViewerException(
                "navigation_timeout",
                "Instagram login page did not become ready",
                503,
                inner);
    }

    private static JsonElement ParseReply(string raw, out bool parseFailed)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            parseFailed = false;
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            parseFailed = true;
            return EmptyObject;
        }
    }

    private static string ErrorMessage(JsonElement error)
    {
        if (error.ValueKind == JsonValueKind.Object)
        {
            if (error.TryGetProperty("message", out var message))
            {
                return message.ValueKind == JsonValueKind.String
                    ? message.GetString() ?? string.Empty
                    : message.GetRawText();
            }

            return string.Empty;
        }

        return error.ValueKind == JsonValueKind.String ? error.GetString() ?? string.Empty : error.GetRawText();
    }

    private static IEnumerable<JsonElement> EnumerateCookies(JsonElement result)
    {
        if (!result.TryGetProperty("cookies", out var cookies) ||
            cookies.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var cookie in cookies.EnumerateArray())
        {
            if (cookie.ValueKind == JsonValueKind.Object)
            {
                yield return cookie;
            }
        }
    }

    private async Task<string> DiscoverBrowserWebSocketUrlAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_browserWebSocketUrl))
        {
            return _browserWebSocketUrl;
        }

        var version = await GetJsonAsync("/json/version", cancellationToken).ConfigureAwait(false);
        var value = version.ValueKind == JsonValueKind.Object
            ? VitreumBrowserJson.GetString(version, "webSocketDebuggerUrl") ?? string.Empty
            : string.Empty;
        if (value.Length == 0)
        {
            throw new VitreumBrowserViewerException(
                "cdp_not_ready",
                "Browser viewer did not become ready",
                503);
        }

        _browserWebSocketUrl = value;
        return value;
    }

    private async Task<string> DiscoverPageTargetAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_pageTargetId))
        {
            return _pageTargetId;
        }

        var targets = await GetJsonAsync("/json/list", cancellationToken).ConfigureAwait(false);
        if (targets.ValueKind != JsonValueKind.Array)
        {
            throw new VitreumBrowserViewerException("cdp_error", "Invalid browser response", 503);
        }

        foreach (var target in targets.EnumerateArray())
        {
            if (target.ValueKind != JsonValueKind.Object ||
                !string.Equals(VitreumBrowserJson.GetString(target, "type"), "page", StringComparison.Ordinal))
            {
                continue;
            }

            var targetId = VitreumBrowserJson.GetString(target, "id") ?? string.Empty;
            if (targetId.Length == 0)
            {
                continue;
            }

            var url = VitreumBrowserJson.GetString(target, "url") ?? string.Empty;
            if (url.Contains("instagram.com", StringComparison.Ordinal))
            {
                _pageTargetId = targetId;
                return targetId;
            }
        }

        foreach (var target in targets.EnumerateArray())
        {
            if (target.ValueKind != JsonValueKind.Object ||
                !string.Equals(VitreumBrowserJson.GetString(target, "type"), "page", StringComparison.Ordinal))
            {
                continue;
            }

            var targetId = VitreumBrowserJson.GetString(target, "id") ?? string.Empty;
            if (targetId.Length > 0)
            {
                _pageTargetId = targetId;
                return targetId;
            }
        }

        throw new VitreumBrowserViewerException("page_missing", "No browser page target is available", 503);
    }

    private async Task<JsonElement> GetJsonAsync(string path, CancellationToken cancellationToken)
    {
        var raw = await _transport.GetStringAsync(_port, path, _timeout, cancellationToken).ConfigureAwait(false);
        try
        {
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            throw new VitreumBrowserViewerException(
                "cdp_error",
                "Invalid browser response",
                503,
                exception);
        }
    }

    private async Task<IVitreumBrowserCdpConnection> GetConnectionLockedAsync(CancellationToken cancellationToken)
    {
        var existing = _connection;
        if (existing is not null && existing.Connected)
        {
            return existing;
        }

        if (existing is not null)
        {
            await CloseQuietlyAsync(existing).ConfigureAwait(false);
        }

        _connection = null;
        _sessionId = null;
        var targetId = await DiscoverPageTargetAsync(cancellationToken).ConfigureAwait(false);
        var webSocketUrl = await DiscoverBrowserWebSocketUrlAsync(cancellationToken).ConfigureAwait(false);
        IVitreumBrowserCdpConnection connection;
        try
        {
            connection = await _transport.ConnectAsync(webSocketUrl, _timeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (VitreumBrowserViewerException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new VitreumBrowserViewerException(
                "cdp_unavailable",
                "Browser viewer is unavailable",
                503,
                exception);
        }

        try
        {
            _sequence++;
            var messageId = _sequence;
            await connection.SendAsync(
                JsonSerializer.Serialize(
                    new Dictionary<string, object?>
                    {
                        ["id"] = messageId,
                        ["method"] = "Target.attachToTarget",
                        ["params"] = new Dictionary<string, object?>
                        {
                            ["targetId"] = targetId,
                            ["flatten"] = true,
                        },
                    },
                    JsonOptions),
                _timeout,
                cancellationToken).ConfigureAwait(false);
            var deadline = _clock.MonotonicSeconds + _timeout.TotalSeconds;
            var sessionId = string.Empty;
            while (_clock.MonotonicSeconds < deadline)
            {
                var raw = await connection.ReceiveAsync(_timeout, cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }

                var reply = ParseReply(raw, out var parseFailed);
                if (parseFailed)
                {
                    throw new VitreumBrowserViewerException("cdp_error", "Invalid browser response", 503);
                }

                if (reply.ValueKind != JsonValueKind.Object ||
                    !reply.TryGetProperty("id", out var replyId) ||
                    replyId.ValueKind != JsonValueKind.Number ||
                    !replyId.TryGetDouble(out var replyIdValue) ||
                    replyIdValue != messageId)
                {
                    continue;
                }

                if (reply.TryGetProperty("error", out var error))
                {
                    throw new VitreumBrowserViewerException("cdp_error", ErrorMessage(error), 503);
                }

                if (reply.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object)
                {
                    sessionId = (VitreumBrowserJson.GetString(result, "sessionId") ?? string.Empty).Trim();
                }

                break;
            }

            if (sessionId.Length == 0)
            {
                throw new VitreumBrowserViewerException(
                    "cdp_unavailable",
                    "Browser page target session is unavailable",
                    503);
            }

            _connection = connection;
            _sessionId = sessionId;
            return connection;
        }
        catch (VitreumBrowserViewerException)
        {
            await CloseQuietlyAsync(connection).ConfigureAwait(false);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CloseQuietlyAsync(connection).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            await CloseQuietlyAsync(connection).ConfigureAwait(false);
            throw new VitreumBrowserViewerException(
                "cdp_unavailable",
                "Browser viewer is unavailable",
                503,
                exception);
        }
    }

    private async Task<JsonElement> GetAllCookiesAsync(bool fallback, CancellationToken cancellationToken)
    {
        if (fallback)
        {
            try
            {
                return await CommandAsync("Network.getAllCookies", cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (VitreumBrowserViewerException)
            {
                return await CommandAsync("Storage.getCookies", cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return await CommandAsync("Network.getAllCookies", cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<bool> ClickLandingLoginEntryAsync(CancellationToken cancellationToken)
    {
        var point = await EvaluateAsync(LandingLoginButtonScript, cancellationToken).ConfigureAwait(false);
        if (point is not { ValueKind: JsonValueKind.Object } element)
        {
            return false;
        }

        if (!element.TryGetProperty("x", out var xElement) ||
            xElement.ValueKind != JsonValueKind.Number ||
            !xElement.TryGetDouble(out var x) ||
            !double.IsFinite(x) ||
            !element.TryGetProperty("y", out var yElement) ||
            yElement.ValueKind != JsonValueKind.Number ||
            !yElement.TryGetDouble(out var y) ||
            !double.IsFinite(y))
        {
            return false;
        }

        await CommandAsync(
            "Input.dispatchMouseEvent",
            new Dictionary<string, object?>
            {
                ["type"] = "mousePressed",
                ["x"] = x,
                ["y"] = y,
                ["button"] = "left",
                ["clickCount"] = 1,
            },
            cancellationToken).ConfigureAwait(false);
        await CommandAsync(
            "Input.dispatchMouseEvent",
            new Dictionary<string, object?>
            {
                ["type"] = "mouseReleased",
                ["x"] = x,
                ["y"] = y,
                ["button"] = "left",
                ["clickCount"] = 1,
            },
            cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task DropConnectionLockedAsync()
    {
        var connection = _connection;
        _connection = null;
        _sessionId = null;
        if (connection is not null)
        {
            await CloseQuietlyAsync(connection).ConfigureAwait(false);
        }
    }

    private static async Task CloseQuietlyAsync(IVitreumBrowserCdpConnection connection)
    {
        try
        {
            await connection.CloseAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }
}
