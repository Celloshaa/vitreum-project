using Vitreum.Host;
using Vitreum.Social;
using Volo.Abp;

var reportMode = args.Length > 0 && args[0] == "--social-provider-report";
var builder = WebApplication.CreateBuilder(reportMode ? Array.Empty<string>() : args);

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

await app.InitializeApplicationAsync();
await app.RunAsync();
