using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Google.Apis.Auth;
using Microsoft.Extensions.Configuration;
using Volo.Abp;

namespace Vitreum.Identity;

public sealed record GoogleAuthContract(
    string? ClientId,
    string? ClientSecret,
    string? PublicOrigin)
{
    public static string ScopeValue => GoogleOAuthScopes.AuthorizationValue;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret) &&
        Uri.TryCreate(PublicOrigin, UriKind.Absolute, out var origin) &&
        origin.Scheme == Uri.UriSchemeHttps;

    public string RedirectUri =>
        IsConfigured
            ? $"{PublicOrigin!.TrimEnd('/')}/api/auth/google/callback"
            : throw new BusinessException("identity.google_not_configured");

    public static GoogleAuthContract FromConfiguration(IConfiguration configuration)
    {
        return new GoogleAuthContract(
            configuration["GoogleAuth:ClientId"],
            configuration["GoogleAuth:ClientSecret"],
            configuration["GoogleAuth:PublicOrigin"]);
    }
}

public static class GoogleOAuthScopes
{
    public const string OpenId = "openid";
    public const string Email = "email";
    public const string Profile = "profile";
    public const string CalendarAppCreated = "https://www.googleapis.com/auth/calendar.app.created";

    public static IReadOnlyList<string> SignIn { get; } =
    [
        OpenId,
        Email,
        Profile,
        CalendarAppCreated
    ];

    public static string AuthorizationValue => string.Join(' ', SignIn);
}

public sealed record GoogleIdentity(
    string Subject,
    string? Email,
    bool EmailVerified,
    string? DisplayName);

public sealed record GoogleTokenGrant(
    string AccessToken,
    string? RefreshToken,
    IReadOnlyList<string> GrantedScopes,
    DateTimeOffset? AccessTokenExpiresAt);

public sealed record GoogleTokenExchangeResult(
    GoogleIdentity Identity,
    GoogleTokenGrant Grant);

public sealed record GoogleCalendarGrant(
    Guid TenantId,
    Guid UserId,
    string GoogleSubject,
    IReadOnlyList<string> GrantedScopes,
    string? RefreshToken,
    string? AccessToken,
    DateTimeOffset? AccessTokenExpiresAt);

public interface IGoogleCalendarGrantSink
{
    Task RecordAsync(
        GoogleCalendarGrant grant,
        CancellationToken cancellationToken = default);
}

public sealed class GoogleOAuthTokenException : BusinessException
{
    public GoogleOAuthTokenException(string code, string? nativeError = null)
        : base(code)
    {
        NativeError = nativeError;
    }

    public string? NativeError { get; }

    public bool RequiresReauthorization =>
        string.Equals(NativeError, "invalid_grant", StringComparison.Ordinal);
}

public interface IGoogleOidcClient
{
    string CreateAuthorizationUrl(
        string state,
        string nonce,
        string codeChallenge);

    Task<GoogleTokenExchangeResult> ExchangeAndValidateAsync(
        string code,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default);
}

public interface IGoogleOAuthTokenClient
{
    Task<GoogleTokenGrant> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default);
}

internal sealed class GoogleOidcClient : IGoogleOidcClient, IGoogleOAuthTokenClient
{
    private const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";

    private readonly HttpClient _httpClient;
    private readonly GoogleAuthContract _contract;

    public GoogleOidcClient(
        HttpClient httpClient,
        GoogleAuthContract contract)
    {
        _httpClient = httpClient;
        _contract = contract;
    }

    public string CreateAuthorizationUrl(
        string state,
        string nonce,
        string codeChallenge)
    {
        EnsureConfigured();

        var query = new Dictionary<string, string>
        {
            ["client_id"] = _contract.ClientId!,
            ["redirect_uri"] = _contract.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = GoogleAuthContract.ScopeValue,
            ["access_type"] = "offline",
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["prompt"] = "select_account"
        };

        return $"{AuthorizationEndpoint}?{string.Join("&", query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"))}";
    }

    public async Task<GoogleTokenExchangeResult> ExchangeAndValidateAsync(
        string code,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = _contract.ClientId!,
                ["client_secret"] = _contract.ClientSecret!,
                ["redirect_uri"] = _contract.RedirectUri,
                ["grant_type"] = "authorization_code",
                ["code_verifier"] = codeVerifier
            });

        using var response = await _httpClient.PostAsync(
            TokenEndpoint,
            content,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new BusinessException("identity.google_exchange_failed");
        }

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        var grant = ReadTokenGrant(json.RootElement);
        if (!json.RootElement.TryGetProperty("id_token", out var idTokenElement))
        {
            throw new BusinessException("identity.google_invalid_token");
        }

        var idToken = idTokenElement.GetString();
        if (string.IsNullOrWhiteSpace(idToken))
        {
            throw new BusinessException("identity.google_invalid_token");
        }

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(
                idToken,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { _contract.ClientId! }
                });
        }
        catch (InvalidJwtException)
        {
            throw new BusinessException("identity.google_invalid_token");
        }
        catch (FormatException)
        {
            throw new BusinessException("identity.google_invalid_token");
        }

        var actualNonce = ReadValidatedNonce(idToken);
        if (!FixedTimeEquals(actualNonce, expectedNonce))
        {
            throw new BusinessException("identity.google_invalid_nonce");
        }

        if (string.IsNullOrWhiteSpace(payload.Subject))
        {
            throw new BusinessException("identity.google_invalid_token");
        }

        return new GoogleTokenExchangeResult(
            new GoogleIdentity(
                payload.Subject,
                payload.Email,
                payload.EmailVerified,
                payload.Name),
            grant);
    }

    public async Task<GoogleTokenGrant> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new GoogleOAuthTokenException("identity.google_refresh_failed", "invalid_grant");
        }

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["client_id"] = _contract.ClientId!,
                ["client_secret"] = _contract.ClientSecret!,
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token"
            });

        using var response = await _httpClient.PostAsync(
            TokenEndpoint,
            content,
            cancellationToken);

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        JsonDocument json;
        try
        {
            json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            throw new GoogleOAuthTokenException("identity.google_refresh_failed");
        }

        using (json)
        {
            if (!response.IsSuccessStatusCode)
            {
                var nativeError = json.RootElement.TryGetProperty("error", out var errorElement)
                    ? errorElement.GetString()
                    : null;
                throw new GoogleOAuthTokenException("identity.google_refresh_failed", nativeError);
            }

            return ReadTokenGrant(json.RootElement);
        }
    }

    private void EnsureConfigured()
    {
        if (!_contract.IsConfigured)
        {
            throw new BusinessException("identity.google_not_configured");
        }
    }

    private static GoogleTokenGrant ReadTokenGrant(JsonElement root)
    {
        var accessToken = root.TryGetProperty("access_token", out var accessElement)
            ? accessElement.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new BusinessException("identity.google_invalid_token");
        }

        var refreshToken = root.TryGetProperty("refresh_token", out var refreshElement)
            ? refreshElement.GetString()
            : null;
        var scopes = root.TryGetProperty("scope", out var scopeElement) &&
                     scopeElement.ValueKind == JsonValueKind.String
            ? (scopeElement.GetString() ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
        DateTimeOffset? expiresAt = null;
        if (root.TryGetProperty("expires_in", out var expiresElement) &&
            expiresElement.ValueKind == JsonValueKind.Number &&
            expiresElement.TryGetInt64(out var seconds) &&
            seconds > 0)
        {
            expiresAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
        }

        return new GoogleTokenGrant(
            accessToken,
            string.IsNullOrWhiteSpace(refreshToken) ? null : refreshToken,
            scopes,
            expiresAt);
    }

    private static string? ReadValidatedNonce(string idToken)
    {
        var segments = idToken.Split('.');
        if (segments.Length != 3)
        {
            return null;
        }

        try
        {
            var payloadBytes = Base64UrlDecode(segments[1]);
            using var payload = JsonDocument.Parse(payloadBytes);
            return payload.RootElement.TryGetProperty("nonce", out var nonce)
                ? nonce.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + ((4 - padded.Length % 4) % 4), '=');
        return Convert.FromBase64String(padded);
    }

    private static bool FixedTimeEquals(string? left, string right)
    {
        if (left is null)
        {
            return false;
        }

        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length &&
               CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
