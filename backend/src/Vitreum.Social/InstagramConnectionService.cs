using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Vitreum.Identity;

namespace Vitreum.Social;

public interface IInstagramConnectionService
{
    Task<InstagramConnectionStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InstagramConnectPreparation> PrepareAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InstagramConnectPreparation> PrepareAsync(VitreumPrincipal principal, InstagramConnectionOptions options, CancellationToken cancellationToken = default);
    Task<InstagramConnectionSession> GetSessionAsync(VitreumPrincipal principal, string connectionId, CancellationToken cancellationToken = default);
    Task<InstagramConnectionSession> SelectSessionAsync(VitreumPrincipal principal, string connectionId, InstagramConnectionSelection selection, CancellationToken cancellationToken = default);
    Task<InstagramConnectionSession> SubmitSessionCodeAsync(VitreumPrincipal principal, string connectionId, InstagramConnectionCode code, CancellationToken cancellationToken = default);
    Task<InstagramConnectionStatus> BindSessionAsync(VitreumPrincipal principal, string connectionId, string accountId, CancellationToken cancellationToken = default);

    Task<InstagramConnectionStatus> CompleteAsync(
        VitreumPrincipal principal,
        string providerProfileId,
        string providerAccountId,
        CancellationToken cancellationToken = default);

    Task<InstagramConnectionStatus> RecoverExistingAsync(
        VitreumPrincipal principal,
        string providerProfileId,
        string providerAccountId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default);

    Task DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);
}

internal sealed partial class InstagramConnectionService : IInstagramConnectionService
{
    private sealed record ProviderKeyScope(Guid Id, string SecretReference);

    private readonly IDbContextProvider<VitreumSocialDbContext> _dbContextProvider;
    private readonly IDataFilter<IMultiTenant> _tenantFilter;
    private readonly ICurrentTenant _currentTenant;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IInstagramProviderConnectionPort _provider;
    private readonly InstagramConnectionEnvironment _environment;
    private readonly IProductOwnerIdentity _productOwnerIdentity;
    private readonly IAdvancedProfileService _advancedProfiles;

    public InstagramConnectionService(
        IDbContextProvider<VitreumSocialDbContext> dbContextProvider,
        IDataFilter<IMultiTenant> tenantFilter,
        ICurrentTenant currentTenant,
        IGuidGenerator guidGenerator,
        IUnitOfWorkManager unitOfWorkManager,
        IInstagramProviderConnectionPort provider,
        InstagramConnectionEnvironment environment,
        IProductOwnerIdentity productOwnerIdentity,
        IAdvancedProfileService advancedProfiles)
    {
        _dbContextProvider = dbContextProvider;
        _tenantFilter = tenantFilter;
        _currentTenant = currentTenant;
        _guidGenerator = guidGenerator;
        _unitOfWorkManager = unitOfWorkManager;
        _provider = provider;
        _environment = environment;
        _productOwnerIdentity = productOwnerIdentity;
        _advancedProfiles = advancedProfiles;
    }

    public async Task<InstagramConnectionStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        AccountBinding? binding;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.AccountBindings
                .AsNoTracking()
                .Where(account => account.TenantId == principal.TenantId &&
                                  account.OwnerUserId == principal.UserId)
                .OrderByDescending(account => account.Connected)
                .ThenByDescending(account => account.AuthorizationGeneration)
                .FirstOrDefaultAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        if (binding is null || !binding.Connected)
        {
            return new InstagramConnectionStatus(
                "disconnected",
                null,
                AdvancedStatusMessages.AccountInactive);
        }

        if (binding.NeedsReconnectEvidence)
        {
            return new InstagramConnectionStatus(
                "needs_reconnect",
                null,
                AdvancedStatusMessages.AccountNeedsReconnect);
        }

        return new InstagramConnectionStatus("connected", binding.Username);
    }

    public Task<InstagramConnectPreparation> PrepareAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default) =>
        PrepareAsync(principal, new InstagramConnectionOptions(), cancellationToken);

    public async Task<InstagramConnectPreparation> PrepareAsync(
        VitreumPrincipal principal, InstagramConnectionOptions options,
        CancellationToken cancellationToken = default)
    {
        InstagramConnectAttempt? attempt;
        AccountBinding? binding;
        ProviderKeyScope? attemptKey;
        ProviderKeyScope? bindingKey;
        var createdProfile = false;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            attempt = await db.ConnectAttempts
                .AsNoTracking()
                .Where(candidate => candidate.TenantId == principal.TenantId &&
                                    candidate.OwnerUserId == principal.UserId)
                .FirstOrDefaultAsync(cancellationToken);
            binding = await db.AccountBindings
                .AsNoTracking()
                .Where(account => account.TenantId == principal.TenantId &&
                                  account.OwnerUserId == principal.UserId)
                .OrderByDescending(account => account.Connected)
                .ThenByDescending(account => account.AuthorizationGeneration)
                .FirstOrDefaultAsync(cancellationToken);
            var bindingApiKeyId = binding?.UserProviderConnectionId is Guid connectionId
                ? await db.UserProviderConnections
                    .Where(connection => connection.Id == connectionId)
                    .Select(connection => (Guid?)connection.ApiKeyId)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;
            bindingKey = await FindProviderKeyAsync(db, bindingApiKeyId, cancellationToken);
            attemptKey = await FindProviderKeyAsync(db, attempt?.ApiKeyId, cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        var connectedBinding = binding is { Connected: true } ? binding : null;
        if (attempt is not null && connectedBinding is null &&
            (attempt.ExpectedProviderAccountId is not null ||
             attempt.ExpectedPlatformUserId is not null))
        {
            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                var currentAttempt = await db.ConnectAttempts
                    .Where(candidate => candidate.TenantId == principal.TenantId &&
                                        candidate.OwnerUserId == principal.UserId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (currentAttempt is not null)
                {
                    currentAttempt.ClearExpectedIdentity();
                    await db.SaveChangesAsync(cancellationToken);
                    attempt = currentAttempt;
                }

                await uow.CompleteAsync(cancellationToken);
            }
        }

        if (attempt is null)
        {
            UserProviderConnection? existingProviderConnection = null;
            ProviderKeyScope? existingProviderKey = null;
            ProviderKeyScope? firstProviderKey = null;
            ProviderKeyScope? secondProviderKey = null;
            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                await EnsureProviderApiKeysAsync(db, cancellationToken);
                existingProviderConnection = await db.UserProviderConnections.AsNoTracking()
                    .FirstOrDefaultAsync(
                        connection => connection.TenantId == principal.TenantId &&
                                      connection.UserId == principal.UserId &&
                                      connection.Provider == ProviderApiKeyDefaults.Provider &&
                                      connection.Platform == ProviderApiKeyDefaults.Platform,
                        cancellationToken);
                if (existingProviderConnection is not null)
                {
                    existingProviderKey = RequireProviderKey(
                        await FindProviderKeyAsync(db, existingProviderConnection.ApiKeyId, cancellationToken));
                }
                else
                {
                    firstProviderKey = RequireProviderKey(
                        await FindProviderKeyAsync(db, ProviderApiKeyDefaults.FirstId, cancellationToken));
                    secondProviderKey = RequireProviderKey(
                        await FindProviderKeyAsync(db, ProviderApiKeyDefaults.SecondId, cancellationToken));
                }

                await uow.CompleteAsync(cancellationToken);
            }

            var selectedProviderKey = existingProviderKey;
            if (selectedProviderKey is null)
            {
                foreach (var candidateKey in new[] { firstProviderKey!, secondProviderKey! })
                {
                    if (CallProvider(principal.TenantId, candidateKey, () => _provider.HasConnectCapacity()))
                    {
                        selectedProviderKey = candidateKey;
                        break;
                    }
                }
            }
            else if (!CallProvider(principal.TenantId, selectedProviderKey, () => _provider.HasConnectCapacity()))
            {
                selectedProviderKey = null;
            }

            if (selectedProviderKey is null)
            {
                throw new BusinessException("social.provider_capacity_exhausted");
            }

            UserProviderConnection providerConnection;
            ProviderKeyScope connectionKey;
            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                providerConnection = await EnsureProviderConnectionAsync(
                    db, principal, selectedProviderKey.Id, cancellationToken);
                connectionKey = RequireProviderKey(
                    await FindProviderKeyAsync(db, providerConnection.ApiKeyId, cancellationToken));
                await uow.CompleteAsync(cancellationToken);
            }

            if (connectionKey.Id != selectedProviderKey.Id &&
                !CallProvider(principal.TenantId, connectionKey, () => _provider.HasConnectCapacity()))
            {
                throw new BusinessException("social.provider_capacity_exhausted");
            }

            var providerProfileId = binding?.ProviderProfileId;
            var expectedProviderAccountId = connectedBinding?.ProviderAccountId;
            var expectedPlatformUserId = connectedBinding?.PlatformUserId;

            if (connectedBinding is not null)
            {
                var existingProviderAccount = CallProvider(principal.TenantId, RequireProviderKey(bindingKey), () =>
                    _provider.GetInstagramAccount(
                        connectedBinding.ProviderProfileId,
                        connectedBinding.ProviderAccountId));

                if (existingProviderAccount is null)
                {
                    expectedProviderAccountId = null;
                }
            }

            if (string.IsNullOrWhiteSpace(providerProfileId))
            {
                providerProfileId = CallProvider(principal.TenantId, connectionKey, () =>
                    _provider.CreateProfile(
                        $"Vitreum {principal.TenantId:N}",
                        $"vitreum-profile:{principal.TenantId:N}"));
                createdProfile = true;
            }

            var candidate = new InstagramConnectAttempt(
                _guidGenerator.Create(),
                principal.TenantId,
                principal.UserId,
                providerConnection.ApiKeyId,
                providerProfileId,
                expectedProviderAccountId,
                expectedPlatformUserId);

            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                attempt = await db.ConnectAttempts
                    .Where(candidateAttempt => candidateAttempt.TenantId == principal.TenantId &&
                                               candidateAttempt.OwnerUserId == principal.UserId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (attempt is null)
                {
                    db.ConnectAttempts.Add(candidate);
                    await db.SaveChangesAsync(cancellationToken);
                    attempt = candidate;
                }
                attemptKey = RequireProviderKey(
                    await FindProviderKeyAsync(db, attempt.ApiKeyId, cancellationToken));

                await uow.CompleteAsync(cancellationToken);
            }
        }

        var resolvedAttemptKey = RequireProviderKey(attemptKey);

        InstagramConnectionSession connection;
        try
        {
            connection = CallProvider(principal.TenantId, resolvedAttemptKey, () =>
                _provider.StartInstagramConnection(
                    attempt.ProviderProfileId,
                    _environment.CallbackUrl,
                    attempt.ExpectedProviderAccountId,
                    attempt.ExpectedPlatformUserId, options));
        }
        catch (BusinessException) when (createdProfile)
        {
            try
            {
                CallProvider(principal.TenantId, resolvedAttemptKey, () =>
                {
                    _provider.DeleteProfile(attempt.ProviderProfileId);
                    return true;
                });
            }
            catch (BusinessException)
            {
                throw new BusinessException("social.profile_cleanup_failed");
            }

            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                var failedAttempt = await db.ConnectAttempts
                    .SingleOrDefaultAsync(candidate => candidate.Id == attempt.Id, cancellationToken);
                if (failedAttempt is not null)
                {
                    db.ConnectAttempts.Remove(failedAttempt);
                    await db.SaveChangesAsync(cancellationToken);
                }
                await uow.CompleteAsync(cancellationToken);
            }

            throw;
        }

        if (!string.IsNullOrWhiteSpace(connection.Id) && attempt.ConnectionId != connection.Id)
        {
            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                var currentAttempt = await db.ConnectAttempts
                    .SingleOrDefaultAsync(candidate => candidate.Id == attempt.Id, cancellationToken);
                if (currentAttempt is not null)
                {
                    currentAttempt.SetConnectionId(connection.Id);
                    await db.SaveChangesAsync(cancellationToken);
                }
                await uow.CompleteAsync(cancellationToken);
            }
        }

        return new InstagramConnectPreparation(connection.AuthUrl!, connection.Id);
    }

    public async Task<InstagramConnectionStatus> CompleteAsync(
        VitreumPrincipal principal,
        string providerProfileId,
        string providerAccountId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerProfileId) ||
            string.IsNullOrWhiteSpace(providerAccountId))
        {
            throw new BusinessException("social.callback_invalid");
        }

        InstagramConnectAttempt attempt;
        ProviderKeyScope attemptKey;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            attempt = await db.ConnectAttempts
                .AsNoTracking()
                .Where(candidate => candidate.TenantId == principal.TenantId &&
                                    candidate.OwnerUserId == principal.UserId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new BusinessException("social.connect_attempt_missing");
            attemptKey = RequireProviderKey(
                await FindProviderKeyAsync(db, attempt.ApiKeyId, cancellationToken));
            await uow.CompleteAsync(cancellationToken);
        }

        ValidateCallback(attempt, providerProfileId, providerAccountId);

        var providerAccount = CallProvider(principal.TenantId, attemptKey, () =>
            _provider.GetInstagramAccount(providerProfileId, providerAccountId));

        if (providerAccount is null)
        {
            throw new BusinessException("social.account_not_found");
        }

        if (!providerAccount.Healthy)
        {
            throw new BusinessException("social.account_unhealthy");
        }

        if (attempt.ExpectedPlatformUserId is not null &&
            !string.Equals(
                attempt.ExpectedPlatformUserId,
                providerAccount.PlatformUserId,
                StringComparison.Ordinal))
        {
            throw new BusinessException("social.account_mismatch");
        }

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            var currentAttempt = await db.ConnectAttempts
                .Where(candidate => candidate.TenantId == principal.TenantId &&
                                    candidate.OwnerUserId == principal.UserId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new BusinessException("social.connect_attempt_missing");

            ValidateCallback(currentAttempt, providerProfileId, providerAccountId);
            if (currentAttempt.ApiKeyId != attempt.ApiKeyId)
            {
                throw new BusinessException("social.provider_key_mismatch");
            }

            await LockProviderKeyAsync(db, currentAttempt.ApiKeyId, cancellationToken);

            if (currentAttempt.ExpectedPlatformUserId is not null &&
                !string.Equals(
                    currentAttempt.ExpectedPlatformUserId,
                    providerAccount.PlatformUserId,
                    StringComparison.Ordinal))
            {
                throw new BusinessException("social.account_mismatch");
            }

            await EnsureProviderBindingConflictAsync(
                db,
                principal,
                currentAttempt.ApiKeyId,
                providerAccount,
                cancellationToken);

            var connection = await EnsureProviderConnectionAsync(
                db, principal, currentAttempt.ApiKeyId, cancellationToken);
            if (connection.ApiKeyId != currentAttempt.ApiKeyId)
            {
                throw new BusinessException("social.provider_key_mismatch");
            }
            var binding = await FindPrincipalAccountBindingAsync(
                db, principal, connection.Id, providerAccount, cancellationToken);

            if (binding is null)
            {
                await EnsureCanAddAccountBindingAsync(db, principal, cancellationToken);
                binding = new AccountBinding(
                    _guidGenerator.Create(),
                    principal.TenantId,
                    principal.UserId,
                    connection.Id,
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId,
                    providerAccount.Username);
                db.AccountBindings.Add(binding);
            }
            else
            {
                if (!string.Equals(
                        binding.PlatformUserId,
                        providerAccount.PlatformUserId,
                        StringComparison.Ordinal))
                {
                    throw new BusinessException("social.account_mismatch");
                }

                binding.Reconnect(
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId);
            }

            binding.RecordProviderEvidence(
                providerAccount.Health?.Status,
                providerAccount.Health?.NeedsReconnect,
                null,
                DateTimeOffset.UtcNow,
                null,
                providerAccount.Username);

            db.ConnectAttempts.Remove(currentAttempt);
            await db.SaveChangesAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        await _advancedProfiles.ReconcileConnectedAccountAsync(principal, cancellationToken);
        return new InstagramConnectionStatus("connected", providerAccount.Username);
    }

    public async Task<InstagramConnectionStatus> RecoverExistingAsync(
        VitreumPrincipal principal,
        string providerProfileId,
        string providerAccountId,
        string expectedPlatformUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerProfileId) ||
            string.IsNullOrWhiteSpace(providerAccountId) ||
            string.IsNullOrWhiteSpace(expectedPlatformUserId))
        {
            throw new BusinessException("social.recovery_invalid");
        }

        InstagramConnectAttempt? attempt;
        ProviderKeyScope apiKey;
        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            attempt = await db.ConnectAttempts
                .Where(candidate => candidate.TenantId == principal.TenantId &&
                                    candidate.OwnerUserId == principal.UserId)
                .FirstOrDefaultAsync(cancellationToken);
            var connection = await EnsureProviderConnectionAsync(
                db,
                principal,
                attempt?.ApiKeyId,
                cancellationToken);
            if (attempt is not null && connection.ApiKeyId != attempt.ApiKeyId)
            {
                throw new BusinessException("social.provider_key_mismatch");
            }
            apiKey = RequireProviderKey(
                await FindProviderKeyAsync(db, connection.ApiKeyId, cancellationToken));
            await uow.CompleteAsync(cancellationToken);
        }

        var providerAccount = CallProvider(principal.TenantId, apiKey, () =>
            _provider.GetInstagramAccount(providerProfileId, providerAccountId));

        if (providerAccount is null)
        {
            throw new BusinessException("social.account_not_found");
        }

        if (!providerAccount.Healthy)
        {
            throw new BusinessException("social.account_unhealthy");
        }

        if (!string.Equals(
                expectedPlatformUserId,
                providerAccount.PlatformUserId,
                StringComparison.Ordinal))
        {
            throw new BusinessException("social.account_mismatch");
        }

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();

            attempt = await db.ConnectAttempts
                .Where(candidate => candidate.TenantId == principal.TenantId &&
                                    candidate.OwnerUserId == principal.UserId)
                .FirstOrDefaultAsync(cancellationToken);
            var connection = await EnsureProviderConnectionAsync(
                db,
                principal,
                attempt?.ApiKeyId,
                cancellationToken);
            if (attempt is not null && connection.ApiKeyId != attempt.ApiKeyId)
            {
                throw new BusinessException("social.provider_key_mismatch");
            }
            if (connection.ApiKeyId != apiKey.Id)
            {
                throw new BusinessException("social.provider_key_mismatch");
            }

            await LockProviderKeyAsync(db, connection.ApiKeyId, cancellationToken);

            await EnsureProviderBindingConflictAsync(
                db,
                principal,
                connection.ApiKeyId,
                providerAccount,
                cancellationToken);

            var binding = await FindPrincipalAccountBindingAsync(
                db, principal, connection.Id, providerAccount, cancellationToken);

            if (binding is null)
            {
                await EnsureCanAddAccountBindingAsync(db, principal, cancellationToken);
                binding = new AccountBinding(
                    _guidGenerator.Create(),
                    principal.TenantId,
                    principal.UserId,
                    connection.Id,
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId,
                    providerAccount.Username);
                db.AccountBindings.Add(binding);
            }
            else
            {
                if (!string.Equals(
                        binding.PlatformUserId,
                        providerAccount.PlatformUserId,
                        StringComparison.Ordinal))
                {
                    throw new BusinessException("social.account_mismatch");
                }

                binding.Reconnect(
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId);
            }

            binding.RecordProviderEvidence(
                providerAccount.Health?.Status,
                providerAccount.Health?.NeedsReconnect,
                null,
                DateTimeOffset.UtcNow,
                null,
                providerAccount.Username);

            if (attempt is not null)
            {
                db.ConnectAttempts.Remove(attempt);
            }

            await db.SaveChangesAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        await _advancedProfiles.ReconcileConnectedAccountAsync(principal, cancellationToken);
        return new InstagramConnectionStatus("connected", providerAccount.Username);
    }

    public async Task DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        AccountBinding? binding;
        ProviderKeyScope? apiKey = null;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.AccountBindings
                .AsNoTracking()
                .Where(account => account.TenantId == principal.TenantId &&
                                  account.OwnerUserId == principal.UserId &&
                                  account.Connected)
                .OrderByDescending(account => account.AuthorizationGeneration)
                .FirstOrDefaultAsync(cancellationToken);
            var apiKeyId = binding?.UserProviderConnectionId is Guid connectionId
                ? await db.UserProviderConnections
                    .Where(connection => connection.Id == connectionId)
                    .Select(connection => (Guid?)connection.ApiKeyId)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;
            apiKey = await FindProviderKeyAsync(db, apiKeyId, cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        if (binding is null || !binding.Connected)
        {
            return;
        }

        CallProvider(principal.TenantId, RequireProviderKey(apiKey), () =>
        {
            _provider.DisconnectAccount(binding.ProviderAccountId);
            return true;
        });

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            var current = await db.AccountBindings
                .SingleOrDefaultAsync(
                    account => account.TenantId == principal.TenantId &&
                               account.OwnerUserId == principal.UserId &&
                               account.Id == binding.Id,
                    cancellationToken);
            if (current is not null &&
                current.Connected &&
                string.Equals(
                    current.ProviderAccountId,
                    binding.ProviderAccountId,
                    StringComparison.Ordinal))
            {
                current.MarkDisconnected();
                current.RecordProviderEvidence(
                    "disconnected",
                    false,
                    null,
                    DateTimeOffset.UtcNow,
                    null);
                await db.SaveChangesAsync(cancellationToken);
            }

            await uow.CompleteAsync(cancellationToken);
        }
    }

    private static void ValidateCallback(
        InstagramConnectAttempt attempt,
        string providerProfileId,
        string providerAccountId)
    {
        if (!string.Equals(
                attempt.ProviderProfileId,
                providerProfileId,
                StringComparison.Ordinal) ||
            (attempt.ExpectedProviderAccountId is not null &&
             !string.Equals(
                 attempt.ExpectedProviderAccountId,
                 providerAccountId,
                 StringComparison.Ordinal)))
        {
            throw new BusinessException("social.account_mismatch");
        }
    }

    private async Task<UserProviderConnection> EnsureProviderConnectionAsync(
        VitreumSocialDbContext db,
        VitreumPrincipal principal,
        Guid? assignedApiKeyId,
        CancellationToken cancellationToken)
    {
        await EnsureProviderApiKeysAsync(db, cancellationToken);

        var existing = await db.UserProviderConnections.FirstOrDefaultAsync(
            connection => connection.TenantId == principal.TenantId &&
                          connection.UserId == principal.UserId &&
                          connection.Provider == ProviderApiKeyDefaults.Provider &&
                          connection.Platform == ProviderApiKeyDefaults.Platform,
            cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var connectionId = _guidGenerator.Create();
        var apiKeyId = assignedApiKeyId ?? ProviderApiKeyDefaults.FirstId;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "VitreumUserProviderConnections"
                ("Id", "TenantId", "UserId", "ApiKeyId", "Provider", "Platform")
            VALUES
                ({connectionId}, {principal.TenantId}, {principal.UserId}, {apiKeyId},
                 {ProviderApiKeyDefaults.Provider}, {ProviderApiKeyDefaults.Platform})
            ON CONFLICT ("TenantId", "UserId", "Provider", "Platform") DO NOTHING
            """, cancellationToken);

        return await db.UserProviderConnections.SingleAsync(
            connection => connection.TenantId == principal.TenantId &&
                          connection.UserId == principal.UserId &&
                          connection.Provider == ProviderApiKeyDefaults.Provider &&
                          connection.Platform == ProviderApiKeyDefaults.Platform,
            cancellationToken);
    }

    private static Task<int> EnsureProviderApiKeysAsync(
        VitreumSocialDbContext db,
        CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "VitreumProviderApiKeys"
                ("Id", "Provider", "Alias", "SecretReference", "WebhookSecretReference")
            VALUES
                ('0193a420-0001-7000-8000-000000000001', 'zernio', 'instagramProvider_1',
                 'private/credentials/zernio.api_key', 'private/credentials/zernio.webhook_secret_1'),
                ('0193a420-0002-7000-8000-000000000002', 'zernio', 'instagramProvider_2',
                 'private/credentials/instagramProvider_2', 'private/credentials/zernio.webhook_secret_2')
            ON CONFLICT ("Provider", "Alias") DO NOTHING
            """, cancellationToken);

    private static async Task<AccountBinding?> FindPrincipalAccountBindingAsync(
        VitreumSocialDbContext db,
        VitreumPrincipal principal,
        Guid connectionId,
        InstagramConnectedAccount providerAccount,
        CancellationToken cancellationToken)
    {
        return await db.AccountBindings
            .Where(account => account.TenantId == principal.TenantId &&
                              account.OwnerUserId == principal.UserId &&
                              account.UserProviderConnectionId == connectionId &&
                              (account.ProviderAccountId == providerAccount.AccountId ||
                               account.PlatformUserId == providerAccount.PlatformUserId))
            .OrderByDescending(account => account.Connected)
            .ThenByDescending(account => account.AuthorizationGeneration)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task EnsureCanAddAccountBindingAsync(
        VitreumSocialDbContext db,
        VitreumPrincipal principal,
        CancellationToken cancellationToken)
    {
        var hasBinding = await db.AccountBindings.AnyAsync(
            account => account.TenantId == principal.TenantId &&
                       account.OwnerUserId == principal.UserId &&
                       account.Connected,
            cancellationToken);
        if (hasBinding && !await _productOwnerIdentity.IsProductOwnerAsync(principal, cancellationToken))
        {
            throw new BusinessException("social.account_mismatch");
        }
    }

    private async Task EnsureProviderBindingConflictAsync(
        VitreumSocialDbContext db,
        VitreumPrincipal principal,
        Guid apiKeyId,
        InstagramConnectedAccount providerAccount,
        CancellationToken cancellationToken)
    {
        using (_tenantFilter.Disable())
        {
            var conflicts = await (
                from account in db.AccountBindings
                join connection in db.UserProviderConnections
                    on account.UserProviderConnectionId equals (Guid?)connection.Id
                where connection.ApiKeyId == apiKeyId &&
                      (account.TenantId != principal.TenantId ||
                       account.OwnerUserId == null ||
                       account.OwnerUserId != principal.UserId) &&
                      (account.ProviderAccountId == providerAccount.AccountId ||
                       account.PlatformUserId == providerAccount.PlatformUserId)
                select account.Id).AnyAsync(cancellationToken);
            if (conflicts)
            {
                throw new BusinessException("social.account_already_bound");
            }
        }
    }

    private static async Task<ProviderKeyScope?> FindProviderKeyAsync(
        VitreumSocialDbContext db,
        Guid? apiKeyId,
        CancellationToken cancellationToken)
    {
        if (apiKeyId is null)
        {
            return null;
        }

        return await db.ProviderApiKeys
            .Where(key => key.Id == apiKeyId)
            .Select(key => new ProviderKeyScope(key.Id, key.SecretReference))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static async Task<ProviderKeyScope> LockProviderKeyAsync(
        VitreumSocialDbContext db,
        Guid apiKeyId,
        CancellationToken cancellationToken)
    {
        var lockedId = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "VitreumProviderApiKeys" WHERE "Id" = {apiKeyId} FOR UPDATE
            """).FirstOrDefaultAsync(cancellationToken);
        if (lockedId != apiKeyId)
        {
            throw new BusinessException("social.provider_key_unconfigured");
        }
        return RequireProviderKey(await FindProviderKeyAsync(db, apiKeyId, cancellationToken));
    }

    private static ProviderKeyScope RequireProviderKey(ProviderKeyScope? key) =>
        key ?? throw new BusinessException("social.provider_key_unconfigured");

    private static T CallProvider<T>(Guid tenantId, ProviderKeyScope key, Func<T> action)
    {
        using var providerScope = SocialProviderCallContext.Enter(tenantId, key.Id, key.SecretReference);
        try
        {
            return action();
        }
        catch (SocialProviderException exception)
        {
            throw new BusinessException($"social.{exception.Code}");
        }
    }
}
