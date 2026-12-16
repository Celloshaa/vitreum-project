using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Social;

internal sealed class InstagramConnectAttempt : Entity<Guid>, IMultiTenant
{
    private InstagramConnectAttempt()
    {
    }

    internal InstagramConnectAttempt(
        Guid id,
        Guid tenantId,
        string providerProfileId,
        string? expectedProviderAccountId,
        string? expectedPlatformUserId)
        : base(id)
    {
        TenantId = tenantId;
        ProviderProfileId = providerProfileId;
        ExpectedProviderAccountId = expectedProviderAccountId;
        ExpectedPlatformUserId = expectedPlatformUserId;
    }

    public Guid? TenantId { get; private set; }

    public string ProviderProfileId { get; private set; } = string.Empty;

    public string? ExpectedProviderAccountId { get; private set; }

    public string? ExpectedPlatformUserId { get; private set; }

    internal void ClearExpectedIdentity()
    {
        ExpectedProviderAccountId = null;
        ExpectedPlatformUserId = null;
    }
}

internal sealed class InstagramAccountBinding : Entity<Guid>, IMultiTenant
{
    private InstagramAccountBinding()
    {
    }

    internal InstagramAccountBinding(
        Guid id,
        Guid tenantId,
        string providerProfileId,
        string providerAccountId,
        string platformUserId)
        : base(id)
    {
        TenantId = tenantId;
        ProviderProfileId = providerProfileId;
        ProviderAccountId = providerAccountId;
        PlatformUserId = platformUserId;
        Connected = true;
    }

    public Guid? TenantId { get; private set; }

    public string ProviderProfileId { get; private set; } = string.Empty;

    public string ProviderAccountId { get; private set; } = string.Empty;

    public string PlatformUserId { get; private set; } = string.Empty;


    public bool Connected { get; private set; }

    internal void Reconnect(string providerProfileId, string providerAccountId, string platformUserId)
    {
        ProviderProfileId = providerProfileId;
        ProviderAccountId = providerAccountId;
        PlatformUserId = platformUserId;
        Connected = true;
    }

    internal void MarkDisconnected()
    {
        Connected = false;
    }
}

public sealed record InstagramConnectionStatus(string State, string? Username);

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
