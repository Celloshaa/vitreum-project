using Microsoft.AspNetCore.Http;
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
}
