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
    private const long MigrationLockKey = 5_649_545_245_550L;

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
        services.AddSingleton(System.Threading.Channels.Channel.CreateUnbounded<KbCompactionRequest>(
            new System.Threading.Channels.UnboundedChannelOptions { SingleReader = true }));
        services.AddHostedService<KbCompactionWorker>();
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
