using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;

namespace Vitreum.Identity;

[DependsOn(typeof(AbpEntityFrameworkCorePostgreSqlModule))]
public sealed class VitreumIdentityModule : AbpModule
{
    private const long IdentityMigrationLockKey = 5_649_545_245_554L;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;
        var configuration = services.GetConfiguration();

        services.AddAbpDbContext<VitreumIdentityDbContext>();
        services.AddTransient<PlatformOwnerIdentityReadService>();
        services.AddSingleton(GoogleAuthContract.FromConfiguration(configuration));
        services.AddHttpClient<IGoogleOidcClient, GoogleOidcClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        Configure<AbpDbContextOptions>(options => options.UseNpgsql());
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        using var scope = context.ServiceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumIdentityDbContext>();

        db.Database.OpenConnection();
        var connection = db.Database.GetDbConnection();
        using var command = connection.CreateCommand();
        var lockAcquired = false;

        try
        {
            command.CommandText = $"SELECT pg_advisory_lock({IdentityMigrationLockKey})";
            command.ExecuteScalar();
            lockAcquired = true;
            db.Database.Migrate();
        }
        finally
        {
            try
            {
                if (lockAcquired)
                {
                    command.CommandText = $"SELECT pg_advisory_unlock({IdentityMigrationLockKey})";
                    command.ExecuteScalar();
                }
            }
            finally
            {
                db.Database.CloseConnection();
            }
        }

        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var bootstrapUserIdValue = configuration["Identity:PlatformOwnerBootstrapUserId"];
        if (!string.IsNullOrWhiteSpace(bootstrapUserIdValue))
        {
            if (!Guid.TryParse(bootstrapUserIdValue, out var bootstrapUserId))
            {
                throw new InvalidOperationException(
                    "Identity:PlatformOwnerBootstrapUserId must be a valid VitreumUser GUID.");
            }

            var identity = scope.ServiceProvider.GetRequiredService<VitreumIdentityService>();
            identity.EnsurePlatformOwnerBootstrapAsync(bootstrapUserId).GetAwaiter().GetResult();
        }
    }
}
