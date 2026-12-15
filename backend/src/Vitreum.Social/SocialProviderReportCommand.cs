using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Vitreum.Social;

/// <summary>Read-only provider diagnostics for the host operator, never a tenant HTTP endpoint.</summary>
public static class SocialProviderReportCommand
{
    private static readonly JsonSerializerOptions ReportJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly string[] AttributionFields = ["profileId", "externalId", "accountId"];
    public static async Task<int> RunAsync(IServiceProvider services, string[] arguments,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var request = Parse(arguments);
            var client = services.GetRequiredService<ZernioV2Client>();
            // Read/validate before creating output. Refuse replacement, symlink following and shared access.
            var report = Read(client, request.Operation, request.Path);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(report, report.GetType(),
                ReportJson);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using var output = new FileStream(request.Output, options);
            await output.WriteAsync(bytes, cancellationToken);
            return 0;
        }
        catch (SocialProviderException error)
        {
            // Provider response bodies, credentials and billing details never go to host logs.
            Console.Error.WriteLine(error.Code);
            return 1;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("social_provider_report_invalid_request_or_output");
            return 2;
        }
    }

    internal static (string Operation, string Path, string Output) Parse(string[] arguments)
    {
        if (arguments.Length < 2 || string.IsNullOrWhiteSpace(arguments[1]))
            throw new ArgumentException("Report kind and a new private output path are required.");
        var mapped = arguments[0] switch
        {
            // Zernio: getUsage — GET /usage. Team counters, limits and current-period use.
            // Use: operator capacity/health diagnostics; requires a team-wide key (scoped keys return 403).
            // Ref: https://zernio.com/openapi-v2.json — operationId=getUsage
            "usage" => (Operation: "getUsage", Path: "/usage"),
            // Zernio: getUsageSpend — GET /usage/spend. Read actual usage charges and attribution.
            // Use: operator usage observability, never plan changes; dates <=366 days and exclusive scope selectors.
            // Ref: https://zernio.com/openapi-v2.json — operationId=getUsageSpend
            "spend" => (Operation: "getUsageSpend", Path: "/usage/spend"),
            // Zernio: getBilling — GET /billing. Payer plan, period, balance, caps and access status.
            // Use: operator diagnosis of provider suspension/capacity; team-wide credential, read-only.
            // Ref: https://zernio.com/openapi-v2.json — operationId=getBilling
            "billing" => (Operation: "getBilling", Path: "/billing"),
            // Zernio: getBillingCredits — GET /billing/credits. Remaining recurring and one-time credits.
            // Use: operator capacity monitoring; usage-based payer authority, no purchase or billing mutation.
            // Ref: https://zernio.com/openapi-v2.json — operationId=getBillingCredits
            "credits" => (Operation: "getBillingCredits", Path: "/billing/credits"),
            _ => throw new ArgumentException("Unknown report.")
        };
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 2; index < arguments.Length; index += 2)
        {
            if (index + 1 == arguments.Length ||
                !(arguments[0] == "spend" && arguments[index] is ("--period" or "--fromDate" or "--toDate" or "--granularity" or
                    "--groupBy" or "--profileId" or "--externalId" or "--accountId") ||
                  arguments[0] == "usage" && arguments[index] is ("--profileId" or "--externalId" or "--reconcile" or "--include")) ||
                string.IsNullOrWhiteSpace(arguments[index + 1]) || arguments[index + 1].Length > 255 ||
                !fields.TryAdd(arguments[index][2..], arguments[index + 1]))
                throw new ArgumentException("Invalid or repeated report field.");
        }
        if (fields.TryGetValue("period", out var period) && period is not ("current" or "previous") ||
            fields.TryGetValue("granularity", out var granularity) && granularity is not ("day" or "month" or "total") ||
            fields.TryGetValue("groupBy", out var grouping) && grouping is not ("profile" or "account") ||
            AttributionFields.Count(fields.ContainsKey) > 1 ||
            fields.TryGetValue("reconcile", out var reconcile) && reconcile is not ("true" or "false"))
            throw new ArgumentException("Invalid report scope.");
        var hasFrom = fields.TryGetValue("fromDate", out var fromText);
        var hasTo = fields.TryGetValue("toDate", out var toText);
        if (hasFrom != hasTo || hasFrom && (fields.ContainsKey("period") ||
            !DateOnly.TryParseExact(fromText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) ||
            !DateOnly.TryParseExact(toText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to) ||
            to < from || to.DayNumber - from.DayNumber > 366))
            throw new ArgumentException("Invalid report dates.");
        var query = string.Join("&", fields.Select(field => $"{field.Key}={Uri.EscapeDataString(field.Value)}"));
        return (mapped.Operation, mapped.Path + (query.Length == 0 ? "" : "?" + query), arguments[1]);
    }

    internal static IInstagramProviderPayload Read(ZernioV2Client client, string operation, string path) =>
        // Generated strict provider contracts stay inside this operator boundary, outside Admin/domain contracts.
        operation switch
        {
            "getUsage" => client.Send<InstagramProviderUsage>(HttpMethod.Get, path, operation),
            "getUsageSpend" => client.Send<InstagramProviderUsageSpend>(HttpMethod.Get, path, operation),
            "getBilling" => client.Send<InstagramProviderBilling>(HttpMethod.Get, path, operation),
            "getBillingCredits" => client.Send<InstagramProviderBillingCredits>(HttpMethod.Get, path, operation),
            _ => throw new ArgumentException("Unknown report.")
        };
}
