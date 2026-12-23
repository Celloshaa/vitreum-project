using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;
using Vitreum.AI;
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
        services.AddTransient<AdminInstagramOperations>();
        services.AddTransient<InstagramChannelEvidenceReader>();
        services.AddTransient<AdminInstagramMediaResolver>();
        services.AddTransient<AdminAgentRuntime>();
        services.AddTransient<RelationshipMemoryService>();
        services.AddTransient<AdminConversationCoordinator>();
        services.AddTransient<BusinessMemoryHistoryProvider>();
        services.AddTransient<ConversationCore>();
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
