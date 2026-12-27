using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Xunit;

namespace Vitreum.Identity.Tests;

[DependsOn(typeof(VitreumIdentityModule), typeof(AbpAutofacModule))]
public sealed class IdentityTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings__Default is required for Identity integration tests.");
        }

        Configure<AbpDbConnectionOptions>(options =>
        {
            options.ConnectionStrings.Default = connectionString;
        });
    }
}

public sealed class IdentityFlowTests : AbpIntegratedTest<IdentityTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }
    [Fact]
    public async Task UserAndSessionAreDurableAndLogoutKeepsTheUser()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        VitreumPrincipal principal;
        Guid sessionId;

        using (var firstScope = RootServiceProvider.CreateScope())
        {
            var identity = firstScope.ServiceProvider.GetRequiredService<VitreumIdentityService>();
            principal = await identity.CreateUserAsync(cancellationToken);
            sessionId = await identity.StartSessionAsync(principal.UserId, cancellationToken);
        }

        using (var secondScope = RootServiceProvider.CreateScope())
        {
            var identity = secondScope.ServiceProvider.GetRequiredService<VitreumIdentityService>();
            Assert.Equal(principal, await identity.ResolveSessionAsync(sessionId, cancellationToken));

            await identity.EndSessionAsync(sessionId, cancellationToken);
            Assert.Null(await identity.ResolveSessionAsync(sessionId, cancellationToken));

            var currentTenant = secondScope.ServiceProvider.GetRequiredService<ICurrentTenant>();
            using (currentTenant.Change(principal.TenantId))
            {
                Assert.Equal(principal, await identity.GetUserForCurrentTenantAsync(principal.UserId, cancellationToken));
            }
        }
    }

    [Fact]
    public async Task UserLookupIsIsolatedByCurrentTenant()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var currentTenant = GetRequiredService<ICurrentTenant>();

        using (currentTenant.Change(Guid.NewGuid()))
        {
            Assert.Null(await identity.GetUserForCurrentTenantAsync(principal.UserId, cancellationToken));
        }

        using (currentTenant.Change(principal.TenantId))
        {
            Assert.Equal(principal, await identity.GetUserForCurrentTenantAsync(principal.UserId, cancellationToken));
        }
    }

    [Fact]
    public async Task ExternalIdentityReusesTheSameVitreumUserAndTenant()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var subject = $"google-{Guid.NewGuid():N}";

        var first = await identity.GetOrCreateExternalUserAsync(
            "google",
            subject,
            "first@example.test",
            true,
            "First User",
            cancellationToken);

        var second = await identity.GetOrCreateExternalUserAsync(
            "GOOGLE",
            subject,
            "updated@example.test",
            true,
            "Updated User",
            cancellationToken);

        var other = await identity.GetOrCreateExternalUserAsync(
            "google",
            $"google-{Guid.NewGuid():N}",
            "other@example.test",
            true,
            "Other User",
            cancellationToken);

        Assert.Equal(first, second);
        Assert.NotEqual(first.UserId, other.UserId);
        Assert.NotEqual(first.TenantId, other.TenantId);
    }



    [Fact]
    public async Task SessionControllerAuthenticatesCredentialsAndCreatesADurableProductSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var username = $"user-{Guid.NewGuid():N}";
        const string password = "correct-password";
        await identity.SetCredentialsAsync(principal.UserId, username, password, cancellationToken);

        var controller = new VitreumSessionController(
            identity,
            GetRequiredService<VitreumRequestSession>(),
            Array.Empty<IVitreumSessionEndHandler>(),
            NullLogger<VitreumSessionController>.Instance);
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        controller.ControllerContext = new ControllerContext { HttpContext = http };

        var started = await controller.StartSession(
            new LoginRequest(username, password),
            cancellationToken);

        Assert.True(started.Authenticated);
        var setCookie = http.Response.Headers.SetCookie.ToString();
        Assert.Contains($"{VitreumSessionCookie.Name}=", setCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", setCookie, StringComparison.OrdinalIgnoreCase);

        var pair = setCookie.Split(';', StringSplitOptions.RemoveEmptyEntries)[0];
        Assert.NotNull(pair);
        var rawSessionId = pair[(VitreumSessionCookie.Name.Length + 1)..];
        Assert.True(Guid.TryParseExact(rawSessionId, "N", out var sessionId));
        Assert.Equal(principal, await identity.ResolveSessionAsync(sessionId, cancellationToken));

        var followup = new DefaultHttpContext();
        followup.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={rawSessionId}";
        controller.ControllerContext = new ControllerContext { HttpContext = followup };

        var current = await controller.GetSession(cancellationToken);
        Assert.True(current.Authenticated);
    }

    [Fact]
    public async Task SessionControllerRejectsInvalidCredentialsWithoutCreatingASession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var principal = await identity.CreateUserAsync(cancellationToken);
        var username = $"user-{Guid.NewGuid():N}";
        await identity.SetCredentialsAsync(principal.UserId, username, "correct-password", cancellationToken);

        var controller = new VitreumSessionController(
            identity,
            GetRequiredService<VitreumRequestSession>(),
            Array.Empty<IVitreumSessionEndHandler>(),
            NullLogger<VitreumSessionController>.Instance);
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        controller.ControllerContext = new ControllerContext { HttpContext = http };

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            controller.StartSession(
                new LoginRequest(username, "wrong-password"),
                cancellationToken));

        Assert.Equal("identity.invalid_credentials", error.Code);
        Assert.Empty(http.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public async Task WebsiteCredentialMigrationIsApplied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            """SELECT COUNT(*) FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207074500_AddWebsiteCredentials'""";

        var count = Assert.IsType<long>(await command.ExecuteScalarAsync(cancellationToken));
        Assert.Equal(1L, count);
    }

    [Fact]
    public void GoogleAuthorizationRequestsOnlyCalendarAppCreatedScope()
    {
        var contract = new GoogleAuthContract(
            "client-id",
            "client-secret",
            "https://vitreum.test");
        var client = new GoogleOidcClient(new HttpClient(), contract);

        var url = client.CreateAuthorizationUrl("state-value", "nonce-value", "challenge-value");
        var query = url.Split('?', 2)[1]
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                part => Uri.UnescapeDataString(part[0]),
                part => Uri.UnescapeDataString(part[1]),
                StringComparer.Ordinal);

        Assert.Equal(
            "openid email profile https://www.googleapis.com/auth/calendar.app.created",
            query["scope"]);
        Assert.Equal("offline", query["access_type"]);
        Assert.DoesNotContain("calendar.freebusy", query["scope"], StringComparison.Ordinal);
        Assert.DoesNotContain("calendar.events", query["scope"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeniedCalendarConsentAndGrantSinkFailureKeepGoogleSignInSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var contract = new GoogleAuthContract(
            "client-id",
            "client-secret",
            "https://vitreum.test");
        var dataProtection = new EphemeralDataProtectionProvider();
        var google = new FakeGoogleOidcClient
        {
            GrantedScopes = [GoogleOAuthScopes.OpenId, GoogleOAuthScopes.Email, GoogleOAuthScopes.Profile]
        };
        var sink = new ThrowingCalendarGrantSink();

        var startController = new GoogleAuthController(
            identity,
            google,
            contract,
            dataProtection,
            [],
            NullLogger<GoogleAuthController>.Instance);
        var startHttp = new DefaultHttpContext();
        startHttp.Request.Scheme = "https";
        startController.ControllerContext = new ControllerContext { HttpContext = startHttp };

        var started = Assert.IsType<RedirectResult>(startController.Start());
        Assert.StartsWith("https://accounts.google.test/", started.Url, StringComparison.Ordinal);
        var flowPair = startHttp.Response.Headers.SetCookie.ToString()
            .Split(';', StringSplitOptions.RemoveEmptyEntries)[0];
        Assert.StartsWith("vitreum_google_oauth=", flowPair, StringComparison.Ordinal);

        var callbackController = new GoogleAuthController(
            identity,
            google,
            contract,
            dataProtection,
            [sink],
            NullLogger<GoogleAuthController>.Instance);
        var callbackHttp = new DefaultHttpContext();
        callbackHttp.Request.Scheme = "https";
        callbackHttp.Request.Headers.Cookie = flowPair;
        callbackController.ControllerContext = new ControllerContext { HttpContext = callbackHttp };

        var callback = await callbackController.Callback(
            "authorization-code",
            google.LastState,
            null,
            cancellationToken);

        Assert.Equal("/dashboard", Assert.IsType<RedirectResult>(callback).Url);
        Assert.NotNull(sink.Grant);
        Assert.DoesNotContain(GoogleOAuthScopes.CalendarAppCreated, sink.Grant!.GrantedScopes);
        var sessionCookie = callbackHttp.Response.Headers.SetCookie.ToString();
        Assert.Contains($"{VitreumSessionCookie.Name}=", sessionCookie, StringComparison.Ordinal);
        var sessionPair = sessionCookie.Split(';', StringSplitOptions.RemoveEmptyEntries)[0];
        var rawSessionId = sessionPair[(VitreumSessionCookie.Name.Length + 1)..];
        Assert.True(Guid.TryParseExact(rawSessionId, "N", out var sessionId));
        Assert.NotNull(await identity.ResolveSessionAsync(sessionId, cancellationToken));
    }
}

internal sealed class FakeGoogleOidcClient : IGoogleOidcClient
{
    private static int _subjectSequence;

    public IReadOnlyList<string> GrantedScopes { get; set; } = GoogleOAuthScopes.SignIn;
    public string? LastState { get; private set; }

    public string CreateAuthorizationUrl(string state, string nonce, string codeChallenge)
    {
        LastState = state;
        return "https://accounts.google.test/authorize";
    }

    public Task<GoogleTokenExchangeResult> ExchangeAndValidateAsync(
        string code,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default)
    {
        var subject = $"google-test-{Interlocked.Increment(ref _subjectSequence)}";
        return Task.FromResult(
            new GoogleTokenExchangeResult(
                new GoogleIdentity(subject, $"{subject}@example.test", true, "Google Test User"),
                new GoogleTokenGrant(
                    "access-token",
                    "refresh-token",
                    GrantedScopes,
                    DateTimeOffset.UtcNow.AddHours(1))));
    }
}

internal sealed class ThrowingCalendarGrantSink : IGoogleCalendarGrantSink
{
    public GoogleCalendarGrant? Grant { get; private set; }

    public Task RecordAsync(
        GoogleCalendarGrant grant,
        CancellationToken cancellationToken = default)
    {
        Grant = grant;
        throw new InvalidOperationException("Calendar grant persistence failed.");
    }
}
