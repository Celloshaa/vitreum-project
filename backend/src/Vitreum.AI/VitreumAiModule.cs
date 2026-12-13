using CommunityToolkit.VectorData.PgVector;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;
using System.ClientModel;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;

namespace Vitreum.AI;

[DependsOn(typeof(AbpEntityFrameworkCorePostgreSqlModule))]
public sealed class VitreumAiModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;
        var configuration = services.GetConfiguration();

        services.AddSingleton(_ => AiRuntimeOptions.From(configuration));

        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<AiRuntimeOptions>();
            return new OpenAIClient(
                new ApiKeyCredential(options.ApiToken),
                new OpenAIClientOptions { Endpoint = options.OpenAiEndpoint });
        });

        services.AddSingleton<IChatClient>(sp =>
        {
            var options = sp.GetRequiredService<AiRuntimeOptions>();
            var client = sp.GetRequiredService<OpenAIClient>()
                .GetChatClient(options.ChatModel)
                .AsIChatClient();

            return new ChatClientBuilder(client)
                .UseFunctionInvocation()
                .Build();
        });

        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
        {
            var options = sp.GetRequiredService<AiRuntimeOptions>();
            return sp.GetRequiredService<OpenAIClient>()
                .GetEmbeddingClient(options.EmbeddingModel)
                .AsIEmbeddingGenerator();
        });

        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing Default connection string.");

        services.AddPostgresVectorStore(connectionString);
        services.AddSingleton<IAiTranscriptionService, CloudflareWorkersTranscriptionService>();
    }
}
