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

    Task<InstagramConnectionIdentity?> GetIdentityAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<string?> GetBoundPlatformUserIdAsync(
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
    private readonly IDbContextProvider<VitreumSocialDbContext> _dbContextProvider;
    private readonly IDataFilter<IMultiTenant> _tenantFilter;
    private readonly ICurrentTenant _currentTenant;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IInstagramProviderConnectionPort _provider;
    private readonly InstagramConnectionEnvironment _environment;

    public InstagramConnectionService(
        IDbContextProvider<VitreumSocialDbContext> dbContextProvider,
        IDataFilter<IMultiTenant> tenantFilter,
        ICurrentTenant currentTenant,
        IGuidGenerator guidGenerator,
        IUnitOfWorkManager unitOfWorkManager,
        IInstagramProviderConnectionPort provider,
        InstagramConnectionEnvironment environment)
    {
        _dbContextProvider = dbContextProvider;
        _tenantFilter = tenantFilter;
        _currentTenant = currentTenant;
        _guidGenerator = guidGenerator;
        _unitOfWorkManager = unitOfWorkManager;
        _provider = provider;
        _environment = environment;
    }

    public async Task<InstagramConnectionStatus> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        InstagramAccountBinding? binding;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        if (binding is null || !binding.Connected)
        {
            return new InstagramConnectionStatus("disconnected", null);
        }

        var account = CallProvider(principal.TenantId, () =>
            _provider.GetInstagramAccount(binding.ProviderProfileId, binding.ProviderAccountId));

        return account is { Healthy: true }
            ? new InstagramConnectionStatus("connected", account.Username)
            : new InstagramConnectionStatus("needs_reconnect", null);
    }

    public async Task<InstagramConnectionIdentity?> GetIdentityAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        InstagramAccountBinding? binding;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        if (binding is null || !binding.Connected)
        {
            return null;
        }

        var account = CallProvider(principal.TenantId, () =>
            _provider.GetInstagramAccount(binding.ProviderProfileId, binding.ProviderAccountId));

        if (account is not { Healthy: true })
        {
            return null;
        }

        if (!string.Equals(
                binding.PlatformUserId,
                account.PlatformUserId,
                StringComparison.Ordinal))
        {
            throw new BusinessException("social.account_mismatch");
        }

        return new InstagramConnectionIdentity(account.Username, account.PlatformUserId);
    }

    public async Task<string?> GetBoundPlatformUserIdAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        InstagramAccountBinding? binding;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        return binding is { Connected: true } &&
               !string.IsNullOrWhiteSpace(binding.PlatformUserId)
            ? binding.PlatformUserId
            : null;
    }

    public Task<InstagramConnectPreparation> PrepareAsync(VitreumPrincipal principal, CancellationToken cancellationToken = default) =>
        PrepareAsync(principal, new InstagramConnectionOptions(), cancellationToken);

    public async Task<InstagramConnectPreparation> PrepareAsync(
        VitreumPrincipal principal, InstagramConnectionOptions options,
        CancellationToken cancellationToken = default)
    {
        InstagramConnectAttempt? attempt;
        InstagramAccountBinding? binding;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            attempt = await db.ConnectAttempts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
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
                var currentAttempt = await db.ConnectAttempts.SingleOrDefaultAsync(cancellationToken);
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
            var providerProfileId = binding?.ProviderProfileId;
            var expectedProviderAccountId = connectedBinding?.ProviderAccountId;
            var expectedPlatformUserId = connectedBinding?.PlatformUserId;

            if (connectedBinding is not null)
            {
                var existingProviderAccount = CallProvider(principal.TenantId, () =>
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
                providerProfileId = CallProvider(principal.TenantId, () =>
                    _provider.CreateProfile(
                        $"Vitreum {principal.TenantId:N}",
                        $"vitreum-profile:{principal.TenantId:N}"));
            }

            var candidate = new InstagramConnectAttempt(
                _guidGenerator.Create(),
                principal.TenantId,
                providerProfileId,
                expectedProviderAccountId,
                expectedPlatformUserId);

            using (_currentTenant.Change(principal.TenantId))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var db = await _dbContextProvider.GetDbContextAsync();
                attempt = await db.ConnectAttempts.SingleOrDefaultAsync(cancellationToken);
                if (attempt is null)
                {
                    db.ConnectAttempts.Add(candidate);
                    await db.SaveChangesAsync(cancellationToken);
                    attempt = candidate;
                }

                await uow.CompleteAsync(cancellationToken);
            }
        }

        var connection = CallProvider(principal.TenantId, () =>
            _provider.StartInstagramConnection(
                attempt.ProviderProfileId,
                _environment.CallbackUrl,
                attempt.ExpectedProviderAccountId,
                attempt.ExpectedPlatformUserId, options));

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

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            attempt = await db.ConnectAttempts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new BusinessException("social.connect_attempt_missing");
            await uow.CompleteAsync(cancellationToken);
        }

        ValidateCallback(attempt, providerProfileId, providerAccountId);

        var providerAccount = CallProvider(principal.TenantId, () =>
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
            var currentAttempt = await db.ConnectAttempts.SingleOrDefaultAsync(cancellationToken)
                ?? throw new BusinessException("social.connect_attempt_missing");

            ValidateCallback(currentAttempt, providerProfileId, providerAccountId);

            if (currentAttempt.ExpectedPlatformUserId is not null &&
                !string.Equals(
                    currentAttempt.ExpectedPlatformUserId,
                    providerAccount.PlatformUserId,
                    StringComparison.Ordinal))
            {
                throw new BusinessException("social.account_mismatch");
            }

            using (_tenantFilter.Disable())
            {
                var conflicts = await db.InstagramAccounts.AnyAsync(
                    account =>
                        account.TenantId != principal.TenantId &&
                        (account.ProviderAccountId == providerAccount.AccountId ||
                         account.PlatformUserId == providerAccount.PlatformUserId),
                    cancellationToken);

                if (conflicts)
                {
                    throw new BusinessException("social.account_already_bound");
                }
            }

            var binding = await db.InstagramAccounts.SingleOrDefaultAsync(cancellationToken);
            if (binding is null)
            {
                binding = new InstagramAccountBinding(
                    _guidGenerator.Create(),
                    principal.TenantId,
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId);
                db.InstagramAccounts.Add(binding);
            }
            else
            {
                binding.Reconnect(
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId);
            }

            db.ConnectAttempts.Remove(currentAttempt);
            await db.SaveChangesAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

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

        var providerAccount = CallProvider(principal.TenantId, () =>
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

            using (_tenantFilter.Disable())
            {
                var conflicts = await db.InstagramAccounts.AnyAsync(
                    account =>
                        account.TenantId != principal.TenantId &&
                        (account.ProviderAccountId == providerAccount.AccountId ||
                         account.PlatformUserId == providerAccount.PlatformUserId),
                    cancellationToken);

                if (conflicts)
                {
                    throw new BusinessException("social.account_already_bound");
                }
            }

            var binding = await db.InstagramAccounts.SingleOrDefaultAsync(cancellationToken);
            if (binding is not null &&
                !string.Equals(
                    binding.PlatformUserId,
                    providerAccount.PlatformUserId,
                    StringComparison.Ordinal))
            {
                throw new BusinessException("social.account_mismatch");
            }

            if (binding is null)
            {
                binding = new InstagramAccountBinding(
                    _guidGenerator.Create(),
                    principal.TenantId,
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId);
                db.InstagramAccounts.Add(binding);
            }
            else
            {
                binding.Reconnect(
                    providerProfileId,
                    providerAccount.AccountId,
                    providerAccount.PlatformUserId);
            }

            var attempt = await db.ConnectAttempts.SingleOrDefaultAsync(cancellationToken);
            if (attempt is not null)
            {
                db.ConnectAttempts.Remove(attempt);
            }

            await db.SaveChangesAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        return new InstagramConnectionStatus("connected", providerAccount.Username);
    }

    public async Task DisconnectAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        InstagramAccountBinding? binding;

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            binding = await db.InstagramAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        if (binding is null || !binding.Connected)
        {
            return;
        }

        CallProvider(principal.TenantId, () =>
        {
            _provider.DisconnectAccount(binding.ProviderAccountId);
            return true;
        });

        using (_currentTenant.Change(principal.TenantId))
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await _dbContextProvider.GetDbContextAsync();
            var current = await db.InstagramAccounts.SingleOrDefaultAsync(cancellationToken);
            if (current is not null &&
                current.Connected &&
                string.Equals(
                    current.ProviderAccountId,
                    binding.ProviderAccountId,
                    StringComparison.Ordinal))
            {
                current.MarkDisconnected();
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

    private static T CallProvider<T>(Guid tenantId, Func<T> action)
    {
        using var providerScope = SocialProviderCallContext.Enter(tenantId);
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
