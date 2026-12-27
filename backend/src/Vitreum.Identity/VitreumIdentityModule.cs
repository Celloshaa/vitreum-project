using Microsoft.EntityFrameworkCore;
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
        var googleAuth = GoogleAuthContract.FromConfiguration(configuration);
        services.AddSingleton(googleAuth);
        services.AddTransient<IProductOwnerIdentity, ProductOwnerIdentity>();
        services.AddHttpClient<GoogleOidcClient>();
        services.AddTransient<IGoogleOidcClient>(provider =>
            provider.GetRequiredService<GoogleOidcClient>());
        services.AddTransient<IGoogleOAuthTokenClient>(provider =>
            provider.GetRequiredService<GoogleOidcClient>());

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
    }
}
