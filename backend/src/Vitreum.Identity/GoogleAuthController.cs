using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Identity;

[Route("api/auth/google")]
public sealed class GoogleAuthController : AbpControllerBase
{
    private const string FlowCookieName = "vitreum_google_oauth";

    private static readonly Action<ILogger, Guid, string, Exception?> LogCalendarGrantRecordFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogCalendarGrantRecordFailed)),
            "Recording Google Calendar grant failed for user {UserId} with {ExceptionType}.");

    private readonly VitreumIdentityService _identity;
    private readonly IGoogleOidcClient _google;
    private readonly GoogleAuthContract _contract;
    private readonly IDataProtector _protector;
    private readonly IEnumerable<IGoogleCalendarGrantSink> _calendarGrantSinks;
    private readonly ILogger<GoogleAuthController> _logger;

    public GoogleAuthController(
        VitreumIdentityService identity,
        IGoogleOidcClient google,
        GoogleAuthContract contract,
        IDataProtectionProvider dataProtectionProvider,
        IEnumerable<IGoogleCalendarGrantSink> calendarGrantSinks,
        ILogger<GoogleAuthController> logger)
    {
        _identity = identity;
        _google = google;
        _contract = contract;
        _protector = dataProtectionProvider.CreateProtector("Vitreum.Identity.GoogleAuthFlow.v1");
        _calendarGrantSinks = calendarGrantSinks;
        _logger = logger;
    }

    [HttpGet("start")]
    public IActionResult Start()
    {
        Response.Headers.CacheControl = "no-store";

        if (!_contract.IsConfigured)
        {
            return RedirectWithError("google_not_configured");
        }

        var state = RandomToken();
        var nonce = RandomToken();
        var codeVerifier = RandomToken(64);
        var codeChallenge = Base64Url(
            SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));

        var flow = new GoogleAuthFlowState(
            state,
            nonce,
            codeVerifier);

        var protectedFlow = _protector.Protect(JsonSerializer.Serialize(flow));
        Response.Cookies.Append(
            FlowCookieName,
            protectedFlow,
            CreateFlowCookieOptions(Request.IsHttps));

        return Redirect(_google.CreateAuthorizationUrl(state, nonce, codeChallenge));
    }

    [HttpGet("callback")]
    public async Task<IActionResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        if (!string.IsNullOrWhiteSpace(error))
        {
            DeleteFlowCookie();
            return RedirectWithError("google_denied");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
        {
            DeleteFlowCookie();
            return RedirectWithError("google_invalid_callback");
        }

        var flow = ReadFlow();
        if (flow is null ||
            !FixedTimeEquals(flow.State, state))
        {
            DeleteFlowCookie();
            return RedirectWithError("google_invalid_state");
        }

        try
        {
            var exchange = await _google.ExchangeAndValidateAsync(
                code,
                flow.CodeVerifier,
                flow.Nonce,
                cancellationToken);

            var principal = await _identity.GetOrCreateExternalUserAsync(
                "google",
                exchange.Identity.Subject,
                exchange.Identity.Email,
                exchange.Identity.EmailVerified,
                exchange.Identity.DisplayName,
                cancellationToken);

            var sessionId = await _identity.StartSessionAsync(
                principal.UserId,
                cancellationToken);

            Response.Cookies.Append(
                VitreumSessionCookie.Name,
                sessionId.ToString("N"),
                VitreumSessionCookie.CreateOptions(Request.IsHttps));

            var grant = new GoogleCalendarGrant(
                principal.TenantId,
                principal.UserId,
                exchange.Identity.Subject,
                exchange.Grant.GrantedScopes,
                exchange.Grant.RefreshToken,
                exchange.Grant.AccessToken,
                exchange.Grant.AccessTokenExpiresAt);
            foreach (var sink in _calendarGrantSinks)
            {
                try
                {
                    await sink.RecordAsync(grant, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    LogCalendarGrantRecordFailed(
                        _logger,
                        principal.UserId,
                        exception.GetType().Name,
                        null);
                }
            }

            DeleteFlowCookie();
            return Redirect("/dashboard");
        }
        catch (BusinessException)
        {
            DeleteFlowCookie();
            return RedirectWithError("google_failed");
        }
    }

    private GoogleAuthFlowState? ReadFlow()
    {
        if (!Request.Cookies.TryGetValue(FlowCookieName, out var protectedFlow) ||
            string.IsNullOrWhiteSpace(protectedFlow))
        {
            return null;
        }

        try
        {
            var json = _protector.Unprotect(protectedFlow);
            return JsonSerializer.Deserialize<GoogleAuthFlowState>(json);
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void DeleteFlowCookie()
    {
        Response.Cookies.Delete(
            FlowCookieName,
            CreateFlowCookieOptions(Request.IsHttps));
    }

    private RedirectResult RedirectWithError(string code)
    {
        return Redirect($"/?auth_error={Uri.EscapeDataString(code)}");
    }

    private static CookieOptions CreateFlowCookieOptions(bool secure)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/api/auth/google"
        };
    }

    private static string RandomToken(int byteCount = 32)
    {
        return Base64Url(RandomNumberGenerator.GetBytes(byteCount));
    }

    private static string Base64Url(byte[] value)
    {
        return Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length &&
               CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private sealed record GoogleAuthFlowState(
        string State,
        string Nonce,
        string CodeVerifier);
}
