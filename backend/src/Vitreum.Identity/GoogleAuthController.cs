using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Identity;

[Route("api/auth/google")]
public sealed class GoogleAuthController : AbpControllerBase
{
    private const string FlowCookieName = "vitreum_google_oauth";
    private static readonly TimeSpan FlowLifetime = TimeSpan.FromMinutes(10);

    private readonly VitreumIdentityService _identity;
    private readonly IGoogleOidcClient _google;
    private readonly GoogleAuthContract _contract;
    private readonly IDataProtector _protector;

    public GoogleAuthController(
        VitreumIdentityService identity,
        IGoogleOidcClient google,
        GoogleAuthContract contract,
        IDataProtectionProvider dataProtectionProvider)
    {
        _identity = identity;
        _google = google;
        _contract = contract;
        _protector = dataProtectionProvider.CreateProtector("Vitreum.Identity.GoogleAuthFlow.v1");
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
            codeVerifier,
            DateTimeOffset.UtcNow.Add(FlowLifetime));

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
            flow.ExpiresAt <= DateTimeOffset.UtcNow ||
            !FixedTimeEquals(flow.State, state))
        {
            DeleteFlowCookie();
            return RedirectWithError("google_invalid_state");
        }

        try
        {
            var googleIdentity = await _google.ExchangeAndValidateAsync(
                code,
                flow.CodeVerifier,
                flow.Nonce,
                cancellationToken);

            var principal = await _identity.GetOrCreateExternalUserAsync(
                "google",
                googleIdentity.Subject,
                googleIdentity.Email,
                googleIdentity.EmailVerified,
                googleIdentity.DisplayName,
                cancellationToken);

            var sessionId = await _identity.StartSessionAsync(
                principal.UserId,
                cancellationToken);

            Response.Cookies.Append(
                VitreumSessionCookie.Name,
                sessionId.ToString("N"),
                CreateSessionCookieOptions(Request.IsHttps));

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
            Path = "/api/auth/google",
            MaxAge = FlowLifetime
        };
    }

    private static CookieOptions CreateSessionCookieOptions(bool secure)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/"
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
        string CodeVerifier,
        DateTimeOffset ExpiresAt);
}
