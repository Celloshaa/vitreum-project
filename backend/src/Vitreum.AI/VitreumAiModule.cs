using CommunityToolkit.VectorData.PgVector;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenAI;
using System.ClientModel;
using System.ClientModel.Primitives;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;

namespace Vitreum.AI;

[DependsOn(typeof(AbpEntityFrameworkCorePostgreSqlModule))]
public sealed class VitreumAiModule : AbpModule
{
    private const long MigrationLockKey = 5_649_545_245_550L;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;
        var configuration = services.GetConfiguration();
        var connectionString = configuration["ConnectionStrings:Default"]
            ?? throw new InvalidOperationException("Missing Default connection string.");

        services.AddAbpDbContext<VitreumAiDbContext>();
        Configure<AbpDbContextOptions>(options => options.UseNpgsql());

        services.AddDistributedPostgresCache(options =>
        {
            options.ConnectionString = connectionString;
            options.SchemaName = "public";
            options.TableName = "VitreumAiDistributedCache";
            options.CreateIfNotExists = true;
            options.UseWAL = false;
            options.ExpiredItemsDeletionInterval = TimeSpan.FromMinutes(30);
            options.DefaultSlidingExpiration = TimeSpan.FromDays(7);
        });

        services.AddSingleton(_ => AiRuntimeOptions.From(configuration));
        services.AddSingleton<VitreumAiExecutionContextAccessor>();
        services.AddSingleton<AiCacheTraceAccessor>();
        services.AddSingleton<VstV1Meter>();
        services.AddSingleton<IAiUsageLedgerStore>(sp =>
            new EfAiUsageLedgerStore(sp.GetRequiredService<IServiceScopeFactory>()));
        services.AddSingleton(sp =>
            new AiUsageRecorder(
                sp.GetRequiredService<IAiUsageLedgerStore>(),
                sp.GetRequiredService<ILogger<AiUsageRecorder>>()));
        services.AddSingleton<AiUsageReadService>();
        services.AddTransient<PersonalizationStore>();

        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<AiRuntimeOptions>();
            return AiChatRouting.CloudflareClient(options.AccountId, options.ApiToken);
        });
        services.AddHttpClient(OpenRouterGenerationUsageClient.HttpClientName);
        services.AddSingleton<IOpenRouterGenerationUsageClient, OpenRouterGenerationUsageClient>();

        services.AddSingleton<IAiChatClientFactory, AiChatClientFactory>();

        services.AddKeyedSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
            AiEmbeddingServices.ApprovedFacts,
            BuildCachedEmbeddings);
        services.AddKeyedSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
            AiEmbeddingServices.TransientQuery,
            BuildTransientEmbeddings);
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
            sp.GetRequiredKeyedService<IEmbeddingGenerator<string, Embedding<float>>>(
                AiEmbeddingServices.ApprovedFacts));

        services.AddPostgresVectorStore(connectionString);
        services.AddHttpClient(CloudflareWorkersTranscriptionService.HttpClientName);
        services.AddSingleton<IAiTranscriptionService, CloudflareWorkersTranscriptionService>();
    }

    private static IEmbeddingGenerator<string, Embedding<float>> BuildCachedEmbeddings(
        IServiceProvider services,
        object? _)
    {
        var options = services.GetRequiredService<AiRuntimeOptions>();
        var provider = BuildProviderEmbeddings(services, options);
        var cached = new VitreumDistributedCachingEmbeddingGenerator(
            provider,
            services.GetRequiredService<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(),
            services.GetRequiredService<AiCacheTraceAccessor>(),
            options.EmbeddingModel);
        return new MeteredEmbeddingGenerator(
            cached,
            options.EmbeddingModel,
            services.GetRequiredService<VitreumAiExecutionContextAccessor>(),
            services.GetRequiredService<AiCacheTraceAccessor>(),
            services.GetRequiredService<VstV1Meter>(),
            services.GetRequiredService<AiUsageRecorder>(),
            EmbeddingProviderName(options));
    }

    private static IEmbeddingGenerator<string, Embedding<float>> BuildTransientEmbeddings(
        IServiceProvider services,
        object? _)
    {
        var options = services.GetRequiredService<AiRuntimeOptions>();
        var provider = BuildProviderEmbeddings(services, options);
        return new MeteredEmbeddingGenerator(
            provider,
            options.EmbeddingModel,
            services.GetRequiredService<VitreumAiExecutionContextAccessor>(),
            services.GetRequiredService<AiCacheTraceAccessor>(),
            services.GetRequiredService<VstV1Meter>(),
            services.GetRequiredService<AiUsageRecorder>(),
            EmbeddingProviderName(options));
    }

    private static IEmbeddingGenerator<string, Embedding<float>> BuildProviderEmbeddings(
        IServiceProvider services,
        AiRuntimeOptions options) =>
        (options.EmbeddingProvider == AiRuntimeOptions.OpenRouterProvider
            ? new OpenAIClient(new ApiKeyCredential(options.OpenRouterApiKey ?? throw new InvalidOperationException("OpenRouter embedding credential is missing.")),
                new OpenAIClientOptions { Endpoint = options.OpenRouterEndpoint, RetryPolicy = new ClientRetryPolicy(0) })
            : services.GetRequiredService<OpenAIClient>())
            .GetEmbeddingClient(options.EmbeddingModel)
            .AsIEmbeddingGenerator();

    private static string EmbeddingProviderName(AiRuntimeOptions options) => options.EmbeddingProvider;

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        using var scope = context.ServiceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitreumAiDbContext>();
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
