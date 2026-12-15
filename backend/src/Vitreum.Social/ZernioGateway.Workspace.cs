namespace Vitreum.Social;

internal partial interface IZernioGateway
{
    InstagramProviderResult DisconnectAccountWithReceipt(string accountId, string commandIdentity, bool purge = false);
    InstagramProviderResult PurgeConversations(InstagramProviderPurgeConversationsRequest request, string commandIdentity);
    InstagramProviderResult UpdateWorkspaceInboxSync(string workspaceId, bool enabled);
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

    // Zernio: purgeConversations — POST /conversations/purge. Deletes stored provider inbox history and attachments, never upstream Instagram content.
    // Use: explicit owner/admin retention cleanup, optionally restricted to a profile/account. Full-access workspace key and confirm=true required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=purgeConversations
    public InstagramProviderResult PurgeConversations(InstagramProviderPurgeConversationsRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        if (!request.Confirm) throw new ArgumentException("Explicit purge confirmation required.");
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Post, "/conversations/purge",
            "purgeConversations", request, commandIdentity);
        return ProjectProviderResponse("purgeConversations", response);
    }

    // Zernio: updateWorkspaceInboxSync — PATCH /workspaces/{workspaceId}/inbox-sync. Changes provider-side messaging ingestion for a workspace.
    // Use: authorized owner/admin incident response; requires a full-access key scoped to that workspace and multi-workspace availability.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updateWorkspaceInboxSync
    public InstagramProviderResult UpdateWorkspaceInboxSync(string workspaceId, bool enabled)
    {
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Patch,
            $"/workspaces/{OperatorResourceId(workspaceId)}/inbox-sync", "updateWorkspaceInboxSync",
            new InstagramProviderUpdateWorkspaceInboxSyncRequest { Enabled = enabled });
        var projected = ProjectProviderResponse("updateWorkspaceInboxSync", response);
        var confirmed = projected.RequirePayload<InstagramProviderWorkspaceInboxSync>();
        if (confirmed.WorkspaceId != workspaceId || confirmed.Enabled != enabled)
            throw new ZernioGatewayException("provider_contract", providerCode: "workspace_inbox_sync_unconfirmed");
        return projected;
    }
}
