using System.Collections.Concurrent;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Vitreum.Identity;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record CalendarActor(
    Guid TenantId,
    Guid OwnerUserId,
    bool IsOwner,
    Guid? SourceTurnId = null,
    int? StepIndex = null,
    Guid? CommandId = null,
    string? Platform = null,
    Guid? BindingId = null,
    string? CounterpartyNativeId = null,
    string? InteractionType = null,
    string? ProviderMessageId = null);

internal sealed record ResolvedCalendarActor(
    Guid TenantId,
    Guid OwnerUserId,
    bool IsOwner,
    Guid? ConversationId,
    Guid? MessageId,
    Guid? SourceTurnId,
    int? StepIndex,
    Guid? CommandId,
    long? BindingGeneration);

internal sealed class CalendarScopeException : Exception
{
    public CalendarScopeException(string message)
        : base(message)
    {
    }
}

internal sealed record CalendarAccess(
    string? AccessToken,
    string? CalendarId,
    bool SetupFailed,
    CalendarOperationResultDto? Failure)
{
    public bool Usable => Failure is null && AccessToken is not null && CalendarId is not null;
}

public sealed partial class CalendarService(
    IDbContextProvider<VitreumAdminDbContext> contexts,
    IUnitOfWorkManager units,
    ICurrentTenant currentTenant,
    IDataProtectionProvider dataProtectionProvider,
    IGoogleOAuthTokenClient tokens,
    IGoogleCalendarClient google,
    IAccountBindingReader bindings,
    ILogger<CalendarService> logger) : IGoogleCalendarGrantSink
{
    private const string CalendarSummaryTitle = "Vitreum";
    private const string StatusDisconnected = "disconnected";
    private const string StatusNeedsReconnect = "needs_reconnect";
    private const string StatusProvisioning = "provisioning";
    private const string StatusAmbiguous = "ambiguous";
    private const string StatusReady = "ready";
    private const string StatusSetupFailed = "setup_failed";
    private const string StatusRecoveryFailed = "recovery_failed";

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ProvisionLocks =
        new(StringComparer.Ordinal);
    private static readonly Action<ILogger, Guid, string, Exception?> LogCalendarFailure =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogCalendarFailure)),
            "Calendar provider call failed for tenant {TenantId} with category {Category}.");

    private readonly IDataProtector _protector =
        dataProtectionProvider.CreateProtector("Vitreum.Admin.GoogleCalendarGrant.v1");

    public async Task RecordAsync(
        GoogleCalendarGrant grant,
        CancellationToken cancellationToken = default)
    {
        var protectedToken = string.IsNullOrWhiteSpace(grant.RefreshToken)
            ? null
            : _protector.Protect(grant.RefreshToken);
        await WriteAsync(grant.TenantId, async (db, token) =>
        {
            var connection = await db.CalendarConnections.SingleOrDefaultAsync(
                item => item.TenantId == grant.TenantId && item.UserId == grant.UserId,
                token);
            if (connection is null)
            {
                connection = new CalendarConnection(
                    grant.TenantId,
                    grant.UserId,
                    grant.GoogleSubject,
                    grant.GrantedScopes);
                if (protectedToken is not null)
                {
                    connection.SetRefreshToken(protectedToken);
                }

                db.CalendarConnections.Add(connection);
            }
            else
            {
                connection.ApplyGrant(grant.GoogleSubject, grant.GrantedScopes, protectedToken);
            }

            if (HasCalendarScope(connection.GrantedScopes) &&
                connection.AppCalendarId is not null &&
                connection.CalendarCreateOperationId is Guid operationId)
            {
                var operation = await db.CalendarOperations.SingleOrDefaultAsync(
                    item => item.Id == operationId && item.TenantId == grant.TenantId,
                    token);
                if (operation is not null &&
                    string.Equals(operation.Kind, CalendarOperationKinds.Provision, StringComparison.Ordinal) &&
                    string.Equals(operation.State, CalendarOperationStates.SetupFailed, StringComparison.Ordinal))
                {
                    operation.SetState(CalendarOperationStates.Pending);
                }
            }

            await db.SaveChangesAsync(token);
            return true;
        }, cancellationToken);
    }

    public async Task<CalendarStatusDto> GetStatusAsync(
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var connection = await ReadConnectionAsync(
            principal.TenantId,
            principal.UserId,
            cancellationToken);
        if (connection is null || !HasCalendarScope(connection.GrantedScopes))
        {
            return new CalendarStatusDto(
                StatusDisconnected,
                false,
                null,
                CalendarRecoveryActions.ReconnectGoogle,
                connection?.GrantedScopes ?? []);
        }

        if (string.IsNullOrWhiteSpace(connection.ProtectedRefreshToken))
        {
            return new CalendarStatusDto(
                StatusNeedsReconnect,
                true,
                connection.AppCalendarId,
                CalendarRecoveryActions.ReconnectGoogle,
                connection.GrantedScopes);
        }

        var provisioned = await EnsureProvisionedAsync(
            principal.TenantId,
            principal.UserId,
            cancellationToken);
        return provisioned.Status;
    }

    public async Task<CalendarStatusDto> RecoverAsync(
        VitreumPrincipal principal,
        string? calendarId,
        CancellationToken cancellationToken = default)
    {
        var normalized = calendarId?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) ||
            string.Equals(normalized, "primary", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException("calendar.invalid_calendar_id");
        }

        var connection = await ReadConnectionAsync(
            principal.TenantId,
            principal.UserId,
            cancellationToken);
        if (connection is null || !HasCalendarScope(connection.GrantedScopes))
        {
            return new CalendarStatusDto(
                StatusDisconnected,
                false,
                null,
                CalendarRecoveryActions.ReconnectGoogle,
                connection?.GrantedScopes ?? []);
        }

        var tokenResult = await RefreshAccessTokenAsync(
            principal.TenantId,
            principal.UserId,
            cancellationToken);
        if (tokenResult.AccessToken is null)
        {
            return new CalendarStatusDto(
                StatusNeedsReconnect,
                true,
                connection.AppCalendarId,
                CalendarRecoveryActions.ReconnectGoogle,
                tokenResult.Scopes ?? connection.GrantedScopes);
        }

        try
        {
            await google.ListEventsAsync(
                tokenResult.AccessToken,
                normalized,
                timeMin: null,
                timeMax: null,
                maxResults: 1,
                cancellationToken);
        }
        catch (CalendarHttpException exception) when (
            exception.IsNotAvailable || exception.IsAuthorization || exception.StatusCode == 400)
        {
            return new CalendarStatusDto(
                StatusRecoveryFailed,
                true,
                connection.AppCalendarId,
                CalendarRecoveryActions.RecoverCalendarId,
                tokenResult.Scopes ?? connection.GrantedScopes);
        }
        catch (CalendarHttpException exception) when (exception.IsTransient)
        {
            return new CalendarStatusDto(
                StatusAmbiguous,
                true,
                connection.AppCalendarId,
                CalendarRecoveryActions.RecoverCalendarId,
                tokenResult.Scopes ?? connection.GrantedScopes);
        }

        var setupSucceeded = true;
        try
        {
            await google.PatchCalendarListAsync(tokenResult.AccessToken, normalized, cancellationToken);
        }
        catch (CalendarHttpException)
        {
            setupSucceeded = false;
        }

        var bound = await WriteAsync(principal.TenantId, async (db, token) =>
        {
            var current = await db.CalendarConnections.SingleOrDefaultAsync(
                item => item.TenantId == principal.TenantId && item.UserId == principal.UserId,
                token);
            if (current is null)
            {
                return null;
            }

            if (current.CalendarCreateOperationId is Guid existingOperationId)
            {
                var existing = await db.CalendarOperations.SingleOrDefaultAsync(
                    item => item.Id == existingOperationId && item.TenantId == principal.TenantId,
                    token);
                if (existing is not null)
                {
                    existing.SetCalendarId(normalized);
                    existing.SetState(setupSucceeded
                        ? CalendarOperationStates.Succeeded
                        : CalendarOperationStates.SetupFailed);
                }
            }
            else
            {
                var operation = new CalendarOperation(
                    Guid.NewGuid(),
                    principal.TenantId,
                    principal.UserId,
                    CalendarOperationKinds.Provision,
                    ProvisionCommandJson(normalized),
                    calendarId: normalized,
                    state: setupSucceeded
                        ? CalendarOperationStates.Succeeded
                        : CalendarOperationStates.SetupFailed);
                db.CalendarOperations.Add(operation);
                current.SetAppCalendar(normalized, operation.Id);
            }

            current.SetAppCalendar(normalized);
            await db.SaveChangesAsync(token);
            return current;
        }, cancellationToken);

        return new CalendarStatusDto(
            setupSucceeded ? StatusReady : StatusSetupFailed,
            true,
            normalized,
            setupSucceeded
                ? CalendarRecoveryActions.None
                : CalendarRecoveryActions.EnableCalendarNotifications,
            bound?.GrantedScopes ?? tokenResult.Scopes ?? connection.GrantedScopes);
    }

    private async Task<(CalendarConnection Connection, CalendarStatusDto Status)> EnsureProvisionedAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var gate = ProvisionLocks.GetOrAdd($"{tenantId:D}:{userId:D}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            var connection = await ReadConnectionAsync(tenantId, userId, cancellationToken);
            if (connection is null)
            {
                throw new CalendarScopeException("Calendar grant is missing.");
            }

            if (!HasCalendarScope(connection.GrantedScopes))
            {
                return (connection,
                    new CalendarStatusDto(StatusDisconnected, false, null, CalendarRecoveryActions.ReconnectGoogle, []));
            }

            if (!string.IsNullOrWhiteSpace(connection.AppCalendarId))
            {
                var existingOperation = connection.CalendarCreateOperationId is Guid existingId
                    ? await ReadOperationAsync(tenantId, existingId, cancellationToken)
                    : null;
                if (existingOperation is null ||
                    !string.Equals(existingOperation.Kind, CalendarOperationKinds.Provision, StringComparison.Ordinal) ||
                    !string.Equals(existingOperation.State, CalendarOperationStates.Pending, StringComparison.Ordinal) ||
                    string.IsNullOrWhiteSpace(existingOperation.CalendarId))
                {
                    var setupFailed = existingOperation is not null &&
                                      string.Equals(existingOperation.State, CalendarOperationStates.SetupFailed, StringComparison.Ordinal);
                    return (connection, new CalendarStatusDto(
                        setupFailed ? StatusSetupFailed : StatusReady,
                        true,
                        connection.AppCalendarId,
                        setupFailed
                            ? CalendarRecoveryActions.EnableCalendarNotifications
                            : CalendarRecoveryActions.None,
                        connection.GrantedScopes));
                }
            }

            if (string.IsNullOrWhiteSpace(connection.ProtectedRefreshToken))
            {
                return (connection, new CalendarStatusDto(
                    StatusNeedsReconnect,
                    true,
                    null,
                    CalendarRecoveryActions.ReconnectGoogle,
                    connection.GrantedScopes));
            }

            CalendarOperation? operation = null;
            string? reuseCalendarId = null;
            if (!string.IsNullOrWhiteSpace(connection.AppCalendarId) &&
                connection.CalendarCreateOperationId is Guid pendingOperationId)
            {
                operation = await ReadOperationAsync(tenantId, pendingOperationId, cancellationToken);
                reuseCalendarId = connection.AppCalendarId;
            }
            else if (connection.CalendarCreateOperationId is Guid existingOperationId)
            {
                operation = await ReadOperationAsync(tenantId, existingOperationId, cancellationToken);
                if (operation is not null)
                {
                    if (string.Equals(operation.State, CalendarOperationStates.Succeeded, StringComparison.Ordinal) &&
                        !string.IsNullOrWhiteSpace(operation.CalendarId))
                    {
                        var bound = await BindCalendarAsync(tenantId, userId, operation.Id, operation.CalendarId!, cancellationToken);
                        return (bound, new CalendarStatusDto(StatusReady, true, operation.CalendarId, CalendarRecoveryActions.None, bound.GrantedScopes));
                    }

                    if (string.Equals(operation.State, CalendarOperationStates.SetupFailed, StringComparison.Ordinal) &&
                        !string.IsNullOrWhiteSpace(operation.CalendarId))
                    {
                        reuseCalendarId = operation.CalendarId;
                    }
                    else if (string.Equals(operation.State, CalendarOperationStates.Pending, StringComparison.Ordinal))
                    {
                        if (!string.IsNullOrWhiteSpace(operation.CalendarId))
                        {
                            reuseCalendarId = operation.CalendarId;
                        }
                        else
                        {
                            return (connection, new CalendarStatusDto(
                                StatusProvisioning,
                                true,
                                null,
                                CalendarRecoveryActions.RecoverCalendarId,
                                connection.GrantedScopes));
                        }
                    }
                    else if (string.Equals(operation.State, CalendarOperationStates.Ambiguous, StringComparison.Ordinal))
                    {
                        return (connection, new CalendarStatusDto(
                            StatusAmbiguous,
                            true,
                            null,
                            CalendarRecoveryActions.RecoverCalendarId,
                            connection.GrantedScopes));
                    }
                    else if (string.Equals(operation.State, CalendarOperationStates.Conflict, StringComparison.Ordinal))
                    {
                        return (connection, new CalendarStatusDto(
                            StatusAmbiguous,
                            true,
                            null,
                            CalendarRecoveryActions.RecoverCalendarId,
                            connection.GrantedScopes));
                    }
                }
            }

            if (operation is null || string.Equals(operation.State, CalendarOperationStates.Failed, StringComparison.Ordinal))
            {
                var reserved = await ReserveProvisioningOperationAsync(
                    tenantId,
                    userId,
                    connection.GoogleSubject,
                    cancellationToken);
                if (reserved is null)
                {
                    var current = await ReadConnectionAsync(tenantId, userId, cancellationToken)
                        ?? connection;
                    if (!string.IsNullOrWhiteSpace(current.AppCalendarId))
                    {
                        return (current, new CalendarStatusDto(StatusReady, true, current.AppCalendarId, CalendarRecoveryActions.None, current.GrantedScopes));
                    }

                    return (current, new CalendarStatusDto(
                        StatusProvisioning,
                        true,
                        null,
                        CalendarRecoveryActions.RecoverCalendarId,
                        current.GrantedScopes));
                }

                operation = reserved;
            }

            var tokenResult = await RefreshAccessTokenAsync(tenantId, userId, cancellationToken);
            if (tokenResult.AccessToken is null)
            {
                await SetOperationStateAsync(
                    tenantId,
                    operation.Id,
                    string.IsNullOrWhiteSpace(reuseCalendarId)
                        ? CalendarOperationStates.Failed
                        : CalendarOperationStates.SetupFailed,
                    cancellationToken);
                return (connection, new CalendarStatusDto(
                    StatusNeedsReconnect,
                    true,
                    reuseCalendarId,
                    CalendarRecoveryActions.ReconnectGoogle,
                    tokenResult.Scopes ?? connection.GrantedScopes));
            }

            var calendarId = reuseCalendarId;
            if (string.IsNullOrWhiteSpace(calendarId))
            {
                try
                {
                    calendarId = await google.InsertCalendarAsync(
                        tokenResult.AccessToken,
                        CalendarSummaryTitle,
                        cancellationToken);
                }
                catch (CalendarHttpException exception)
                {
                    var category = ClassifyProviderFailure(exception);
                    LogCalendarFailure(logger, tenantId, category, null);
                    var state = exception.IsTransient || exception.StatusCode == 408
                        ? CalendarOperationStates.Ambiguous
                        : CalendarOperationStates.Failed;
                    await SetOperationStateAsync(tenantId, operation.Id, state, cancellationToken);
                    return (connection, new CalendarStatusDto(
                        state == CalendarOperationStates.Ambiguous ? StatusAmbiguous : StatusNeedsReconnect,
                        true,
                        null,
                        state == CalendarOperationStates.Ambiguous
                            ? CalendarRecoveryActions.RecoverCalendarId
                            : CalendarRecoveryActions.ReconnectGoogle,
                        tokenResult.Scopes ?? connection.GrantedScopes));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    LogCalendarFailure(
                        logger,
                        tenantId,
                        exception is HttpRequestException ? "provider_failure" : "internal",
                        null);
                    await SetOperationStateAsync(
                        tenantId,
                        operation.Id,
                        CalendarOperationStates.Ambiguous,
                        cancellationToken);
                    return (connection, new CalendarStatusDto(
                        StatusAmbiguous,
                        true,
                        null,
                        CalendarRecoveryActions.RecoverCalendarId,
                        tokenResult.Scopes ?? connection.GrantedScopes));
                }

                await BindCalendarAsync(tenantId, userId, operation.Id, calendarId, cancellationToken);
            }

            try
            {
                await google.PatchCalendarListAsync(tokenResult.AccessToken, calendarId!, cancellationToken);
                var bound = await CompleteProvisioningAsync(
                    tenantId,
                    userId,
                    operation.Id,
                    calendarId!,
                    CalendarOperationStates.Succeeded,
                    cancellationToken);
                return (bound, new CalendarStatusDto(StatusReady, true, calendarId, CalendarRecoveryActions.None, bound.GrantedScopes));
            }
            catch (CalendarHttpException exception)
            {
                LogCalendarFailure(logger, tenantId, ClassifyProviderFailure(exception), null);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogCalendarFailure(logger, tenantId, "provider_failure", null);
            }

            var failedSetup = await CompleteProvisioningAsync(
                tenantId,
                userId,
                operation.Id,
                calendarId!,
                CalendarOperationStates.SetupFailed,
                cancellationToken);
            return (failedSetup, new CalendarStatusDto(
                StatusSetupFailed,
                true,
                calendarId,
                CalendarRecoveryActions.EnableCalendarNotifications,
                failedSetup.GrantedScopes));
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<CalendarAccess> EnsureCalendarAccessAsync(
        ResolvedCalendarActor actor,
        CancellationToken cancellationToken)
    {
        var connection = await ReadConnectionAsync(actor.TenantId, actor.OwnerUserId, cancellationToken);
        if (connection is null)
        {
            return new CalendarAccess(null, null, false, AuthorizationRequired());
        }

        if (!HasCalendarScope(connection.GrantedScopes))
        {
            return new CalendarAccess(null, null, false, AuthorizationRequired());
        }

        if (string.IsNullOrWhiteSpace(connection.ProtectedRefreshToken))
        {
            return new CalendarAccess(null, null, false, AuthorizationRequired());
        }

        var provisioned = await EnsureProvisionedAsync(actor.TenantId, actor.OwnerUserId, cancellationToken);
        var status = provisioned.Status;
        if (status.State is StatusReady or StatusSetupFailed && !string.IsNullOrWhiteSpace(status.AppCalendarId))
        {
            var tokenResult = await RefreshAccessTokenAsync(actor.TenantId, actor.OwnerUserId, cancellationToken);
            if (tokenResult.AccessToken is null)
            {
                return new CalendarAccess(null, null, status.State == StatusSetupFailed, AuthorizationRequired());
            }

            return new CalendarAccess(
                tokenResult.AccessToken,
                status.AppCalendarId,
                status.State == StatusSetupFailed,
                null);
        }

        if (status.State is StatusNeedsReconnect or StatusDisconnected)
        {
            return new CalendarAccess(null, null, false, AuthorizationRequired(status.RecoveryAction));
        }

        return new CalendarAccess(
            null,
            null,
            false,
            OperationFailure(
                status.State == StatusAmbiguous ? CalendarOutcomes.Ambiguous : CalendarOutcomes.Failed,
                "provider_failure",
                status.RecoveryAction));
    }

    private async Task<ResolvedCalendarActor> ResolveActorAsync(
        CalendarActor actor,
        CancellationToken cancellationToken)
    {
        if (actor.IsOwner)
        {
            Guid? conversationId = null;
            if (actor.SourceTurnId is not null)
            {
                conversationId = await ReadAsync(actor.TenantId, async (db, token) =>
                    await db.Conversations.AsNoTracking()
                        .Where(item =>
                            item.TenantId == actor.TenantId &&
                            item.OwnerUserId == actor.OwnerUserId &&
                            item.InteractionType == ConversationInteractionTypes.KbChat)
                        .Select(item => (Guid?)item.Id)
                        .FirstOrDefaultAsync(token), cancellationToken);
            }

            return new ResolvedCalendarActor(
                actor.TenantId,
                actor.OwnerUserId,
                true,
                conversationId,
                actor.SourceTurnId,
                actor.SourceTurnId,
                actor.SourceTurnId is not null ? actor.StepIndex ?? 0 : null,
                actor.SourceTurnId is null ? actor.CommandId : null,
                null);
        }

        if (string.IsNullOrWhiteSpace(actor.Platform) ||
            string.IsNullOrWhiteSpace(actor.InteractionType) ||
            string.IsNullOrWhiteSpace(actor.CounterpartyNativeId) ||
            string.IsNullOrWhiteSpace(actor.ProviderMessageId) ||
            actor.BindingId is not Guid bindingId ||
            bindingId == Guid.Empty)
        {
            throw new CalendarScopeException("Verified external conversation scope is required.");
        }

        var binding = await bindings.GetAsync(
            actor.TenantId,
            actor.OwnerUserId,
            bindingId,
            cancellationToken) ?? throw new CalendarScopeException("Account binding was not found.");
        if (!string.Equals(binding.Platform, actor.Platform, StringComparison.Ordinal))
        {
            throw new CalendarScopeException("Account binding platform does not match the conversation.");
        }

        var generation = binding.AuthorizationGeneration;
        var conversation = await ReadAsync(actor.TenantId, async (db, token) =>
            await db.Conversations.AsNoTracking().SingleOrDefaultAsync(
                item =>
                    item.TenantId == actor.TenantId &&
                    item.OwnerUserId == actor.OwnerUserId &&
                    item.BindingId == bindingId &&
                    item.BindingGeneration == generation &&
                    item.Platform == actor.Platform &&
                    item.InteractionType == actor.InteractionType &&
                    item.CounterpartyNativeId == actor.CounterpartyNativeId,
                token), cancellationToken)
            ?? throw new CalendarScopeException("Verified conversation was not found for the current account generation.");

        var message = await ReadAsync(actor.TenantId, async (db, token) =>
            await db.ConversationMessages.AsNoTracking()
                .Where(item =>
                    item.TenantId == actor.TenantId &&
                    item.ConversationId == conversation.Id &&
                    item.ProviderMessageId == actor.ProviderMessageId)
                .OrderByDescending(item => item.Sequence)
                .FirstOrDefaultAsync(token), cancellationToken);
        if (message is null || !string.Equals(message.Actor, ConversationActors.Customer, StringComparison.Ordinal))
        {
            throw new CalendarScopeException("Verified inbound message was not found for the conversation.");
        }

        return new ResolvedCalendarActor(
            actor.TenantId,
            actor.OwnerUserId,
            false,
            conversation.Id,
            message.Id,
            message.Id,
            actor.StepIndex ?? 0,
            null,
            generation);
    }

    private async Task<bool> IsExternalEventAuthorizedAsync(
        ResolvedCalendarActor actor,
        string eventId,
        CancellationToken cancellationToken)
    {
        if (actor.IsOwner)
        {
            return true;
        }

        if (actor.ConversationId is not Guid conversationId || actor.BindingGeneration is null)
        {
            return false;
        }

        return await ReadAsync(actor.TenantId, async (db, token) =>
            await db.CalendarOperations.AsNoTracking().AnyAsync(
                item =>
                    item.TenantId == actor.TenantId &&
                    item.OwnerUserId == actor.OwnerUserId &&
                    item.EventId == eventId &&
                    item.OriginConversationId == conversationId,
                token), cancellationToken);
    }

    private async Task<CalendarConnection?> ReadConnectionAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken) =>
        await ReadAsync(tenantId, async (db, token) =>
            await db.CalendarConnections.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.UserId == userId,
                token), cancellationToken);

    private async Task<CalendarOperation?> ReadOperationAsync(
        Guid tenantId,
        Guid operationId,
        CancellationToken cancellationToken) =>
        await ReadAsync(tenantId, async (db, token) =>
            await db.CalendarOperations.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.Id == operationId,
                token), cancellationToken);

    private async Task<CalendarOperation?> ReserveProvisioningOperationAsync(
        Guid tenantId,
        Guid userId,
        string googleSubject,
        CancellationToken cancellationToken)
    {
        var command = JsonSerializer.Serialize(
            new CalendarProvisionCommand(googleSubject),
            CalendarJson.Options);
        return await WriteAsync(tenantId, async (db, token) =>
        {
            var connection = await db.CalendarConnections.SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.UserId == userId,
                token);
            if (connection is null || !string.IsNullOrWhiteSpace(connection.AppCalendarId))
            {
                return null;
            }

            if (connection.CalendarCreateOperationId is Guid existingId)
            {
                var existing = await db.CalendarOperations.SingleOrDefaultAsync(
                    item => item.Id == existingId && item.TenantId == tenantId,
                    token);
                if (existing is not null &&
                    existing.State is CalendarOperationStates.Pending or CalendarOperationStates.Ambiguous or CalendarOperationStates.Conflict)
                {
                    return null;
                }
            }

            var operation = new CalendarOperation(
                Guid.NewGuid(),
                tenantId,
                userId,
                CalendarOperationKinds.Provision,
                command);
            db.CalendarOperations.Add(operation);
            connection.SetProvisioningOperation(operation.Id);
            await db.SaveChangesAsync(token);
            return operation;
        }, cancellationToken);
    }

    private async Task<CalendarConnection> BindCalendarAsync(
        Guid tenantId,
        Guid userId,
        Guid operationId,
        string calendarId,
        CancellationToken cancellationToken) =>
        await WriteAsync(tenantId, async (db, token) =>
        {
            var connection = await db.CalendarConnections.SingleAsync(
                item => item.TenantId == tenantId && item.UserId == userId,
                token);
            var operation = await db.CalendarOperations.SingleAsync(
                item => item.Id == operationId && item.TenantId == tenantId,
                token);
            operation.SetCalendarId(calendarId);
            connection.SetAppCalendar(calendarId, operationId);
            await db.SaveChangesAsync(token);
            return connection;
        }, cancellationToken);

    private async Task<CalendarConnection> CompleteProvisioningAsync(
        Guid tenantId,
        Guid userId,
        Guid operationId,
        string calendarId,
        string state,
        CancellationToken cancellationToken) =>
        await WriteAsync(tenantId, async (db, token) =>
        {
            var connection = await db.CalendarConnections.SingleAsync(
                item => item.TenantId == tenantId && item.UserId == userId,
                token);
            var operation = await db.CalendarOperations.SingleAsync(
                item => item.Id == operationId && item.TenantId == tenantId,
                token);
            operation.SetCalendarId(calendarId);
            operation.SetState(state);
            connection.SetAppCalendar(calendarId, operationId);
            await db.SaveChangesAsync(token);
            return connection;
        }, cancellationToken);

    private async Task SetOperationStateAsync(
        Guid tenantId,
        Guid operationId,
        string state,
        CancellationToken cancellationToken)
    {
        await WriteAsync(tenantId, async (db, token) =>
        {
            var operation = await db.CalendarOperations.SingleOrDefaultAsync(
                item => item.Id == operationId && item.TenantId == tenantId,
                token);
            if (operation is not null)
            {
                operation.SetState(state);
                await db.SaveChangesAsync(token);
            }

            return true;
        }, cancellationToken);
    }

    private async Task<(string? AccessToken, IReadOnlyList<string>? Scopes)> RefreshAccessTokenAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var connection = await ReadConnectionAsync(tenantId, userId, cancellationToken);
        if (connection is null ||
            !HasCalendarScope(connection.GrantedScopes) ||
            string.IsNullOrWhiteSpace(connection.ProtectedRefreshToken))
        {
            return (null, connection?.GrantedScopes);
        }

        string refreshToken;
        try
        {
            refreshToken = _protector.Unprotect(connection.ProtectedRefreshToken);
        }
        catch (CryptographicException)
        {
            return (null, connection.GrantedScopes);
        }

        GoogleTokenGrant grant;
        try
        {
            grant = await tokens.RefreshAsync(refreshToken, cancellationToken);
        }
        catch (GoogleOAuthTokenException exception) when (exception.RequiresReauthorization)
        {
            return (null, connection.GrantedScopes);
        }
        catch (GoogleOAuthTokenException)
        {
            LogCalendarFailure(logger, tenantId, "provider_failure", null);
            return (null, connection.GrantedScopes);
        }
        catch (HttpRequestException)
        {
            LogCalendarFailure(logger, tenantId, "provider_failure", null);
            return (null, connection.GrantedScopes);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogCalendarFailure(logger, tenantId, "provider_failure", null);
            return (null, connection.GrantedScopes);
        }

        var scopes = grant.GrantedScopes.Count > 0 ? grant.GrantedScopes : connection.GrantedScopes;
        if (grant.RefreshToken is not null || !scopes.SequenceEqual(connection.GrantedScopes, StringComparer.Ordinal))
        {
            var protectedToken = grant.RefreshToken is null
                ? connection.ProtectedRefreshToken
                : _protector.Protect(grant.RefreshToken);
            await WriteAsync(tenantId, async (db, token) =>
            {
                var current = await db.CalendarConnections.SingleOrDefaultAsync(
                    item => item.TenantId == tenantId && item.UserId == userId,
                    token);
                if (current is not null)
                {
                    if (protectedToken is not null)
                    {
                        current.SetRefreshToken(protectedToken);
                    }

                    current.SetGrantedScopes(scopes);
                    await db.SaveChangesAsync(token);
                }

                return true;
            }, cancellationToken);
        }

        if (!scopes.Contains(GoogleOAuthScopes.CalendarAppCreated, StringComparer.Ordinal))
        {
            return (null, scopes);
        }

        return (grant.AccessToken, scopes);
    }

    private static bool HasCalendarScope(IReadOnlyList<string> scopes) =>
        scopes.Contains(GoogleOAuthScopes.CalendarAppCreated, StringComparer.Ordinal);

    private static string ClassifyProviderFailure(CalendarHttpException exception)
    {
        if (exception.IsRateLimited)
        {
            return "rate_limited";
        }

        if (exception.IsAuthorization || exception.IsNotAvailable)
        {
            return "unauthorized";
        }

        if (exception.IsTransient)
        {
            return "provider_failure";
        }

        return exception.StatusCode == 400 ? "invalid_input" : "provider_failure";
    }

    private static CalendarOperationResultDto AuthorizationRequired(
        string recovery = CalendarRecoveryActions.ReconnectGoogle) =>
        new(
            CalendarOutcomes.AwaitingAuthorization,
            "unauthorized",
            recovery,
            null,
            null,
            null,
            []);

    private static CalendarOperationResultDto OperationFailure(
        string outcome,
        string category,
        string recovery,
        Guid? operationId = null,
        string? eventId = null) =>
        new(
            outcome,
            category,
            recovery,
            operationId,
            eventId,
            null,
            operationId is Guid id ? [$"calendar:operation:{id:D}"] : []);

    private static string ProvisionCommandJson(string calendarId) =>
        JsonSerializer.Serialize(
            new { kind = CalendarOperationKinds.Provision, calendarId },
            CalendarJson.Options);

    private async Task<T> ReadAsync<T>(
        Guid tenantId,
        Func<VitreumAdminDbContext, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var result = await action(db, cancellationToken);
        if (uow is not null)
        {
            await uow.CompleteAsync(cancellationToken);
        }

        return result;
    }

    private async Task<T> WriteAsync<T>(
        Guid tenantId,
        Func<VitreumAdminDbContext, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        using var tenantScope = currentTenant.Change(tenantId);
        using var uow = units.Begin(
            new AbpUnitOfWorkOptions
            {
                IsTransactional = true,
                IsolationLevel = IsolationLevel.ReadCommitted
            },
            requiresNew: true);
        var db = await contexts.GetDbContextAsync();
        var result = await action(db, cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }
}
