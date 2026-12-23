using Vitreum.Host;
using Vitreum.Knowledge;
using Vitreum.Social;
using Volo.Abp;

var reportMode = args.Length > 0 && args[0] == "--social-provider-report";
var operatorMode = args.Length > 0 && args[0] == "--social-provider-operator";
var backfillBusinessMemoryMode = args.Length > 0 && args[0] == "--backfill-business-memory";
var builder = WebApplication.CreateBuilder(
    reportMode || operatorMode || backfillBusinessMemoryMode ? Array.Empty<string>() : args);

builder.Host.UseAutofac();
await builder.AddApplicationAsync<VitreumHostModule>();

var app = builder.Build();

if (reportMode)
{
    // Host access is the operator authority. Do not initialize migrations or start web/background workers.
    Environment.ExitCode = await SocialProviderReportCommand.RunAsync(app.Services, args[1..]);
    await app.DisposeAsync();
    return;
}

if (operatorMode)
{
    // Explicit host-operator administration only; writes require --confirm-write and never touch tenant HTTP.
    Environment.ExitCode = await SocialProviderOperatorCommand.RunAsync(app.Services, args[1..]);
    await app.DisposeAsync();
    return;
}

if (backfillBusinessMemoryMode)
{
    await app.InitializeApplicationAsync();
    Environment.ExitCode = await BusinessMemoryBackfill.RunAsync(app.Services);
    await app.DisposeAsync();
    return;
}

await app.InitializeApplicationAsync();
await app.RunAsync();
