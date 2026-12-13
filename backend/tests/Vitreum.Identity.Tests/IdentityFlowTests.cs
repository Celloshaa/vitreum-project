using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
    public async Task PlatformOwnerCapabilityPersistsAcrossReloginAndOwnerEndpointsReauthorizeServerSide()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var requestSession = GetRequiredService<VitreumRequestSession>();
        var ownerSubject = $"google-owner-{Guid.NewGuid():N}";
        var owner = await identity.GetOrCreateExternalUserAsync(
            "google",
            ownerSubject,
            "owner@example.test",
            true,
            "Owner User",
            cancellationToken);
        var ordinary = await identity.CreateUserAsync(cancellationToken);

        Assert.NotEqual(owner.TenantId, ordinary.TenantId);
        Assert.True(await identity.EnsurePlatformOwnerBootstrapAsync(owner.UserId, cancellationToken));
        Assert.True(await identity.HasCapabilityAsync(
            owner.UserId,
            VitreumCapability.PlatformOwner,
            cancellationToken));
        Assert.False(await identity.EnsurePlatformOwnerBootstrapAsync(ordinary.UserId, cancellationToken));

        var ownerSession = await identity.StartSessionAsync(owner.UserId, cancellationToken);
        var ordinarySession = await identity.StartSessionAsync(ordinary.UserId, cancellationToken);

        var currentUserController = new VitreumCurrentUserController(identity, requestSession);
        var ownerHttp = new DefaultHttpContext();
        ownerHttp.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={ownerSession:N}";
        currentUserController.ControllerContext = new ControllerContext { HttpContext = ownerHttp };

        var currentOwner = await currentUserController.GetCurrentUser(cancellationToken);
        Assert.True(currentOwner.Authenticated);
        Assert.Equal(owner.UserId, currentOwner.UserId);
        Assert.Equal(owner.TenantId, currentOwner.TenantId);
        Assert.Equal("Owner User", currentOwner.DisplayName);
        Assert.Equal("owner@example.test", currentOwner.Email);
        Assert.True(currentOwner.PlatformOwner);
        Assert.Equal("no-store", ownerHttp.Response.Headers.CacheControl.ToString());

        var serializedCurrentUser = JsonSerializer.Serialize(currentOwner);
        Assert.DoesNotContain(ownerSubject, serializedCurrentUser, StringComparison.Ordinal);
        Assert.DoesNotContain("subject", serializedCurrentUser, StringComparison.OrdinalIgnoreCase);

        var ownerApi = new VitreumOwnerIdentityController(identity, requestSession);
        ownerApi.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        Assert.IsType<UnauthorizedResult>(await ownerApi.GrantPlatformOwner(ordinary.UserId, cancellationToken));
        Assert.False(await identity.HasCapabilityAsync(
            ordinary.UserId,
            VitreumCapability.PlatformOwner,
            cancellationToken));

        var ordinaryHttp = new DefaultHttpContext();
        ordinaryHttp.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={ordinarySession:N}";
        ownerApi.ControllerContext = new ControllerContext { HttpContext = ordinaryHttp };
        Assert.IsType<ForbidResult>(await ownerApi.GrantPlatformOwner(ordinary.UserId, cancellationToken));
        Assert.False(await identity.HasCapabilityAsync(
            ordinary.UserId,
            VitreumCapability.PlatformOwner,
            cancellationToken));

        ownerApi.ControllerContext = new ControllerContext { HttpContext = ownerHttp };
        Assert.IsType<NoContentResult>(await ownerApi.GrantPlatformOwner(ordinary.UserId, cancellationToken));
        Assert.True(await identity.HasCapabilityAsync(
            ordinary.UserId,
            VitreumCapability.PlatformOwner,
            cancellationToken));

        await identity.EndSessionAsync(ownerSession, cancellationToken);
        var replacementOwnerSession = await identity.StartSessionAsync(owner.UserId, cancellationToken);
        var reloginHttp = new DefaultHttpContext();
        reloginHttp.Request.Headers.Cookie = $"{VitreumSessionCookie.Name}={replacementOwnerSession:N}";
        currentUserController.ControllerContext = new ControllerContext { HttpContext = reloginHttp };
        var currentOwnerAfterRelogin = await currentUserController.GetCurrentUser(cancellationToken);
        Assert.True(currentOwnerAfterRelogin.PlatformOwner);
        Assert.Equal(owner.UserId, currentOwnerAfterRelogin.UserId);

        ownerApi.ControllerContext = new ControllerContext { HttpContext = reloginHttp };
        Assert.IsType<NoContentResult>(await ownerApi.RevokePlatformOwner(ordinary.UserId, cancellationToken));
        Assert.False(await identity.HasCapabilityAsync(
            ordinary.UserId,
            VitreumCapability.PlatformOwner,
            cancellationToken));

        var lastOwnerError = await Assert.ThrowsAsync<BusinessException>(() =>
            ownerApi.RevokePlatformOwner(owner.UserId, cancellationToken));
        Assert.Equal("identity.last_platform_owner_required", lastOwnerError.Code);
        Assert.True(await identity.HasCapabilityAsync(
            owner.UserId,
            VitreumCapability.PlatformOwner,
            cancellationToken));
    }

    [Fact]
    public async Task PlatformOwnerReadModelsDenyOrdinaryUsersAndExposeSafeCrossTenantIdentityEvidence()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = GetRequiredService<VitreumIdentityService>();
        var reads = GetRequiredService<PlatformOwnerIdentityReadService>();
        var ownerSubject = $"google-owner-read-{Guid.NewGuid():N}";
        var targetSubject = $"google-target-read-{Guid.NewGuid():N}";
        var owner = await identity.GetOrCreateExternalUserAsync(
            "google", ownerSubject, "owner-read@example.test", true, "Owner Read", cancellationToken);
        var target = await identity.GetOrCreateExternalUserAsync(
            "google", targetSubject, "target-read@example.test", true, "Target Read", cancellationToken);
        Assert.NotEqual(owner.TenantId, target.TenantId);
        await EnsurePlatformOwnerGrantAsync(owner.UserId, cancellationToken);

        var denied = await Assert.ThrowsAsync<BusinessException>(() =>
            reads.GetUsersAsync(target.UserId, 200, cancellationToken));
        Assert.Equal("identity.platform_owner_required", denied.Code);

        var overview = await reads.GetOverviewAsync(owner.UserId, cancellationToken);
        var users = await reads.GetUsersAsync(owner.UserId, 500, cancellationToken);
        var targetRow = Assert.Single(users, item => item.UserId == target.UserId);
        Assert.Equal(target.TenantId, targetRow.TenantId);
        Assert.Equal("Target Read", targetRow.DisplayName);
        Assert.Equal("target-read@example.test", targetRow.Email);
        Assert.False(targetRow.PlatformOwner);
        Assert.True(overview.UserCount >= 2);
        Assert.True(overview.TenantCount >= 2);
        Assert.True(overview.PlatformOwnerCount >= 1);

        var audit = await reads.GetCapabilityAuditAsync(owner.UserId, 500, cancellationToken);
        Assert.Contains(audit, item => item.UserId == owner.UserId && item.Source == "test-fixture");

        var serialized = JsonSerializer.Serialize(new { users, audit });
        Assert.DoesNotContain(ownerSubject, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(targetSubject, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("passwordHash", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("subject", serialized, StringComparison.OrdinalIgnoreCase);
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
            GetRequiredService<VitreumRequestSession>());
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
            GetRequiredService<VitreumRequestSession>());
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

        command.CommandText =
            """SELECT COUNT(*) FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213182000_AddPlatformOwnerCapabilities'""";
        var capabilityMigrationCount = Assert.IsType<long>(await command.ExecuteScalarAsync(cancellationToken));
        Assert.Equal(1L, capabilityMigrationCount);
    }

    private async Task EnsurePlatformOwnerGrantAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();
        if (await db.CapabilityGrants.AnyAsync(
                grant => grant.UserId == userId && grant.Capability == VitreumCapability.PlatformOwner,
                cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        db.CapabilityGrants.Add(new UserCapabilityGrant(
            Guid.NewGuid(),
            userId,
            VitreumCapability.PlatformOwner,
            now,
            userId,
            "test-fixture"));
        db.CapabilityAudits.Add(new UserCapabilityAudit(
            Guid.NewGuid(),
            userId,
            VitreumCapability.PlatformOwner,
            "grant",
            now,
            userId,
            "test-fixture"));
        await db.SaveChangesAsync(cancellationToken);
    }
}
