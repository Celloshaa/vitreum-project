using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Vitreum.Admin;
using Vitreum.Identity;
using Vitreum.Social;
using Xunit;

namespace Vitreum.Social.Tests;

[DependsOn(typeof(SocialTestModule), typeof(VitreumAdminModule))]
public sealed class CalendarTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var state = new CalendarTestState();
        context.Services.AddSingleton(state);
        context.Services.Replace(ServiceDescriptor.Singleton<IGoogleOAuthTokenClient>(state.Tokens));
        context.Services.Replace(ServiceDescriptor.Singleton<IGoogleCalendarClient>(state.Google));
        context.Services.Replace(ServiceDescriptor.Singleton<IAccountBindingReader>(state.Bindings));
        context.Services.Replace(
            ServiceDescriptor.Singleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider()));
    }
}

[Collection("Social integration")]
public sealed class CalendarTests : AbpIntegratedTest<CalendarTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task ProvisioningIsSerializedReusedPerUserAndDistinctAcrossUsers()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var second = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();

        var concurrent = await Task.WhenAll(
            service.GetStatusAsync(first, ct),
            service.GetStatusAsync(first, ct));

        Assert.All(concurrent, status =>
        {
            Assert.Equal("ready", status.State);
            Assert.True(status.CalendarGranted);
            Assert.Equal(CalendarRecoveryActions.None, status.RecoveryAction);
            Assert.False(string.IsNullOrWhiteSpace(status.AppCalendarId));
            Assert.NotEqual("primary", status.AppCalendarId);
        });
        Assert.Equal(concurrent[0].AppCalendarId, concurrent[1].AppCalendarId);
        Assert.Equal(1, state.Google.InsertCalendarCalls);
        Assert.Equal(1, state.Google.MaxConcurrentInsertCalendarCalls);
        Assert.Single(state.Google.PatchedCalendarIds);

        var repeated = await service.GetStatusAsync(first, ct);
        Assert.Equal("ready", repeated.State);
        Assert.Equal(concurrent[0].AppCalendarId, repeated.AppCalendarId);
        Assert.Equal(1, state.Google.InsertCalendarCalls);

        var otherUser = await service.GetStatusAsync(second, ct);
        Assert.Equal("ready", otherUser.State);
        Assert.NotEqual(repeated.AppCalendarId, otherUser.AppCalendarId);
        Assert.Equal(2, state.Google.InsertCalendarCalls);
    }

    [Fact]
    public async Task DeniedCalendarConsentDisconnectsWithoutIdentityLossAndNormalReconnectWorks()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync([GoogleOAuthScopes.OpenId, GoogleOAuthScopes.Email, GoogleOAuthScopes.Profile], ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();

        var denied = await service.GetStatusAsync(principal, ct);
        Assert.Equal("disconnected", denied.State);
        Assert.False(denied.CalendarGranted);
        Assert.Equal(CalendarRecoveryActions.ReconnectGoogle, denied.RecoveryAction);
        Assert.Empty(state.Google.InsertedCalendarIds);
        Assert.Equal(0, state.Tokens.RefreshCalls);

        await RecordAsync(
            principal,
            GoogleOAuthScopes.SignIn,
            "refresh-reconnected",
            ct);
        var reconnected = await service.GetStatusAsync(principal, ct);
        Assert.Equal("ready", reconnected.State);
        Assert.True(reconnected.CalendarGranted);
        Assert.Single(state.Google.InsertedCalendarIds);
    }

    [Fact]
    public async Task AmbiguousCalendarCreationNeverBlindlyRetriesAndRecoversBySavedId()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        state.Google.InsertCalendarFailures.Enqueue(
            new CalendarHttpException(503, "backendError", "unavailable"));

        var ambiguous = await service.GetStatusAsync(principal, ct);
        Assert.Equal("ambiguous", ambiguous.State);
        Assert.Equal(CalendarRecoveryActions.RecoverCalendarId, ambiguous.RecoveryAction);
        Assert.Equal(1, state.Google.InsertCalendarCalls);

        var repeated = await service.GetStatusAsync(principal, ct);
        Assert.Equal("ambiguous", repeated.State);
        Assert.Equal(1, state.Google.InsertCalendarCalls);

        var recovered = await service.RecoverAsync(principal, "cal-recovered", ct);
        Assert.Equal("ready", recovered.State);
        Assert.Equal("cal-recovered", recovered.AppCalendarId);
        Assert.Equal(CalendarRecoveryActions.None, recovered.RecoveryAction);
        Assert.Equal(1, state.Google.InsertCalendarCalls);
        Assert.Contains("cal-recovered", state.Google.PatchedCalendarIds);

        var invalid = await Assert.ThrowsAsync<BusinessException>(
            () => service.RecoverAsync(principal, "primary", ct));
        Assert.Equal("calendar.invalid_calendar_id", invalid.Code);
    }

    [Fact]
    public async Task SetupFailureUsesSavedCalendarAndOneRecoveryAction()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        state.Google.PatchCalendarListFailures.Enqueue(
            new CalendarHttpException(403, "forbidden", null));

        var failed = await service.GetStatusAsync(principal, ct);
        Assert.Equal("setup_failed", failed.State);
        Assert.True(failed.CalendarGranted);
        Assert.Equal(CalendarRecoveryActions.EnableCalendarNotifications, failed.RecoveryAction);
        Assert.Equal(state.Google.InsertedCalendarIds.Single(), failed.AppCalendarId);
        Assert.Equal(1, state.Google.InsertCalendarCalls);

        var repeated = await service.GetStatusAsync(principal, ct);
        Assert.Equal("setup_failed", repeated.State);
        Assert.Equal(failed.AppCalendarId, repeated.AppCalendarId);
        Assert.Equal(1, state.Google.InsertCalendarCalls);

        var recovered = await service.RecoverAsync(principal, failed.AppCalendarId, ct);
        Assert.Equal("ready", recovered.State);
        Assert.Equal(CalendarRecoveryActions.None, recovered.RecoveryAction);
        Assert.Equal(failed.AppCalendarId, recovered.AppCalendarId);
        Assert.Equal(2, state.Google.PatchedCalendarIds.Count);
    }

    [Fact]
    public async Task CreateUsesStableEventIdPreservesRemindersAndRejectsChangedIntent()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        await service.GetStatusAsync(principal, ct);
        var commandId = Guid.NewGuid();
        var actor = Owner(principal, commandId: commandId);
        var request = EventRequest("Dentist", commandId, note: "Bring card", reminderMinutes: 15);

        var created = await service.CreateEventAsync(actor, request, ct);
        Assert.Equal(CalendarOutcomes.Succeeded, created.Outcome);
        Assert.Equal(commandId, created.OperationId);
        Assert.Equal(commandId.ToString("N"), created.EventId);
        Assert.NotNull(created.Event);
        Assert.Equal(created.EventId, created.Event.EventId);
        Assert.Equal(15, created.Event.Reminders!.Overrides.Single().Minutes);
        Assert.False(created.Event.Reminders.UseDefault);
        Assert.Contains($"calendar:operation:{commandId:D}", created.ResultReferences);

        var insert = Assert.Single(state.Google.InsertEventCalls);
        Assert.Equal(created.EventId, insert.Body["id"]!.GetValue<string>());
        Assert.Equal(15, insert.Body["reminders"]!["overrides"]![0]!["minutes"]!.GetValue<int>());
        Assert.False(insert.Body["reminders"]!["useDefault"]!.GetValue<bool>());

        var replay = await service.CreateEventAsync(actor, request, ct);
        Assert.Equal(CalendarOutcomes.Succeeded, replay.Outcome);
        Assert.Equal(created.EventId, replay.EventId);
        Assert.Single(state.Google.InsertEventCalls);

        var changedSameOperation = await service.CreateEventAsync(
            actor,
            request with { Summary = "Orthodontist" },
            ct);
        Assert.Equal(CalendarOutcomes.Conflict, changedSameOperation.Outcome);
        Assert.Single(state.Google.InsertEventCalls);

        var newCommand = Guid.NewGuid();
        var changedNewOperation = await service.CreateEventAsync(
            Owner(principal, commandId: newCommand),
            request with { CommandId = newCommand, Summary = "Orthodontist" },
            ct);
        Assert.Equal(CalendarOutcomes.Succeeded, changedNewOperation.Outcome);
        Assert.NotEqual(commandId, changedNewOperation.OperationId);
        Assert.Equal(2, state.Google.InsertEventCalls.Count);

        var missing = await service.CreateEventAsync(
            Owner(principal),
            new CreateCalendarEventRequest(
                CommandId: null,
                Summary: "Title only",
                StartDateTime: null,
                StartDate: null,
                EndDateTime: null,
                EndDate: null,
                DurationMinutes: null,
                TimeZone: null,
                Note: null,
                ReminderMinutes: null,
                ClearReminders: null),
            ct);
        Assert.Equal(CalendarOutcomes.AwaitingInput, missing.Outcome);
        Assert.Contains("start", missing.MissingFields!);
        Assert.Contains("end", missing.MissingFields!);
        Assert.Equal(2, state.Google.InsertEventCalls.Count);
    }

    [Fact]
    public async Task UnknownInsertOutcomeIsReconciledByStableIdWithoutSecondInsert()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        await service.GetStatusAsync(principal, ct);
        state.Google.StoreInsertedEventBeforeFailure = true;
        state.Google.InsertEventFailures.Enqueue(
            new CalendarHttpException(503, "backendError", "unavailable"));
        var commandId = Guid.NewGuid();

        var result = await service.CreateEventAsync(
            Owner(principal, commandId: commandId),
            EventRequest("Dr Appointment", commandId, reminderMinutes: 10),
            ct);

        Assert.Equal(CalendarOutcomes.Succeeded, result.Outcome);
        Assert.Equal(commandId, result.OperationId);
        Assert.Equal(commandId.ToString("N"), result.EventId);
        Assert.Single(state.Google.InsertEventCalls);
        var read = await service.GetEventAsync(Owner(principal), result.EventId, ct);
        Assert.Equal(CalendarOutcomes.Succeeded, read.Outcome);
        Assert.Equal("Dr Appointment", read.Event!.Summary);
        var stored = await ReadOperationAsync(principal.TenantId, commandId, ct);
        Assert.Equal(CalendarOperationStates.Succeeded, stored!.State);
    }

    [Fact]
    public async Task ConditionalUpdatesPreserveUntouchedFieldsAndSurfaceEtagConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        await service.GetStatusAsync(principal, ct);
        var createCommand = Guid.NewGuid();
        var created = await service.CreateEventAsync(
            Owner(principal, commandId: createCommand),
            EventRequest("Dentist", createCommand, note: "Bring card", reminderMinutes: 15),
            ct);
        var eventId = created.EventId!;
        var initialETag = state.Google.Events.Values.Single().ETag;

        var reschedule = await service.RescheduleEventAsync(
            Owner(principal, commandId: Guid.NewGuid()),
            eventId,
            new RescheduleCalendarEventRequest(
                CommandId: null,
                StartDateTime: "2026-12-27T12:00:00Z",
                StartDate: null,
                EndDateTime: "2026-12-27T13:00:00Z",
                EndDate: null,
                DurationMinutes: null,
                TimeZone: "UTC"),
            ct);
        Assert.Equal(CalendarOutcomes.Succeeded, reschedule.Outcome);
        Assert.Equal("2026-12-27T12:00:00.0000000+00:00", reschedule.Event!.Start.DateTime);
        Assert.Equal("Bring card", reschedule.Event.Description);
        Assert.Equal(15, reschedule.Event.Reminders!.Overrides.Single().Minutes);
        Assert.Equal("Dentist", reschedule.Event.Summary);
        Assert.Equal(initialETag, state.Google.UpdateEventCalls.Single().ExpectedETag);

        var noteCommand = Guid.NewGuid();
        var noteUpdate = await service.UpdateEventNoteAsync(
            Owner(principal, commandId: noteCommand),
            eventId,
            new UpdateCalendarEventNoteRequest(noteCommand, "Bring insurance card"),
            ct);
        Assert.Equal(CalendarOutcomes.Succeeded, noteUpdate.Outcome);
        Assert.Equal("Bring insurance card", noteUpdate.Event!.Description);
        Assert.Equal(15, noteUpdate.Event.Reminders!.Overrides.Single().Minutes);
        Assert.Equal("2026-12-27T12:00:00.0000000+00:00", noteUpdate.Event.Start.DateTime);

        state.Google.ForceUpdateConflictOnNextUpdate = true;
        var conflictCommand = Guid.NewGuid();
        var conflict = await service.UpdateEventRemindersAsync(
            Owner(principal, commandId: conflictCommand),
            eventId,
            new UpdateCalendarEventRemindersRequest(conflictCommand, 30),
            ct);
        Assert.Equal(CalendarOutcomes.Conflict, conflict.Outcome);
        Assert.Equal(conflictCommand, conflict.OperationId);
        Assert.Equal(15, state.Google.Events.Values.Single().Reminders!.Overrides.Single().Minutes);
        var stored = await ReadOperationAsync(principal.TenantId, conflictCommand, ct);
        Assert.Equal(CalendarOperationStates.Conflict, stored!.State);
    }

    [Fact]
    public async Task ExternalActorIsLimitedToExactConversationOriginAndCurrentGeneration()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        await service.GetStatusAsync(principal, ct);
        var ownerEvent = await service.CreateEventAsync(
            Owner(principal, commandId: Guid.NewGuid()),
            EventRequest("Owner event"),
            ct);

        var bindingId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var inboundMessageId = Guid.NewGuid();
        const string providerMessageId = "message-1";
        var binding = new VitreumAccountBinding(
            bindingId,
            principal.TenantId,
            principal.UserId,
            "zernio",
            "instagram",
            Guid.NewGuid(),
            "profile-1",
            "account-1",
            "instagram",
            "instagram-user-1",
            AuthorizationGeneration: 1,
            Connected: true);
        state.Bindings.SetBinding(binding);
        await SeedExternalConversationAsync(
            principal,
            bindingId,
            conversationId,
            inboundMessageId,
            providerMessageId,
            ct);
        var external = new CalendarActor(
            principal.TenantId,
            principal.UserId,
            IsOwner: false,
            Platform: "instagram",
            BindingId: bindingId,
            CounterpartyNativeId: "instagram-user-1",
            InteractionType: "dm",
            ProviderMessageId: providerMessageId);

        var customerEvent = await service.CreateEventAsync(
            external,
            EventRequest("Customer event", Guid.NewGuid()),
            ct);
        Assert.Equal(CalendarOutcomes.Succeeded, customerEvent.Outcome);
        var stored = await ReadOperationAsync(principal.TenantId, customerEvent.OperationId!.Value, ct);
        Assert.Equal(conversationId, stored!.OriginConversationId);
        Assert.Equal(inboundMessageId, stored.OriginMessageId);

        var denied = await service.GetEventAsync(external, ownerEvent.EventId, ct);
        Assert.Equal(CalendarOutcomes.AwaitingAuthorization, denied.Outcome);
        Assert.Equal("unauthorized", denied.Category);
        Assert.Equal(CalendarRecoveryActions.OwnerFollowUp, denied.Recovery);
        Assert.DoesNotContain(
            state.Google.GetEventCalls,
            call => call.EventId == ownerEvent.EventId);

        var allowed = await service.GetEventAsync(external, customerEvent.EventId, ct);
        Assert.Equal(CalendarOutcomes.Succeeded, allowed.Outcome);
        Assert.Equal("Customer event", allowed.Event!.Summary);

        var deniedList = await Assert.ThrowsAsync<CalendarAccessException>(
            () => service.ListEventsAsync(external, null, null, ct));
        Assert.Equal(CalendarOutcomes.AwaitingAuthorization, deniedList.Outcome);
        Assert.Equal(CalendarRecoveryActions.OwnerFollowUp, deniedList.Recovery);

        state.Bindings.SetBinding(binding with { AuthorizationGeneration = 2 });
        var stale = await service.GetEventAsync(external, customerEvent.EventId, ct);
        Assert.Equal(CalendarOutcomes.AwaitingAuthorization, stale.Outcome);
        Assert.Equal(CalendarRecoveryActions.OwnerFollowUp, stale.Recovery);
    }

    [Fact]
    public async Task BulkCancelReplaysOnlyUnfinishedChildrenAfterPartialFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        var principal = await GrantAsync(GoogleOAuthScopes.SignIn, ct);
        var service = GetRequiredService<CalendarService>();
        var state = GetRequiredService<CalendarTestState>();
        await service.GetStatusAsync(principal, ct);
        var first = await service.CreateEventAsync(
            Owner(principal, commandId: Guid.NewGuid()),
            EventRequest("First"),
            ct);
        var second = await service.CreateEventAsync(
            Owner(principal, commandId: Guid.NewGuid()),
            EventRequest("Second"),
            ct);
        state.Google.DeleteFailures.Enqueue(second.EventId!);
        state.Google.DeleteFailures.Enqueue(second.EventId!);
        var bulkCommand = Guid.NewGuid();
        var request = new CancelBulkCalendarEventsRequest(
            bulkCommand,
            [first.EventId!, second.EventId!],
            null,
            null,
            null);

        var partial = await service.CancelBulkAsync(Owner(principal, commandId: bulkCommand), request, ct);
        Assert.Equal(CalendarOutcomes.Ambiguous, partial.Outcome);
        Assert.Equal(2, partial.Items.Count);
        Assert.Equal(CalendarOutcomes.Succeeded, partial.Items.Single(item => item.EventId == first.EventId).Outcome);
        Assert.Equal(CalendarOutcomes.Ambiguous, partial.Items.Single(item => item.EventId == second.EventId).Outcome);
        Assert.Equal(1, state.Google.DeleteEventCalls.Count(id => id == first.EventId));
        Assert.Equal(2, state.Google.DeleteEventCalls.Count(id => id == second.EventId));

        var replay = await service.CancelBulkAsync(Owner(principal, commandId: bulkCommand), request, ct);
        Assert.Equal(CalendarOutcomes.Succeeded, replay.Outcome);
        Assert.All(replay.Items, item => Assert.Equal(CalendarOutcomes.Succeeded, item.Outcome));
        Assert.Equal(1, state.Google.DeleteEventCalls.Count(id => id == first.EventId));
        Assert.Equal(3, state.Google.DeleteEventCalls.Count(id => id == second.EventId));
        Assert.Empty(state.Google.Events);
    }

    private async Task<VitreumPrincipal> GrantAsync(
        IReadOnlyList<string> scopes,
        CancellationToken cancellationToken)
    {
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        await RecordAsync(principal, scopes, "refresh-token", cancellationToken);
        return principal;
    }

    private async Task RecordAsync(
        VitreumPrincipal principal,
        IReadOnlyList<string> scopes,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        await GetRequiredService<CalendarService>().RecordAsync(
            new GoogleCalendarGrant(
                principal.TenantId,
                principal.UserId,
                $"google-{principal.UserId:N}",
                scopes,
                refreshToken,
                "access-token",
                DateTimeOffset.UtcNow.AddHours(1)),
            cancellationToken);
    }

    private static CalendarActor Owner(
        VitreumPrincipal principal,
        Guid? turnId = null,
        int? stepIndex = null,
        Guid? commandId = null) =>
        new(
            principal.TenantId,
            principal.UserId,
            IsOwner: true,
            SourceTurnId: turnId,
            StepIndex: stepIndex,
            CommandId: commandId);

    private static CreateCalendarEventRequest EventRequest(
        string summary,
        Guid? commandId = null,
        string? note = null,
        int? reminderMinutes = null) =>
        new(
            CommandId: commandId,
            Summary: summary,
            StartDateTime: "2026-12-27T10:00:00Z",
            StartDate: null,
            EndDateTime: "2026-12-27T11:00:00Z",
            EndDate: null,
            DurationMinutes: null,
            TimeZone: "UTC",
            Note: note,
            ReminderMinutes: reminderMinutes,
            ClearReminders: null);

    private async Task SeedExternalConversationAsync(
        VitreumPrincipal principal,
        Guid bindingId,
        Guid conversationId,
        Guid inboundMessageId,
        string providerMessageId,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(principal.TenantId);
        using (var socialUow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true))
        {
            var socialDb = await GetRequiredService<IDbContextProvider<VitreumSocialDbContext>>().GetDbContextAsync();
            var connection = new UserProviderConnection(
                Guid.NewGuid(),
                principal.TenantId,
                principal.UserId,
                ProviderApiKeyDefaults.FirstId,
                ProviderApiKeyDefaults.Provider,
                ProviderApiKeyDefaults.Platform);
            socialDb.UserProviderConnections.Add(connection);
            socialDb.AccountBindings.Add(new AccountBinding(
                bindingId,
                principal.TenantId,
                principal.UserId,
                connection.Id,
                "profile-1",
                "account-1",
                "instagram-user-1",
                "instagram-user-1"));
            await socialDb.SaveChangesAsync(cancellationToken);
            await socialUow.CompleteAsync(cancellationToken);
        }

        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        var now = DateTimeOffset.UtcNow;
        db.Conversations.Add(
            new Vitreum.Admin.Conversation(
                conversationId,
                principal.TenantId,
                principal.UserId,
                bindingId,
                bindingGeneration: 1,
                "instagram",
                "instagram",
                "instagram-user-1",
                ConversationInteractionTypes.Dm,
                now));
        await db.SaveChangesAsync(cancellationToken);
        db.ConversationMessages.Add(
            new ConversationMessage(
                inboundMessageId,
                principal.TenantId,
                conversationId,
                sequence: 1,
                $"instagram:{providerMessageId}",
                ConversationActors.Customer,
                "instagram",
                "instagram-user-1",
                "hello",
                transcript: null,
                occurredAt: now,
                recordedAt: now,
                providerThreadId: null,
                providerMessageId: providerMessageId,
                postId: null,
                parentProviderMessageId: null,
                replyToMessageId: null,
                ConversationContentStates.Observed,
                ConversationVisibilities.Visible,
                sourceUpdatedAt: null,
                resultReferences: null));
        await db.SaveChangesAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
    }

    private async Task<CalendarOperation?> ReadOperationAsync(
        Guid tenantId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        using var tenantScope = GetRequiredService<ICurrentTenant>().Change(tenantId);
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
        var db = await GetRequiredService<IDbContextProvider<VitreumAdminDbContext>>().GetDbContextAsync();
        var result = await db.CalendarOperations.AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.Id == operationId,
                cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return result;
    }
}

internal sealed class CalendarTestState
{
    public FakeGoogleOAuthTokenClient Tokens { get; } = new();
    public FakeGoogleCalendarClient Google { get; } = new();
    public FakeAccountBindingReader Bindings { get; } = new();
}

internal sealed class FakeGoogleOAuthTokenClient : IGoogleOAuthTokenClient
{
    private int _refreshCalls;

    public IReadOnlyList<string> Scopes { get; set; } = GoogleOAuthScopes.SignIn;
    public string? FailureNativeError { get; set; }
    public int RefreshCalls => Volatile.Read(ref _refreshCalls);

    public Task<GoogleTokenGrant> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        var call = Interlocked.Increment(ref _refreshCalls);
        if (FailureNativeError is not null)
        {
            throw new GoogleOAuthTokenException("google.token_failed", FailureNativeError);
        }

        return Task.FromResult(
            new GoogleTokenGrant(
                $"access-{call}",
                null,
                Scopes,
                DateTimeOffset.UtcNow.AddHours(1)));
    }
}

internal sealed record FakeCalendarInsertEventCall(string CalendarId, JsonObject Body);
internal sealed record FakeCalendarUpdateEventCall(
    string CalendarId,
    string EventId,
    string ExpectedETag,
    JsonObject Body);
internal sealed record FakeCalendarEventReadCall(string CalendarId, string EventId);

internal sealed class FakeGoogleCalendarClient : IGoogleCalendarClient
{
    private readonly object _gate = new();
    private readonly Dictionary<string, GoogleCalendarEvent> _events = new(StringComparer.Ordinal);
    private int _insertCalendarCalls;
    private int _activeInsertCalendarCalls;
    private int _maxConcurrentInsertCalendarCalls;
    private int _calendarSequence;
    private int _etagSequence;

    public List<string> InsertedCalendarIds { get; } = [];
    public List<string> PatchedCalendarIds { get; } = [];
    public List<FakeCalendarInsertEventCall> InsertEventCalls { get; } = [];
    public List<FakeCalendarUpdateEventCall> UpdateEventCalls { get; } = [];
    public List<FakeCalendarEventReadCall> GetEventCalls { get; } = [];
    public List<string> DeleteEventCalls { get; } = [];
    public ConcurrentQueue<Exception> InsertCalendarFailures { get; } = new();
    public ConcurrentQueue<Exception> PatchCalendarListFailures { get; } = new();
    public ConcurrentQueue<Exception> InsertEventFailures { get; } = new();
    public ConcurrentQueue<Exception> ListEventFailures { get; } = new();
    public ConcurrentQueue<string> DeleteFailures { get; } = new();
    public bool StoreInsertedEventBeforeFailure { get; set; }
    public bool ForceUpdateConflictOnNextUpdate { get; set; }

    public int InsertCalendarCalls => Volatile.Read(ref _insertCalendarCalls);
    public int MaxConcurrentInsertCalendarCalls => Volatile.Read(ref _maxConcurrentInsertCalendarCalls);
    public IReadOnlyDictionary<string, GoogleCalendarEvent> Events
    {
        get
        {
            lock (_gate)
            {
                return _events.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            }
        }
    }

    public async Task<string> InsertCalendarAsync(
        string accessToken,
        string summary,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _insertCalendarCalls);
        var active = Interlocked.Increment(ref _activeInsertCalendarCalls);
        UpdateMaximum(ref _maxConcurrentInsertCalendarCalls, active);
        try
        {
            await Task.Yield();
            if (InsertCalendarFailures.TryDequeue(out var failure))
            {
                throw failure;
            }

            var calendarId = $"cal-{Interlocked.Increment(ref _calendarSequence)}";
            lock (_gate)
            {
                InsertedCalendarIds.Add(calendarId);
            }

            return calendarId;
        }
        finally
        {
            Interlocked.Decrement(ref _activeInsertCalendarCalls);
        }
    }

    public Task PatchCalendarListAsync(
        string accessToken,
        string calendarId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            PatchedCalendarIds.Add(calendarId);
        }

        if (PatchCalendarListFailures.TryDequeue(out var failure))
        {
            throw failure;
        }

        return Task.CompletedTask;
    }

    public Task<GoogleCalendarEvent> InsertEventAsync(
        string accessToken,
        string calendarId,
        JsonObject body,
        CancellationToken cancellationToken = default)
    {
        var eventId = body["id"]!.GetValue<string>();
        lock (_gate)
        {
            InsertEventCalls.Add(new FakeCalendarInsertEventCall(calendarId, (JsonObject)body.DeepClone()));
            if (InsertEventFailures.TryDequeue(out var failure))
            {
                if (StoreInsertedEventBeforeFailure)
                {
                    StoreEvent(calendarId, eventId, body);
                }

                throw failure;
            }

            return Task.FromResult(StoreEvent(calendarId, eventId, body));
        }
    }

    public Task<GoogleCalendarEvent?> GetEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            GetEventCalls.Add(new FakeCalendarEventReadCall(calendarId, eventId));
            _events.TryGetValue(Key(calendarId, eventId), out var found);
            return Task.FromResult(found);
        }
    }

    public Task<IReadOnlyList<GoogleCalendarEvent>> ListEventsAsync(
        string accessToken,
        string calendarId,
        string? timeMin,
        string? timeMax,
        int? maxResults = null,
        CancellationToken cancellationToken = default)
    {
        if (ListEventFailures.TryDequeue(out var failure))
        {
            throw failure;
        }

        lock (_gate)
        {
            var events = _events.Values
                .Where(item => Key(calendarId, item.Id).StartsWith($"{calendarId}\n", StringComparison.Ordinal))
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .Take(maxResults ?? int.MaxValue)
                .ToArray();
            return Task.FromResult<IReadOnlyList<GoogleCalendarEvent>>(events);
        }
    }

    public Task<GoogleCalendarEvent> UpdateEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        string expectedETag,
        JsonObject body,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            UpdateEventCalls.Add(
                new FakeCalendarUpdateEventCall(
                    calendarId,
                    eventId,
                    expectedETag,
                    (JsonObject)body.DeepClone()));
            if (ForceUpdateConflictOnNextUpdate)
            {
                ForceUpdateConflictOnNextUpdate = false;
                throw new CalendarHttpException(412, "conditionNotMet", "failedPrecondition");
            }

            var key = Key(calendarId, eventId);
            if (!_events.TryGetValue(key, out var live))
            {
                throw new CalendarHttpException(404, "notFound", "notFound");
            }

            if (!string.Equals(live.ETag, expectedETag, StringComparison.Ordinal))
            {
                throw new CalendarHttpException(412, "conditionNotMet", "failedPrecondition");
            }

            return Task.FromResult(StoreEvent(calendarId, eventId, body));
        }
    }

    public Task DeleteEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        string expectedETag,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            DeleteEventCalls.Add(eventId);
            if (DeleteFailures.TryPeek(out var failingEventId) &&
                string.Equals(failingEventId, eventId, StringComparison.Ordinal))
            {
                DeleteFailures.TryDequeue(out _);
                throw new CalendarHttpException(503, "backendError", "unavailable");
            }

            var key = Key(calendarId, eventId);
            if (!_events.TryGetValue(key, out var live))
            {
                throw new CalendarHttpException(404, "notFound", "notFound");
            }

            if (!string.Equals(live.ETag, expectedETag, StringComparison.Ordinal))
            {
                throw new CalendarHttpException(412, "conditionNotMet", "failedPrecondition");
            }

            _events.Remove(key);
            return Task.CompletedTask;
        }
    }

    private GoogleCalendarEvent StoreEvent(string calendarId, string eventId, JsonObject body)
    {
        var raw = (JsonObject)body.DeepClone();
        var etag = $"etag-{++_etagSequence}";
        raw["id"] = eventId;
        raw["etag"] = etag;
        raw["status"] = "confirmed";
        var stored = MapEvent(eventId, etag, raw);
        _events[Key(calendarId, eventId)] = stored;
        return stored;
    }

    private static GoogleCalendarEvent MapEvent(string eventId, string? etag, JsonObject raw)
    {
        var startNode = raw["start"] as JsonObject;
        var endNode = raw["end"] as JsonObject;
        return new GoogleCalendarEvent(
            eventId,
            etag,
            raw["status"]?.GetValue<string>(),
            raw["summary"]?.GetValue<string>(),
            raw["description"]?.GetValue<string>(),
            startNode is null
                ? null
                : new GoogleEventDateTime(
                    startNode["date"]?.GetValue<string>(),
                    startNode["dateTime"]?.GetValue<string>(),
                    startNode["timeZone"]?.GetValue<string>()),
            endNode is null
                ? null
                : new GoogleEventDateTime(
                    endNode["date"]?.GetValue<string>(),
                    endNode["dateTime"]?.GetValue<string>(),
                    endNode["timeZone"]?.GetValue<string>()),
            ParseReminders(raw["reminders"] as JsonObject),
            raw);
    }

    private static GoogleEventReminders? ParseReminders(JsonObject? node)
    {
        if (node is null)
        {
            return null;
        }

        var overrides = new List<GoogleEventReminder>();
        if (node["overrides"] is JsonArray array)
        {
            foreach (var item in array.OfType<JsonObject>())
            {
                overrides.Add(
                    new GoogleEventReminder(
                        item["method"]?.GetValue<string>() ?? string.Empty,
                        item["minutes"]?.GetValue<int>() ?? 0));
            }
        }

        return new GoogleEventReminders(node["useDefault"]?.GetValue<bool>(), overrides);
    }

    private static string Key(string calendarId, string eventId) => $"{calendarId}\n{eventId}";

    private static void UpdateMaximum(ref int maximum, int value)
    {
        while (true)
        {
            var current = Volatile.Read(ref maximum);
            if (value <= current)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref maximum, value, current) == current)
            {
                return;
            }
        }
    }
}

internal sealed class FakeAccountBindingReader : IAccountBindingReader
{
    private readonly object _gate = new();
    private readonly List<VitreumAccountBinding> _bindings = [];

    public void SetBinding(VitreumAccountBinding binding)
    {
        lock (_gate)
        {
            _bindings.RemoveAll(
                item => item.Id == binding.Id && item.TenantId == binding.TenantId);
            _bindings.Add(binding);
        }
    }

    public Task<VitreumAccountBinding?> GetByBindingAsync(
        Guid tenantId,
        Guid bindingId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Find(tenantId, bindingId: bindingId));

    public Task<VitreumAccountBinding?> GetAsync(
        Guid tenantId,
        Guid ownerUserId,
        Guid bindingId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Find(tenantId, ownerUserId: ownerUserId, bindingId: bindingId));

    public Task<IReadOnlyList<VitreumAccountBinding>> ListAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform = null,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var items = _bindings
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    (platform is null || string.Equals(item.Platform, platform, StringComparison.Ordinal)))
                .ToArray();
            return Task.FromResult<IReadOnlyList<VitreumAccountBinding>>(items);
        }
    }

    public Task<VitreumAccountBinding?> GetConnectedAsync(
        Guid tenantId,
        Guid ownerUserId,
        string? platform = null,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var found = _bindings
                .Where(item =>
                    item.TenantId == tenantId &&
                    item.OwnerUserId == ownerUserId &&
                    item.Connected &&
                    (platform is null || string.Equals(item.Platform, platform, StringComparison.Ordinal)))
                .OrderByDescending(item => item.AuthorizationGeneration)
                .FirstOrDefault();
            return Task.FromResult(found);
        }
    }

    private VitreumAccountBinding? Find(
        Guid tenantId,
        Guid? ownerUserId = null,
        Guid? bindingId = null)
    {
        lock (_gate)
        {
            return _bindings.SingleOrDefault(
                item =>
                    item.TenantId == tenantId &&
                    (ownerUserId is null || item.OwnerUserId == ownerUserId) &&
                    (bindingId is null || item.Id == bindingId));
        }
    }
}
