using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Vitreum.Social;

namespace Vitreum.Host;

internal static class VitreumBrowserBridgeHost
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static async Task<int> RunAsync()
    {
        var listenUrl = VitreumBrowserBridgeEnvironment.ReadListenUrl();
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
        builder.WebHost.UseUrls(listenUrl);
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var router = new VitreumBrowserBridgeRouter(VitreumBrowserBridgeEnvironment.CreateManager);

        app.MapGet("/openapi.json", () => Results.Json(new Dictionary<string, object?>
        {
            ["openapi"] = "3.1.0",
            ["info"] = new Dictionary<string, object?>
            {
                ["title"] = "Vitreum Browser Bridge",
                ["version"] = "1.0.0",
            },
            ["paths"] = new Dictionary<string, object?>(),
        }));
        app.MapGet("/health", () => Results.Json(new Dictionary<string, object?> { ["status"] = "ok" }));

        app.MapPost("/v1/browser/start", async (HttpContext context) =>
        {
            var body = await ReadJsonBodyAsync(context, context.RequestAborted).ConfigureAwait(false);
            var response = await router.StartAsync(GetSecretHeader(context), body, context.RequestAborted)
                .ConfigureAwait(false);
            await WriteResponseAsync(context, response).ConfigureAwait(false);
        });

        app.MapGet("/v1/browser/{profileId}/status", async (HttpContext context, string profileId) =>
        {
            var expectedPlatformUserId = ReadQuery(context, "expectedPlatformUserId");
            var sourceId = ReadQuery(context, "sourceId");
            var response = await router.StatusAsync(
                GetSecretHeader(context),
                profileId,
                expectedPlatformUserId,
                sourceId,
                context.RequestAborted).ConfigureAwait(false);
            await WriteResponseAsync(context, response).ConfigureAwait(false);
        });

        app.MapPost("/v1/browser/{profileId}/stop", async (HttpContext context, string profileId) =>
        {
            var response = await router.StopAsync(GetSecretHeader(context), profileId, context.RequestAborted)
                .ConfigureAwait(false);
            await WriteResponseAsync(context, response).ConfigureAwait(false);
        });

        app.MapPost("/v1/browser/{profileId}/viewer-state", async (HttpContext context, string profileId) =>
        {
            var body = await ReadJsonBodyAsync(context, context.RequestAborted).ConfigureAwait(false);
            var response = await router.ViewerStateAsync(
                GetSecretHeader(context),
                profileId,
                body,
                context.RequestAborted).ConfigureAwait(false);
            await WriteResponseAsync(context, response).ConfigureAwait(false);
        });

        app.MapPost("/v1/browser/{profileId}/disconnect", async (HttpContext context, string profileId) =>
        {
            var body = await ReadJsonBodyAsync(context, context.RequestAborted).ConfigureAwait(false);
            var response = await router.DisconnectAsync(
                GetSecretHeader(context),
                profileId,
                body,
                context.RequestAborted).ConfigureAwait(false);
            await WriteResponseAsync(context, response).ConfigureAwait(false);
        });

        try
        {
            await app.RunAsync().ConfigureAwait(false);
        }
        finally
        {
            await router.ShutdownAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
        }

        return 0;
    }

    private static async Task<JsonElement?> ReadJsonBodyAsync(HttpContext context, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(
                context.Request.Body,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetSecretHeader(HttpContext context)
    {
        return context.Request.Headers.TryGetValue("X-Vitreum-Browser-Bridge-Secret", out var values)
            ? values.ToString()
            : null;
    }

    private static string? ReadQuery(HttpContext context, string name)
    {
        return context.Request.Query.TryGetValue(name, out var values) ? values.ToString() : null;
    }

    private static async Task WriteResponseAsync(HttpContext context, VitreumBrowserBridgeResponse response)
    {
        context.Response.StatusCode = response.StatusCode;
        context.Response.ContentType = "application/json";
        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            response.Body,
            JsonOptions,
            context.RequestAborted).ConfigureAwait(false);
    }
}
