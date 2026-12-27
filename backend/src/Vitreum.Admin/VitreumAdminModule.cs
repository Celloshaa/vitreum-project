using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;
using Vitreum.AI;
using Vitreum.Identity;
using Vitreum.Knowledge;
using Vitreum.Social;

namespace Vitreum.Admin;

[DependsOn(
    typeof(AbpEntityFrameworkCorePostgreSqlModule),
    typeof(VitreumAiModule),
    typeof(VitreumKnowledgeModule),
    typeof(VitreumSocialModule))]
public sealed class VitreumAdminModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;

        services.AddAbpDbContext<VitreumAdminDbContext>();
        services.AddTransient<ConversationStore>();
        services.AddTransient<IBusinessMemoryMediaStore, ConversationMediaReader>();
        services.AddTransient<AdminInstagramOperations>();
        services.AddTransient<InstagramPostObservationStore>();
        services.AddTransient<InstagramChannelEvidenceReader>();
        services.AddTransient<AdminInstagramMediaResolver>();
        services.AddTransient<AdminConversationCoordinator>();
        services.AddTransient<IHandoffService, HandoffService>();
        services.AddTransient<ISocialReadReceiptApplier, AdminSocialInboundConsumer>();
        services.AddTransient<ConversationCore>();
        services.AddHttpClient<IGoogleCalendarClient, GoogleCalendarClient>();
        services.AddTransient<CalendarService>();
        services.AddTransient<IGoogleCalendarGrantSink>(serviceProvider =>
            serviceProvider.GetRequiredService<CalendarService>());
        services.AddSingleton<InstagramDryRunEvidenceStore>();
        services.AddTransient<InstagramDmDryRun>();
        services.AddTransient<InstagramCommentDryRun>();
        services.AddHostedService<AdminAiWorker>();

        Configure<AbpDbContextOptions>(options => options.UseNpgsql());
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        using var scope = context.ServiceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAdminDbContext>();
        db.Database.Migrate();
    }
}
