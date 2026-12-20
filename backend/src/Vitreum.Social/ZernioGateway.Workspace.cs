namespace Vitreum.Social;

internal partial interface IZernioGateway
{
    InstagramProviderResult DisconnectAccountWithReceipt(string accountId, string commandIdentity, bool purge = false);
}

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: deleteAccount — DELETE /accounts/{accountId}?purge={bool}. Disconnects asynchronously, or removes retained data immediately.
    // Use: explicit operator account recovery/deletion with its real job receipt. Instagram has a one-hour reconnect grace unless purged.
    // A repeat without purge returns 404; only the legacy disconnect wrapper treats that as already requested.
    // Ref: https://zernio.com/openapi-v2.json — operationId=deleteAccount
    public InstagramProviderResult DisconnectAccountWithReceipt(string accountId, string commandIdentity, bool purge = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Delete,
            $"/accounts/{OperatorResourceId(accountId)}?purge={purge.ToString().ToLowerInvariant()}", "deleteAccount", idempotencyKey: commandIdentity);
        return ProjectProviderResponse("deleteAccount", response);
    }
}
