using Vitreum.Host;
using Volo.Abp;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseAutofac();
await builder.AddApplicationAsync<VitreumHostModule>();

var app = builder.Build();

await app.InitializeApplicationAsync();
await app.RunAsync();
