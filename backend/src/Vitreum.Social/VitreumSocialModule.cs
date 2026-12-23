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
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;
        var configuration = services.GetConfiguration();

        var provider = configuration["Social:Provider"] ?? "zernio";
        if (!string.Equals(provider, "zernio", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Unsupported Social provider: {provider}.");
        services.AddSingleton(SocialBudgetOptions.Read(configuration));
        services.AddSingleton<SocialRequestBudget>();
        services.AddSingleton<IInstagramProviderConnectionPort, ZernioConnectionPort>();
        services.AddSingleton<IInstagramProviderOperatingPort, ZernioOperatingPort>();
        services.AddTransient<SocialCommandExecutor>();
        services.AddTransient<IInstagramOperatingPlane, InstagramOperatingPlane>();
        services.AddTransient<IInstagramBindingReader, InstagramBindingReader>();
        services.AddHostedService<SocialInboundWorker>();
        services.AddTransient<SocialInboundProcessor>();
        services.AddAbpDbContext<VitreumSocialDbContext>();
        services.AddSingleton(InstagramConnectionEnvironment.FromConfiguration(configuration));
        var zernio = ZernioV2Contract.FromConfiguration(configuration);
        services.AddSingleton(zernio);
        services.AddSingleton(ZernioWebhookContract.FromConfiguration(configuration));
        services.AddSingleton(ZernioRecoveryContract.FromConfiguration(configuration));

        var browserBridge = VitreumBrowserBridgeContract.FromConfiguration(configuration);
        services.AddSingleton(browserBridge);
        services.AddHttpClient<IVitreumBrowserBridge, HttpVitreumBrowserBridge>(client =>
        {
            client.Timeout = browserBridge.HttpTimeout;
        });

        services.AddHttpClient(ZernioV2Client.HttpClientName, client =>
        {
            client.Timeout = zernio.HttpTimeout;
        });
        services.AddSingleton<ZernioV2Client>();
        services.AddSingleton<ZernioRestV2Gateway>();
        services.AddSingleton<IZernioGateway>(serviceProvider =>
            serviceProvider.GetRequiredService<ZernioRestV2Gateway>());
        services.AddSingleton<IZernioConnectionAdministration>(serviceProvider =>
            serviceProvider.GetRequiredService<ZernioRestV2Gateway>());
        services.AddTransient<IInstagramConnectionService, InstagramConnectionService>();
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
        db.Database.Migrate();
    }
}
