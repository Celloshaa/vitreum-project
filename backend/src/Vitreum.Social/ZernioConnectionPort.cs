namespace Vitreum.Social;

internal sealed class ZernioConnectionPort(IZernioGateway gateway) : IInstagramProviderConnectionPort
{
    private static T Invoke<T>(Func<T> action)
    {
        try { return action(); }
        catch (ZernioGatewayException e) { throw new SocialProviderException(e.Code, new(e.Code, e.ProviderRequestId, e.RetryAfter)); }
    }
    public InstagramConnectionSession StartInstagramConnection(string profileId, string redirectUrl, string? reconnectAccountId,
        string? expectedPlatformUserId, InstagramConnectionOptions options) => Invoke(() => gateway.StartInstagramConnection(profileId, redirectUrl, reconnectAccountId, expectedPlatformUserId, options));
    public InstagramConnectionSession ReadInstagramConnection(string profileId, string connectionId) => Invoke(() => gateway.ReadInstagramConnection(profileId, connectionId));
    public InstagramConnectionSession SelectInstagramConnection(string profileId, string connectionId, IReadOnlyList<string> optionIds) => Invoke(() => gateway.SelectInstagramConnection(profileId, connectionId, optionIds));
    public InstagramConnectionSession SubmitInstagramConnectionCode(string profileId, string connectionId, string code, string state) => Invoke(() => gateway.SubmitInstagramConnectionCode(profileId, connectionId, code, state));
    public string CreateProfile(string name, string idempotencyKey) => Invoke(() => gateway.CreateProfile(name, idempotencyKey));
    public void DeleteProfile(string profileId) => Invoke(() => { gateway.DeleteProfile(profileId); return true; });
    public bool HasConnectCapacity() => Invoke(() => gateway.HasConnectCapacity());
    public string GetInstagramAuthorizationUrl(string profileId, string redirectUrl, string? reconnectAccountId, string? expectedPlatformUserId) =>
        Invoke(() => gateway.GetInstagramAuthorizationUrl(profileId, redirectUrl, reconnectAccountId, expectedPlatformUserId));
    public InstagramConnectedAccount? GetInstagramAccount(string profileId, string accountId) => Invoke(() => gateway.GetInstagramAccount(profileId, accountId));
    public void DisconnectAccount(string accountId) => Invoke(() => { gateway.DisconnectAccount(accountId); return true; });
}
