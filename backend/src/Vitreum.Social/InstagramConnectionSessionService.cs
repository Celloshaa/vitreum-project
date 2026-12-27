using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Uow;
using Vitreum.Identity;

namespace Vitreum.Social;

internal sealed partial class InstagramConnectionService
{
    public async Task<InstagramConnectionSession> GetSessionAsync(VitreumPrincipal principal, string connectionId, CancellationToken cancellationToken = default)
    {
        var (attempt, key) = await RequireConnectAttempt(principal, cancellationToken);
        return CallProvider(principal.TenantId, key, () => _provider.ReadInstagramConnection(attempt.ProviderProfileId, connectionId));
    }

    public async Task<InstagramConnectionSession> SelectSessionAsync(VitreumPrincipal principal, string connectionId, InstagramConnectionSelection selection, CancellationToken cancellationToken = default)
    {
        var (attempt, key) = await RequireConnectAttempt(principal, cancellationToken);
        return CallProvider(principal.TenantId, key, () => _provider.SelectInstagramConnection(attempt.ProviderProfileId, connectionId, selection.OptionIds));
    }

    public async Task<InstagramConnectionSession> SubmitSessionCodeAsync(VitreumPrincipal principal, string connectionId, InstagramConnectionCode code, CancellationToken cancellationToken = default)
    {
        var (attempt, key) = await RequireConnectAttempt(principal, cancellationToken);
        // The code operation does not enforce expectedPlatformUserId. CompleteAsync below does.
        return CallProvider(principal.TenantId, key, () => _provider.SubmitInstagramConnectionCode(attempt.ProviderProfileId, connectionId, code.Code, code.State));
    }

    public async Task<InstagramConnectionStatus> BindSessionAsync(VitreumPrincipal principal, string connectionId, string accountId, CancellationToken cancellationToken = default)
    {
        var (attempt, key) = await RequireConnectAttempt(principal, cancellationToken);
        var connection = CallProvider(principal.TenantId, key, () => _provider.ReadInstagramConnection(attempt.ProviderProfileId, connectionId));
        if (connection.Status != "connected" || !connection.AccountIds.Contains(accountId, StringComparer.Ordinal))
            throw new BusinessException("social.connection_account_invalid");
        // Reuse the canonical health/expected identity/cross-tenant checks and atomic binding.
        return await CompleteAsync(principal, attempt.ProviderProfileId, accountId, cancellationToken);
    }

    private async Task<(InstagramConnectAttempt Attempt, ProviderKeyScope Key)> RequireConnectAttempt(
        VitreumPrincipal principal,
        CancellationToken cancellationToken)
    {
        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            var attempt = await db.ConnectAttempts
                .AsNoTracking()
                .Where(candidate => candidate.TenantId == principal.TenantId &&
                                    candidate.OwnerUserId == principal.UserId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new BusinessException("social.connect_attempt_missing");
            var key = RequireProviderKey(await FindProviderKeyAsync(db, attempt.ApiKeyId, cancellationToken));
            await uow.CompleteAsync(cancellationToken);
            return (attempt, key);
        }
    }
}
