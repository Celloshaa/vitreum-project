using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Vitreum.Identity;

namespace Vitreum.Social;

internal interface IAdvancedProfileService
{
    Task<AdvancedBrowserContext> GetContextAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<AdvancedStatusSnapshot> RecordNativeCheckAsync(
        VitreumPrincipal principal,
        AdvancedNativeCheck check,
        CancellationToken cancellationToken = default);

    Task<AdvancedStatusSnapshot> ReconcileConnectedAccountAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<AdvancedStatusSnapshot> DeactivateAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);
}

internal sealed class AdvancedProfileService(
    IDbContextProvider<VitreumSocialDbContext> dbContextProvider,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager unitOfWorkManager,
    IGuidGenerator guidGenerator) : IAdvancedProfileService
{
    public async Task<AdvancedBrowserContext> GetContextAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var db = await dbContextProvider.GetDbContextAsync();
            var context = await LoadAsync(db, principal, cancellationToken);
            await uow.CompleteAsync(cancellationToken);
            return context;
        }
    }

    public async Task<AdvancedStatusSnapshot> RecordNativeCheckAsync(
        VitreumPrincipal principal,
        AdvancedNativeCheck check,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(check.SourceId) ||
            string.IsNullOrWhiteSpace(check.NativeState))
        {
            return (await GetContextAsync(principal, cancellationToken)).Status;
        }

        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await dbContextProvider.GetDbContextAsync();
            var context = await LoadAsync(db, principal, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var settings = context.PersistedSettings;

            AdvancedProfile? authenticatedProfile = null;
            if (IsAuthenticated(check.NativeState))
            {
                (settings, authenticatedProfile) = await ApplyAuthenticatedAsync(
                    db,
                    principal,
                    context,
                    settings,
                    check,
                    now,
                    cancellationToken);
            }
            else
            {
                ApplyNonAuthenticated(context.SelectedProfile, check, now);
            }

            await db.SaveChangesAsync(cancellationToken);
            var effectiveSettings = settings ?? context.Settings;
            var profiles = context.Profiles;
            if (authenticatedProfile is not null &&
                profiles.All(profile => profile.Id != authenticatedProfile.Id))
            {
                profiles = [.. profiles, authenticatedProfile];
            }
            var selected = ResolveSelected(profiles, settings);
            var status = Derive(effectiveSettings, selected, context.Connection);
            await uow.CompleteAsync(cancellationToken);
            return status;
        }
    }

    public async Task<AdvancedStatusSnapshot> ReconcileConnectedAccountAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await dbContextProvider.GetDbContextAsync();
            var context = await LoadAsync(db, principal, cancellationToken);
            if (context.PersistedSettings is not null &&
                context.SelectedProfile is not null &&
                IsMismatch(context.SelectedProfile, context.Connection) &&
                context.PersistedSettings.Active)
            {
                context.PersistedSettings.SetActive(false);
                await db.SaveChangesAsync(cancellationToken);
            }

            await uow.CompleteAsync(cancellationToken);
            return context.PersistedSettings is null
                ? Derive(context.Settings, context.SelectedProfile, context.Connection)
                : Derive(
                    context.PersistedSettings,
                    context.SelectedProfile,
                    context.Connection);
        }
    }

    public async Task<AdvancedStatusSnapshot> DeactivateAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        using (currentTenant.Change(principal.TenantId))
        using (var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await dbContextProvider.GetDbContextAsync();
            var context = await LoadAsync(db, principal, cancellationToken);
            if (context.PersistedSettings is not null && context.PersistedSettings.Active)
            {
                context.PersistedSettings.SetActive(false);
                await db.SaveChangesAsync(cancellationToken);
            }

            await uow.CompleteAsync(cancellationToken);
            return context.PersistedSettings is null
                ? Derive(context.Settings, context.SelectedProfile, context.Connection)
                : Derive(
                    context.PersistedSettings,
                    context.SelectedProfile,
                    context.Connection);
        }
    }

    private async Task<(AdvancedSettings? Settings, AdvancedProfile? Profile)> ApplyAuthenticatedAsync(
        VitreumSocialDbContext db,
        VitreumPrincipal principal,
        AdvancedBrowserContext context,
        AdvancedSettings? settings,
        AdvancedNativeCheck check,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var verifiedId = check.VerifiedInstagramUserId?.Trim();
        if (string.IsNullOrWhiteSpace(verifiedId) || !IsSafeVerifiedInstagramId(verifiedId))
        {
            return (settings, null);
        }

        var currentSelectedId = settings?.SelectedProfileId;
        if (currentSelectedId != check.ExpectedSelectedProfileId)
        {
            return (settings, null);
        }

        var profile = context.Profiles.FirstOrDefault(candidate =>
            candidate.TenantId == principal.TenantId &&
            candidate.UserId == principal.UserId &&
            string.Equals(
                candidate.VerifiedInstagramUserId,
                verifiedId,
                StringComparison.Ordinal));

        if (profile is not null && IsStale(profile, check))
        {
            return (settings, null);
        }

        if (profile is not null &&
            context.SelectedProfile is not null &&
            profile.Id != context.SelectedProfile.Id &&
            !check.AllowSelectionChange)
        {
            return (settings, null);
        }

        var canonicalReference = ProfileReference(principal.UserId, verifiedId);
        var returnedReference = IsCanonicalReference(check.ProfileReference, principal.UserId, verifiedId)
            ? check.ProfileReference!
            : canonicalReference;

        if (profile is null)
        {
            profile = new AdvancedProfile(
                guidGenerator.Create(),
                principal.TenantId,
                principal.UserId,
                verifiedId,
                check.Username,
                returnedReference);
            db.AdvancedProfiles.Add(profile);
        }
        else
        {
            profile.UpdateIdentity(check.Username, returnedReference);
        }

        if (settings is null)
        {
            settings = new AdvancedSettings(principal.TenantId, principal.UserId);
            db.AdvancedSettings.Add(settings);
        }

        if (settings.SelectedProfileId != profile.Id)
        {
            settings.Select(profile.Id);
        }

        var mismatch = IsMismatch(profile, context.Connection);
        settings.SetActive(!mismatch);
        profile.RecordCheck(
            AdvancedCheckStates.Valid,
            check.Reason,
            now,
            check.OccurredAt,
            check.SourceId.Trim());
        return (settings, profile);
    }

    private static void ApplyNonAuthenticated(
        AdvancedProfile? selected,
        AdvancedNativeCheck check,
        DateTimeOffset now)
    {
        if (selected is null || check.AllowSelectionChange)
        {
            return;
        }

        if (check.ExpectedSelectedProfileId is { } expected &&
            expected != selected.Id)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(check.VerifiedInstagramUserId) &&
            !string.Equals(
                selected.VerifiedInstagramUserId,
                check.VerifiedInstagramUserId.Trim(),
                StringComparison.Ordinal))
        {
            return;
        }

        var state = check.NativeState switch
        {
            "wrong_account" => AdvancedCheckStates.WrongAccount,
            "challenge" or "challenge_required" => AdvancedCheckStates.Challenge,
            "logged_out" => AdvancedCheckStates.LoggedOut,
            "expired" => AdvancedCheckStates.Expired,
            "reauth_required" => AdvancedCheckStates.TemporaryUnknown,
            "temporary_unknown" or "unavailable" => AdvancedCheckStates.TemporaryUnknown,
            "unchecked" => AdvancedCheckStates.Unchecked,
            _ => null
        };
        if (state is null)
        {
            return;
        }

        if (check.NativeState == "reauth_required" &&
            !string.Equals(selected.CheckState, AdvancedCheckStates.Valid, StringComparison.Ordinal))
        {
            return;
        }

        if (IsStale(selected, check))
        {
            return;
        }

        var reason = string.IsNullOrWhiteSpace(check.Reason)
            ? check.NativeState
            : check.Reason.Trim();
        selected.RecordCheck(state, reason, now, check.OccurredAt, check.SourceId.Trim());
    }

    private static bool IsStale(AdvancedProfile profile, AdvancedNativeCheck check)
    {
        if (string.Equals(profile.CheckSourceId, check.SourceId.Trim(), StringComparison.Ordinal))
        {
            return true;
        }

        return check.OccurredAt is { } occurredAt &&
               profile.CheckOccurredAt is { } storedOccurredAt &&
               occurredAt < storedOccurredAt;
    }

    private static bool IsAuthenticated(string state) =>
        string.Equals(state, "authenticated", StringComparison.Ordinal);

    private static AdvancedProfile? ResolveSelected(
        IReadOnlyList<AdvancedProfile> profiles,
        AdvancedSettings? settings)
    {
        if (settings?.SelectedProfileId is not Guid selectedId)
        {
            return null;
        }

        return profiles.FirstOrDefault(profile => profile.Id == selectedId);
    }

    private static async Task<AdvancedBrowserContext> LoadAsync(
        VitreumSocialDbContext db,
        VitreumPrincipal principal,
        CancellationToken cancellationToken)
    {
        var persistedSettings = await db.AdvancedSettings.SingleOrDefaultAsync(
            settings => settings.TenantId == principal.TenantId &&
                        settings.UserId == principal.UserId,
            cancellationToken);
        var profiles = await db.AdvancedProfiles
            .Where(profile => profile.TenantId == principal.TenantId &&
                              profile.UserId == principal.UserId)
            .OrderByDescending(profile => profile.CheckedAt)
            .ToListAsync(cancellationToken);
        var settings = persistedSettings ?? new AdvancedSettings(principal.TenantId, principal.UserId);
        var selected = ResolveSelected(profiles, persistedSettings);
        var binding = await db.AccountBindings
            .AsNoTracking()
            .Where(account => account.TenantId == principal.TenantId &&
                              account.OwnerUserId == principal.UserId)
            .OrderByDescending(account => account.Connected)
            .ThenByDescending(account => account.AuthorizationGeneration)
            .FirstOrDefaultAsync(cancellationToken);
        var connection = binding is null
            ? null
            : new AdvancedConnectedAccountEvidence(
                binding.Id,
                binding.Connected,
                ProvedConnected(binding),
                binding.Username,
                binding.NativeIdentityNamespace,
                binding.VerifiedNativeAccountId,
                binding.AuthorizationGeneration);
        var status = Derive(settings, selected, connection);
        return new AdvancedBrowserContext(
            persistedSettings,
            settings,
            selected,
            profiles,
            connection,
            status);
    }

    internal static bool ProvedConnected(AccountBinding binding)
    {
        return binding.IsProvedConnected;
    }

    internal static bool IsMismatch(
        AdvancedProfile profile,
        AdvancedConnectedAccountEvidence? connection)
    {
        if (connection is not { ProvedConnected: true } ||
            !string.Equals(
                connection.NativeIdentityNamespace,
                ProviderApiKeyDefaults.Platform,
                StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(connection.VerifiedNativeAccountId))
        {
            return false;
        }

        return !string.Equals(
            profile.VerifiedInstagramUserId,
            connection.VerifiedNativeAccountId,
            StringComparison.Ordinal);
    }

    private static AdvancedStatusSnapshot Derive(
        AdvancedSettings settings,
        AdvancedProfile? selected,
        AdvancedConnectedAccountEvidence? connection)
    {
        if (selected is null)
        {
            return new AdvancedStatusSnapshot(
                "unchecked",
                AdvancedStatusMessages.Unchecked,
                false,
                false,
                null,
                null,
                null,
                null,
                null,
                null,
                null);
        }

        var mismatch = IsMismatch(selected, connection);
        if (!settings.Active)
        {
            return Snapshot(
                selected,
                mismatch ? "mismatch" : "inactive",
                mismatch ? AdvancedStatusMessages.Mismatch : AdvancedStatusMessages.Inactive,
                active: false);
        }

        if (mismatch)
        {
            return Snapshot(
                selected,
                "mismatch",
                AdvancedStatusMessages.Mismatch,
                active: false);
        }

        return selected.CheckState switch
        {
            AdvancedCheckStates.Valid => Snapshot(selected, "active", null, active: true),
            AdvancedCheckStates.LoggedOut => Snapshot(
                selected,
                "logged_out",
                AdvancedStatusMessages.LoginRequired,
                active: false),
            AdvancedCheckStates.Expired => Snapshot(
                selected,
                "expired",
                AdvancedStatusMessages.LoginRequired,
                active: false),
            AdvancedCheckStates.Challenge => Snapshot(
                selected,
                "challenge",
                AdvancedStatusMessages.Challenge,
                active: false),
            AdvancedCheckStates.WrongAccount => Snapshot(
                selected,
                "wrong_account",
                connection is { Connected: true }
                    ? AdvancedStatusMessages.WrongAccountConnected
                    : AdvancedStatusMessages.WrongAccountSelected,
                active: false),
            AdvancedCheckStates.TemporaryUnknown => Snapshot(
                selected,
                "temporary_unknown",
                string.Equals(
                    selected.CheckReason,
                    "reauth_required",
                    StringComparison.Ordinal)
                    ? AdvancedStatusMessages.ReauthRequired
                    : AdvancedStatusMessages.TemporaryUnknown,
                active: false),
            AdvancedCheckStates.Unchecked => Snapshot(
                selected,
                "unchecked",
                AdvancedStatusMessages.Unchecked,
                active: false),
            _ => Snapshot(
                selected,
                "temporary_unknown",
                AdvancedStatusMessages.TemporaryUnknown,
                active: false)
        };
    }

    private static AdvancedStatusSnapshot Snapshot(
        AdvancedProfile profile,
        string state,
        string? message,
        bool active) =>
        new(
            state,
            message,
            active,
            true,
            profile.Username,
            profile.VerifiedInstagramUserId,
            profile.ProfileReference,
            profile.CheckReason,
            profile.CheckedAt,
            profile.CheckOccurredAt,
            profile.CheckSourceId);

    private static bool IsSafeVerifiedInstagramId(string value) =>
        value.All(char.IsAsciiDigit) ||
        Guid.TryParseExact(value, "D", out _);

    private static bool IsCanonicalReference(
        string? reference,
        Guid userId,
        string verifiedInstagramId)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        return string.Equals(
            reference,
            ProfileReference(userId, verifiedInstagramId),
            StringComparison.Ordinal);
    }

    internal static string ProfileReference(Guid userId, string verifiedInstagramId) =>
        $"{userId:N}/account_{verifiedInstagramId}";
}
