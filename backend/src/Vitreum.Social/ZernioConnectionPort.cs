namespace Vitreum.Social;

internal sealed class ZernioConnectionPort(IZernioGateway gateway) : IInstagramProviderConnectionPort
{
    private static T Invoke<T>(Func<T> action)
    {
        try { return action(); }
        catch (ZernioGatewayException e) { throw new SocialProviderException(e.Code, new(e.Code, e.ProviderRequestId, e.RetryAfter)); }
    }
    public string CreateProfile(string name, string idempotencyKey) => Invoke(() => gateway.CreateProfile(name, idempotencyKey));
    public string GetInstagramAuthorizationUrl(string profileId, string redirectUrl, string? reconnectAccountId, string? expectedPlatformUserId) =>
        Invoke(() => gateway.GetInstagramAuthorizationUrl(profileId, redirectUrl, reconnectAccountId, expectedPlatformUserId));
    public InstagramConnectedAccount? GetInstagramAccount(string profileId, string accountId) => Invoke(() => gateway.GetInstagramAccount(profileId, accountId));
    public void DisconnectAccount(string accountId) => Invoke(() => { gateway.DisconnectAccount(accountId); return true; });
}
