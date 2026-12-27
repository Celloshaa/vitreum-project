using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Social;

public static class ProviderApiKeyDefaults
{
    public const string Provider = "zernio";
    public const string Platform = "instagram";
    public const string FirstAlias = "instagramProvider_1";
    public const string SecondAlias = "instagramProvider_2";
    public const string FirstSecretReference = "private/credentials/zernio.api_key";
    public const string SecondSecretReference = "private/credentials/instagramProvider_2";
    public const string FirstWebhookSecretReference = "private/credentials/zernio.webhook_secret_1";
    public const string SecondWebhookSecretReference = "private/credentials/zernio.webhook_secret_2";
    public static readonly Guid FirstId = Guid.Parse("0193a420-0001-7000-8000-000000000001");
    public static readonly Guid SecondId = Guid.Parse("0193a420-0002-7000-8000-000000000002");
}

internal sealed class ProviderApiKey : Entity<Guid>
{
    private ProviderApiKey()
    {
    }

    internal ProviderApiKey(
        Guid id,
        string provider,
        string alias,
        string secretReference,
        string? webhookSecretReference = null)
        : base(id)
    {
        Provider = provider;
        Alias = alias;
        SecretReference = secretReference;
        WebhookSecretReference = webhookSecretReference ?? secretReference;
    }

    public string Provider { get; private set; } = string.Empty;

    public string Alias { get; private set; } = string.Empty;

    public string SecretReference { get; private set; } = string.Empty;

    public string WebhookSecretReference { get; private set; } = string.Empty;
}

internal sealed class UserProviderConnection : Entity<Guid>, IMultiTenant
{
    private UserProviderConnection()
    {
    }

    internal UserProviderConnection(
        Guid id,
        Guid tenantId,
        Guid userId,
        Guid apiKeyId,
        string provider,
        string platform)
        : base(id)
    {
        TenantId = tenantId;
        UserId = userId;
        ApiKeyId = apiKeyId;
        Provider = provider;
        Platform = platform;
    }

    public Guid? TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid ApiKeyId { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string Platform { get; private set; } = string.Empty;
}

internal sealed class InstagramConnectAttempt : Entity<Guid>, IMultiTenant
{
    private InstagramConnectAttempt()
    {
    }

    internal InstagramConnectAttempt(
        Guid id,
        Guid tenantId,
        Guid ownerUserId,
        Guid apiKeyId,
        string providerProfileId,
        string? expectedProviderAccountId,
        string? expectedPlatformUserId,
        string? connectionId = null)
        : base(id)
    {
        TenantId = tenantId;
        OwnerUserId = ownerUserId;
        ApiKeyId = apiKeyId;
        ProviderProfileId = providerProfileId;
        ExpectedProviderAccountId = expectedProviderAccountId;
        ExpectedPlatformUserId = expectedPlatformUserId;
        ConnectionId = connectionId;
    }

    public Guid? TenantId { get; private set; }

    public Guid OwnerUserId { get; private set; }

    public Guid ApiKeyId { get; private set; }

    public string ProviderProfileId { get; private set; } = string.Empty;

    public string? ConnectionId { get; private set; }

    public string? ExpectedProviderAccountId { get; private set; }

    public string? ExpectedPlatformUserId { get; private set; }

    internal void ClearExpectedIdentity()
    {
        ExpectedProviderAccountId = null;
        ExpectedPlatformUserId = null;
    }

    internal void SetConnectionId(string connectionId)
    {
        ConnectionId = connectionId;
    }
}

internal sealed class AccountBinding : Entity<Guid>, IMultiTenant
{
    private AccountBinding()
    {
    }

    internal AccountBinding(
        Guid id,
        Guid tenantId,
        Guid ownerUserId,
        Guid userProviderConnectionId,
        string providerProfileId,
        string providerAccountId,
        string platformUserId,
        string? username = null,
        string nativeIdentityNamespace = ProviderApiKeyDefaults.Provider,
        string? verifiedNativeAccountId = null)
        : base(id)
    {
        TenantId = tenantId;
        OwnerUserId = ownerUserId;
        UserProviderConnectionId = userProviderConnectionId;
        ProviderProfileId = providerProfileId;
        ProviderAccountId = providerAccountId;
        PlatformUserId = platformUserId;
        NativeIdentityNamespace = nativeIdentityNamespace;
        VerifiedNativeAccountId = verifiedNativeAccountId;
        AuthorizationGeneration = 1;
        Connected = true;
        Username = NormalizeUsername(username);
    }

    internal AccountBinding(
        Guid id,
        Guid tenantId,
        string providerProfileId,
        string providerAccountId,
        string platformUserId)
        : this(id, tenantId, Guid.Empty, Guid.Empty, providerProfileId, providerAccountId, platformUserId)
    {
        OwnerUserId = null;
        UserProviderConnectionId = null;
    }

    public Guid? TenantId { get; private set; }

    public Guid? OwnerUserId { get; private set; }

    public Guid? UserProviderConnectionId { get; private set; }

    public string ProviderProfileId { get; private set; } = string.Empty;

    public string ProviderAccountId { get; private set; } = string.Empty;

    public string PlatformUserId { get; private set; } = string.Empty;

    public string? Username { get; private set; }

    public bool Connected { get; private set; }

    public string NativeIdentityNamespace { get; private set; } = ProviderApiKeyDefaults.Provider;

    public string? VerifiedNativeAccountId { get; private set; }

    public long AuthorizationGeneration { get; private set; }

    public string? HealthCode { get; private set; }

    public bool? NeedsReconnect { get; private set; }

    public string? IssuesJson { get; private set; }

    public DateTimeOffset? ObservedAt { get; private set; }

    public string? SourceEventId { get; private set; }

    internal void Reconnect(string providerProfileId, string providerAccountId, string platformUserId)
    {
        var sameProviderIdentity = string.Equals(
            PlatformUserId,
            platformUserId,
            StringComparison.Ordinal);
        ProviderProfileId = providerProfileId;
        ProviderAccountId = providerAccountId;
        PlatformUserId = platformUserId;
        if (!sameProviderIdentity)
        {
            NativeIdentityNamespace = ProviderApiKeyDefaults.Provider;
            VerifiedNativeAccountId = null;
        }
        AuthorizationGeneration++;
        Connected = true;
    }

    internal void MarkDisconnected()
    {
        Connected = false;
    }

    internal void MarkConnected()
    {
        Connected = true;
    }

    internal void RecordVerifiedNativeIdentity(
        string nativeIdentityNamespace,
        string verifiedNativeAccountId)
    {
        if (string.IsNullOrWhiteSpace(nativeIdentityNamespace) ||
            string.IsNullOrWhiteSpace(verifiedNativeAccountId))
        {
            throw new ArgumentException("Verified native identity requires a namespace and native account ID.");
        }

        NativeIdentityNamespace = nativeIdentityNamespace.Trim();
        VerifiedNativeAccountId = verifiedNativeAccountId.Trim();
    }

    internal void RecordProviderEvidence(
        string? healthCode,
        bool? needsReconnect,
        string? issuesJson,
        DateTimeOffset? observedAt,
        string? sourceEventId,
        string? username = null)
    {
        HealthCode = healthCode;
        NeedsReconnect = needsReconnect;
        IssuesJson = issuesJson;
        ObservedAt = observedAt;
        SourceEventId = sourceEventId;
        var normalizedUsername = NormalizeUsername(username);
        if (normalizedUsername is not null)
        {
            Username = normalizedUsername;
        }
    }

    internal void SetUsername(string? username)
    {
        var normalized = NormalizeUsername(username);
        if (normalized is not null)
        {
            Username = normalized;
        }
    }

    internal bool IsEvidenceStale(DateTimeOffset? occurredAt, string? sourceEventId)
    {
        if (!string.IsNullOrWhiteSpace(sourceEventId) &&
            string.Equals(SourceEventId, sourceEventId.Trim(), StringComparison.Ordinal))
        {
            return true;
        }

        return occurredAt is { } occurred &&
               ObservedAt is { } stored &&
               occurred < stored;
    }

    internal bool IsProvedConnected => Connected && !NeedsReconnectEvidence;

    internal bool NeedsReconnectEvidence =>
        NeedsReconnect == true ||
        HealthCode is { } code && UnhealthyHealthCodes.Contains(code.Trim().ToLowerInvariant());

    private static readonly HashSet<string> UnhealthyHealthCodes =
    [
        "error",
        "restricted",
        "permissions_changed",
        "disconnected",
        "needs_reconnect",
        "invalid",
        "expired",
        "reauth_required"
    ];

    private static string? NormalizeUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return null;
        }

        return username.Trim().TrimStart('@');
    }
}

public sealed record InstagramConnectionStatus(
    string State,
    string? Username,
    string? Message = null);

public sealed record InstagramConnectionIdentity(string Username, string PlatformUserId);

public sealed record InstagramConnectPreparation(string AuthorizationUrl, string? ConnectionId = null);

public sealed record InstagramConnectCompletion(
    string ProviderProfileId,
    string ProviderAccountId);

public sealed record InstagramExistingConnectionRecovery(
    string ProviderProfileId,
    string ProviderAccountId,
    string ExpectedPlatformUserId);

internal sealed record InstagramConnectedAccount(
    string AccountId,
    string PlatformUserId,
    string Username,
    bool Healthy,
    InstagramConnectedAccountHealth? Health = null);

internal sealed record InstagramConnectedAccountHealth(
    string Status,
    bool TokenValid,
    bool NeedsReconnect,
    ProviderAccountError? ProviderError);

internal sealed record ProviderAccountError(
    string Code,
    string? Subcode,
    string Error,
    string? Message);
