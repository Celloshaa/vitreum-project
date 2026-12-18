using System.Globalization;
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
    public TimeSpan FlowLifetime { get; init; } = TimeSpan.FromMinutes(10);

    public TimeSpan HttpTimeout { get; init; } = TimeSpan.FromSeconds(30);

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
            configuration["GoogleAuth:PublicOrigin"])
        {
            FlowLifetime = ReadPositiveSeconds(
                configuration,
                "GoogleAuth:FlowLifetimeSeconds",
                600),
            HttpTimeout = ReadPositiveSeconds(
                configuration,
                "GoogleAuth:HttpTimeoutSeconds",
                30)
        };
    }

    private static TimeSpan ReadPositiveSeconds(
        IConfiguration configuration,
        string key,
        int fallbackSeconds)
    {
        var raw = (configuration[key] ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return TimeSpan.FromSeconds(fallbackSeconds);
        }

        if (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            seconds <= 0 ||
            seconds > (long)TimeSpan.MaxValue.TotalSeconds)
        {
            throw new InvalidOperationException(
                $"{key} must be a positive integer number of seconds.");
        }

        return TimeSpan.FromSeconds(seconds);
    }
}

public sealed record GoogleIdentity(
    string Subject,
    string? Email,
    bool EmailVerified,
    string? DisplayName);

public interface IGoogleOidcClient
{
    string CreateAuthorizationUrl(
        string state,
        string nonce,
        string codeChallenge);

    Task<GoogleIdentity> ExchangeAndValidateAsync(
        string code,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default);
}

internal sealed class GoogleOidcClient : IGoogleOidcClient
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
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["prompt"] = "select_account"
        };

        return $"{AuthorizationEndpoint}?{string.Join("&", query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"))}";
    }

    public async Task<GoogleIdentity> ExchangeAndValidateAsync(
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

        return new GoogleIdentity(
            payload.Subject,
            payload.Email,
            payload.EmailVerified,
            payload.Name);
    }

    private void EnsureConfigured()
    {
        if (!_contract.IsConfigured)
        {
            throw new BusinessException("identity.google_not_configured");
        }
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
