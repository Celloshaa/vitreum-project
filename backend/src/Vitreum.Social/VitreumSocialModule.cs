using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;
using Vitreum.Identity;

namespace Vitreum.Social;

[DependsOn(
    typeof(AbpEntityFrameworkCorePostgreSqlModule),
    typeof(VitreumIdentityModule))]
public sealed class VitreumSocialModule : AbpModule
{
    private const long MigrationLockKey = 5_649_545_245_550L;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;
        var configuration = services.GetConfiguration();

        var provider = configuration["Social:Provider"] ?? "zernio";
        if (!string.Equals(provider, "zernio", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Unsupported Social provider: {provider}.");
        services.AddSingleton<IInstagramProviderConnectionPort, ZernioConnectionPort>();
        services.AddSingleton<IInstagramProviderOperatingPort, ZernioOperatingPort>();
        services.AddTransient<SocialCommandExecutor>();
        services.AddTransient<ISocialOutboundCommandLedger>(serviceProvider => serviceProvider.GetRequiredService<SocialCommandExecutor>());
        services.AddTransient<IInstagramOperatingPlane, InstagramOperatingPlane>();
        services.AddTransient<IInstagramBindingReader, InstagramBindingReader>();
        services.AddTransient<IAccountBindingReader, AccountBindingReader>();
        services.AddHostedService<SocialInboundWorker>();
        services.AddTransient<SocialInboundProcessor>();
        services.AddTransient<ISocialReadReceiptReconciler>(serviceProvider => serviceProvider.GetRequiredService<SocialInboundProcessor>());
        services.AddAbpDbContext<VitreumSocialDbContext>();
        services.AddSingleton(InstagramConnectionEnvironment.FromConfiguration(configuration));
        var zernio = ZernioV2Contract.FromConfiguration(configuration);
        services.AddSingleton(zernio);
        services.AddSingleton(ZernioWebhookContract.FromConfiguration(configuration));
        services.AddSingleton(ZernioRecoveryContract.FromConfiguration(configuration));

        var browserBridge = VitreumBrowserBridgeContract.FromConfiguration(configuration);
        services.AddSingleton(browserBridge);
        services.AddHttpClient<IVitreumBrowserBridge, HttpVitreumBrowserBridge>();

        services.AddHttpClient(ZernioV2Client.HttpClientName);
        services.AddSingleton<ZernioV2Client>();
        services.AddSingleton<ZernioRestV2Gateway>();
        services.AddSingleton<IZernioGateway>(serviceProvider =>
            serviceProvider.GetRequiredService<ZernioRestV2Gateway>());
        services.AddSingleton<IZernioConnectionAdministration>(serviceProvider =>
            serviceProvider.GetRequiredService<ZernioRestV2Gateway>());
        services.AddTransient<IInstagramConnectionService, InstagramConnectionService>();
        services.AddTransient<IAdvancedProfileService, AdvancedProfileService>();
        services.AddTransient<AccountBindingEvidenceHandler>();
        services.AddSingleton<VitreumBrowserProjectionLease>();
        services.AddTransient<IVitreumBrowserService, VitreumBrowserService>();
        services.AddTransient<IVitreumSessionEndHandler, VitreumBrowserSessionEndHandler>();
        services.AddTransient<IZernioWebhookIngress, ZernioWebhookIngress>();

        Configure<AbpDbContextOptions>(options => options.UseNpgsql());
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        using var scope = context.ServiceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumSocialDbContext>();
        db.Database.OpenConnection();
        var connection = db.Database.GetDbConnection();
        using var command = connection.CreateCommand();
        var lockAcquired = false;
        try
        {
            command.CommandText = $"SELECT pg_advisory_lock({MigrationLockKey})";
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
                    command.CommandText = $"SELECT pg_advisory_unlock({MigrationLockKey})";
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
