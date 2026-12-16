using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Vitreum.Social;

/// <summary>
/// Explicit host-operator provider administration for capabilities without a tenant HTTP surface.
/// Never registered as a tenant controller; writes require confirmation and every output goes only
/// to a new private file because some provider responses are secret-bearing.
/// </summary>
public static class SocialProviderOperatorCommand
{
    private const long MaximumInputBytes = 64L * 1024 * 1024;
    private const string InvalidRequestCode = "social_provider_operator_invalid_request_or_output";
    private static readonly JsonSerializerOptions OutputJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static readonly HashSet<string> KnownOperations = new(StringComparer.Ordinal)
    {
        "getConnectionSettings", "getProfile", "listProfiles", "getOAuthApp", "listOAuthApps", "getConnectionDomain",
        "getWebhook", "listWebhooks", "getWebhookCredentials", "listWebhookDeliveries", "listTeamWebhookDeliveries",
        "getAutomationSettings", "getAutomationCatalog", "getAutomationTemplate", "listAutomationTemplates",
        "getAutomationDryRunSample",
        "createConnectionDomain", "updateConnectionDomain", "deleteConnectionDomain", "createConnectionDomainCheck",
        "createOAuthApp", "updateOAuthApp", "deleteOAuthApp", "createOAuthAppCheck", "updateProfile",
        "createWebhook", "updateWebhook", "deleteWebhook", "createWebhookTest", "createWebhookRedelivery",
        "updateAutomationSettings", "createAccountLeadForm", "createLeadFormTestLead", "createAutomationDryRun",
        "startAutomationRun", "updateAutomation", "deleteAccount", "purgeConversations",
        "updateWorkspaceInboxSync", "validatePostJob"
    };

    private static readonly HashSet<string> WriteOperations = new(StringComparer.Ordinal)
    {
        "createConnectionDomain", "updateConnectionDomain", "deleteConnectionDomain", "createConnectionDomainCheck",
        "createOAuthApp", "updateOAuthApp", "deleteOAuthApp", "createOAuthAppCheck", "updateProfile",
        "createWebhook", "updateWebhook", "deleteWebhook", "createWebhookTest", "createWebhookRedelivery",
        "updateAutomationSettings", "createAccountLeadForm", "createLeadFormTestLead", "createAutomationDryRun",
        "startAutomationRun", "updateAutomation", "deleteAccount", "purgeConversations",
        "updateWorkspaceInboxSync", "validatePostJob"
    };

    private static readonly HashSet<string> RequiresId = new(StringComparer.Ordinal)
    {
        "getProfile", "getOAuthApp", "getConnectionDomain", "getWebhook", "getWebhookCredentials",
        "listWebhookDeliveries", "getAutomationTemplate", "getAutomationDryRunSample",
        "updateConnectionDomain", "deleteConnectionDomain", "createConnectionDomainCheck",
        "updateOAuthApp", "deleteOAuthApp", "createOAuthAppCheck", "updateProfile",
        "updateWebhook", "deleteWebhook", "createWebhookTest", "createWebhookRedelivery",
        "createAccountLeadForm", "createLeadFormTestLead", "createAutomationDryRun", "startAutomationRun",
        "updateAutomation", "deleteAccount", "updateWorkspaceInboxSync"
    };

    private static readonly HashSet<string> RequiresIdempotencyKey = new(StringComparer.Ordinal)
    {
        "createWebhook", "createWebhookRedelivery", "createAccountLeadForm", "createLeadFormTestLead",
        "startAutomationRun", "deleteAccount", "purgeConversations", "validatePostJob"
    };

    private static readonly HashSet<string> AcceptsInput = new(StringComparer.Ordinal)
    {
        "listProfiles", "listOAuthApps", "listWebhooks", "listWebhookDeliveries", "listTeamWebhookDeliveries",
        "listAutomationTemplates", "createConnectionDomain", "updateConnectionDomain", "createOAuthApp",
        "updateOAuthApp", "updateProfile", "createWebhook", "updateWebhook", "createWebhookTest",
        "updateAutomationSettings", "createAccountLeadForm", "createLeadFormTestLead", "createAutomationDryRun",
        "startAutomationRun", "updateAutomation", "deleteAccount", "purgeConversations",
        "updateWorkspaceInboxSync", "validatePostJob"
    };

    public static async Task<int> RunAsync(IServiceProvider services, string[] arguments,
        CancellationToken cancellationToken = default)
    {
        OperatorInvocation invocation;
        try
        {
            invocation = Parse(arguments);
        }
        catch (ArgumentException)
        {
            Console.Error.WriteLine(InvalidRequestCode);
            return 2;
        }

        FileStream? output = null;
        try
        {
            string? input = null;
            if (invocation.InputPath is not null)
            {
                var info = new FileInfo(invocation.InputPath);
                if (!info.Exists || info.Length > MaximumInputBytes)
                    throw new ArgumentException("Input JSON file is missing or too large.");
                input = await File.ReadAllTextAsync(invocation.InputPath, cancellationToken);
            }

            var gateway = services.GetRequiredService<ZernioRestV2Gateway>();
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            output = new FileStream(invocation.OutputPath, options);

            var result = Execute(gateway, invocation, input);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(result, result.GetType(), OutputJson);
            await output.WriteAsync(bytes, cancellationToken);
            await output.FlushAsync(cancellationToken);
            await output.DisposeAsync();
            output = null;
            return 0;
        }
        catch (ZernioGatewayException error)
        {
            Console.Error.WriteLine(error.Code);
            return 1;
        }
        catch (SocialProviderException error)
        {
            Console.Error.WriteLine(error.Code);
            return 1;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException or JsonException)
        {
            Console.Error.WriteLine(InvalidRequestCode);
            return 2;
        }
        finally
        {
            if (output is not null)
            {
                try
                {
                    output.Dispose();
                    File.Delete(invocation.OutputPath);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    internal static OperatorInvocation Parse(string[] arguments)
    {
        if (arguments.Length < 2 || string.IsNullOrWhiteSpace(arguments[0]))
            throw new ArgumentException("An operation and a new private output path are required.");
        var operation = arguments[0];
        if (!KnownOperations.Contains(operation))
            throw new ArgumentException("Unknown operator operation.");

        string? output = null, input = null, id = null, deliveryId = null, idempotencyKey = null, expectedVersion = null;
        var confirmWrite = false;
        var flags = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var index = 1; index < arguments.Length;)
        {
            var flag = arguments[index];
            if (flag == "--confirm-write")
            {
                if (confirmWrite)
                    throw new ArgumentException("Repeated confirmation flag.");
                confirmWrite = true;
                index++;
                continue;
            }
            if (flag is not ("--output" or "--input" or "--id" or "--delivery-id" or "--idempotency-key" or "--expected-version") ||
                index + 1 >= arguments.Length || !flags.TryAdd(flag, null))
                throw new ArgumentException("Unknown, repeated or incomplete operator flag.");
            var value = arguments[index + 1];
            var limit = flag is "--output" or "--input" ? 4096 : 255;
            if (string.IsNullOrWhiteSpace(value) || value.Length > limit || value.Any(char.IsControl))
                throw new ArgumentException("Invalid operator flag value.");
            flags[flag] = value;
            index += 2;
        }

        flags.TryGetValue("--output", out output);
        flags.TryGetValue("--input", out input);
        flags.TryGetValue("--id", out id);
        flags.TryGetValue("--delivery-id", out deliveryId);
        flags.TryGetValue("--idempotency-key", out idempotencyKey);
        flags.TryGetValue("--expected-version", out expectedVersion);

        if (output is null)
            throw new ArgumentException("A new private output path is required.");
        if (WriteOperations.Contains(operation) != confirmWrite)
            throw new ArgumentException("Write operations require explicit confirmation and reads must not confirm writes.");
        if (RequiresId.Contains(operation) != (id is not null))
            throw new ArgumentException("Invalid resource id flag for operation.");
        if (RequiresIdempotencyKey.Contains(operation) != (idempotencyKey is not null))
            throw new ArgumentException("Invalid idempotency key flag for operation.");
        if ((operation == "createWebhookRedelivery") != (deliveryId is not null))
            throw new ArgumentException("Invalid delivery id flag for operation.");
        if (expectedVersion is not null && operation != "updateAutomation")
            throw new ArgumentException("Invalid expected version flag for operation.");
        if (!AcceptsInput.Contains(operation) && input is not null)
            throw new ArgumentException("Invalid input flag for operation.");

        return new OperatorInvocation(operation, output, input, id, deliveryId, idempotencyKey, expectedVersion, confirmWrite);
    }

    internal static SocialProviderOperatorOutput Execute(ZernioRestV2Gateway gateway, OperatorInvocation invocation,
        string? inputJson)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(invocation);
        var operation = invocation.Operation;
        return operation switch
        {
            // Configuration/profile reads without a tenant route.
            "getConnectionSettings" => Result(operation, gateway.ReadConnectionSettings()),
            "getProfile" => Result(operation, gateway.GetProfile(Resource(invocation))),
            "listProfiles" => ListProfiles(gateway, operation, inputJson),
            "getOAuthApp" => Success(operation, gateway.GetOAuthApp(Resource(invocation))),
            "listOAuthApps" => ListOAuthApps(gateway, operation, inputJson),
            "getConnectionDomain" => Success(operation, gateway.GetConnectionDomain(Resource(invocation))),
            // Webhook ingress diagnostics/configuration.
            "getWebhook" => Result(operation, gateway.GetWebhook(Resource(invocation))),
            "listWebhooks" => Result(operation, gateway.ListWebhooks(Page(inputJson))),
            "getWebhookCredentials" => Result(operation, gateway.GetWebhookCredentials(Resource(invocation))),
            "listWebhookDeliveries" => ListWebhookDeliveries(gateway, invocation, operation, inputJson),
            "listTeamWebhookDeliveries" => ListTeamWebhookDeliveries(gateway, operation, inputJson),
            // Automation qualification reads.
            "getAutomationSettings" => Result(operation, gateway.GetAutomationSettings()),
            "getAutomationCatalog" => Result(operation, gateway.GetAutomationCatalog()),
            "getAutomationTemplate" => Result(operation, gateway.GetAutomationTemplate(Resource(invocation))),
            "listAutomationTemplates" => ListAutomationTemplates(gateway, operation, inputJson),
            "getAutomationDryRunSample" => Result(operation, gateway.GetAutomationDryRunSample(Resource(invocation))),
            // Configuration/domain/OAuth/profile administration writes.
            "createConnectionDomain" => Success(operation, gateway.CreateConnectionDomain(
                RequiredInput<OperatorHostnameInput>(inputJson, operation).Hostname)),
            "updateConnectionDomain" => Success(operation, gateway.UpdateConnectionDomain(
                Resource(invocation), RequiredInput<OperatorConnectDomainInput>(inputJson, operation).ConnectEnabled)),
            "deleteConnectionDomain" => Delete(() => gateway.DeleteConnectionDomain(Resource(invocation)), operation),
            "createConnectionDomainCheck" => Success(operation, gateway.CheckConnectionDomain(Resource(invocation))),
            "createOAuthApp" => Success(operation, gateway.CreateOAuthApp(
                RequiredInput<ZernioOAuthAppWrite>(inputJson, operation))),
            "updateOAuthApp" => Success(operation, gateway.UpdateOAuthApp(
                Resource(invocation), RequiredInput<ZernioOAuthAppUpdate>(inputJson, operation))),
            "deleteOAuthApp" => Delete(() => gateway.DeleteOAuthApp(Resource(invocation)), operation),
            "createOAuthAppCheck" => Success(operation, gateway.CheckOAuthApp(Resource(invocation))),
            "updateProfile" => Result(operation, gateway.UpdateProfile(Resource(invocation),
                RequiredInput<InstagramProviderUpdateProfileRequest>(inputJson, operation))),
            // Webhook ingress administration writes.
            "createWebhook" => Result(operation, gateway.CreateWebhook(
                RequiredInput<InstagramProviderCreateWebhookRequest>(inputJson, operation), Key(invocation))),
            "updateWebhook" => Result(operation, gateway.UpdateWebhook(Resource(invocation),
                RequiredInput<InstagramProviderUpdateWebhookRequest>(inputJson, operation))),
            "deleteWebhook" => Result(operation, gateway.DeleteWebhook(Resource(invocation))),
            "createWebhookTest" => Result(operation, gateway.CreateWebhookTest(Resource(invocation),
                OptionalInput(inputJson, static () => new InstagramProviderCreateWebhookTestRequest()))),
            "createWebhookRedelivery" => Result(operation, gateway.CreateWebhookRedelivery(
                Resource(invocation), Delivery(invocation), Key(invocation))),
            "updateAutomationSettings" => Result(operation, gateway.UpdateAutomationSettings(
                RequiredInput<OperatorAutomationSettingsInput>(inputJson, operation).CommentLinkTrackingEnabled)),
            // Lead form, automation authoring and workspace operations.
            "createAccountLeadForm" => CreateLeadForm(gateway, invocation, operation, inputJson),
            "createLeadFormTestLead" => Result(operation, gateway.CreateLeadFormTestLead(
                Resource(invocation), RequiredInput<InstagramProviderCreateLeadFormTestLeadRequest>(inputJson, operation),
                Key(invocation))),
            "createAutomationDryRun" => Result(operation, gateway.CreateAutomationDryRun(
                Resource(invocation), OptionalInput(inputJson, static () => new InstagramProviderCreateAutomationDryRunRequest()))),
            "startAutomationRun" => Result(operation, gateway.StartAutomationRun(
                Resource(invocation), RequiredInput<InstagramProviderStartAutomationRunRequest>(inputJson, operation),
                Key(invocation))),
            "updateAutomation" => UpdateAutomation(gateway, invocation, operation, inputJson),
            "deleteAccount" => Result(operation, gateway.DisconnectAccountWithReceipt(
                Resource(invocation), Key(invocation),
                OptionalInput(inputJson, static () => new OperatorDeleteAccountInput()).Purge)),
            "purgeConversations" => Result(operation, gateway.PurgeConversations(
                RequiredInput<InstagramProviderPurgeConversationsRequest>(inputJson, operation), Key(invocation))),
            "updateWorkspaceInboxSync" => Result(operation, gateway.UpdateWorkspaceInboxSync(
                Resource(invocation), RequiredInput<OperatorWorkspaceInboxSyncInput>(inputJson, operation).Enabled)),
            "validatePostJob" => Success(operation, gateway.ValidatePostCsv(
                RequiredInput<OperatorValidatePostInput>(inputJson, operation).Csv, Key(invocation))),
            _ => throw new ArgumentException("Unknown operator operation.")
        };
    }

    private static SocialProviderOperatorOutput ListProfiles(ZernioRestV2Gateway gateway, string operation,
        string? inputJson)
    {
        var input = OptionalInput(inputJson, static () => new OperatorProfileListInput());
        var page = input.Page ?? new SocialPageRequest();
        page.Validate();
        return Result(operation, gateway.ListProfiles(page, input.Filter));
    }

    private static SocialProviderOperatorOutput ListOAuthApps(ZernioRestV2Gateway gateway, string operation,
        string? inputJson)
    {
        var page = OptionalInput(inputJson, static () => new SocialPageRequest());
        page.Validate();
        return Result(operation, gateway.ListOAuthApps(page));
    }

    private static SocialProviderOperatorOutput ListWebhookDeliveries(ZernioRestV2Gateway gateway,
        OperatorInvocation invocation, string operation, string? inputJson)
    {
        var input = OptionalInput(inputJson, static () => new OperatorWebhookDeliveryListInput());
        var page = input.Page ?? new SocialPageRequest();
        page.Validate();
        return Result(operation, gateway.ListWebhookDeliveries(Resource(invocation), page, input.Filter));
    }

    private static SocialProviderOperatorOutput ListTeamWebhookDeliveries(ZernioRestV2Gateway gateway, string operation,
        string? inputJson)
    {
        var input = OptionalInput(inputJson, static () => new OperatorWebhookDeliveryListInput());
        var page = input.Page ?? new SocialPageRequest();
        page.Validate();
        return Result(operation, gateway.ListTeamWebhookDeliveries(page, input.Filter));
    }

    private static SocialProviderOperatorOutput ListAutomationTemplates(ZernioRestV2Gateway gateway,
        string operation, string? inputJson)
    {
        var input = OptionalInput(inputJson, static () => new OperatorTemplateListInput());
        var page = input.Page ?? new SocialPageRequest();
        page.Validate();
        return Result(operation, gateway.ListAutomationTemplates(page, input.ProviderTemplates));
    }

    private static SocialProviderOperatorOutput CreateLeadForm(ZernioRestV2Gateway gateway,
        OperatorInvocation invocation, string operation, string? inputJson)
    {
        var input = RequiredInput<OperatorLeadFormInput>(inputJson, operation);
        return Result(operation, gateway.CreateAccountLeadForm(Resource(invocation), input.Request, Key(invocation), input.Stage));
    }

    private static SocialProviderOperatorOutput UpdateAutomation(ZernioRestV2Gateway gateway,
        OperatorInvocation invocation, string operation, string? inputJson) =>
        Result(operation, gateway.UpdateAutomationDefinition(Resource(invocation),
            RequiredInput<InstagramProviderUpdateAutomationRequest>(inputJson, operation), invocation.ExpectedVersion));

    private static SocialPageRequest Page(string? inputJson)
    {
        var page = OptionalInput(inputJson, static () => new SocialPageRequest());
        page.Validate();
        return page;
    }

    private static T RequiredInput<T>(string? inputJson, string operation) where T : class =>
        inputJson is null
            ? throw new ArgumentException($"Operation {operation} requires a JSON input file.")
            : JsonSerializer.Deserialize<T>(inputJson, ZernioV2Client.JsonOptions)
              ?? throw new ArgumentException($"Operation {operation} input is null.");

    private static T OptionalInput<T>(string? inputJson, Func<T> fallback) where T : class =>
        inputJson is null ? fallback() : RequiredInput<T>(inputJson, "operator");

    private static string Resource(OperatorInvocation invocation) =>
        Required(invocation.ResourceId, "resource id");

    private static string Delivery(OperatorInvocation invocation) =>
        Required(invocation.DeliveryId, "delivery id");

    private static string Key(OperatorInvocation invocation) =>
        Required(invocation.IdempotencyKey, "idempotency key");

    private static string Required(string? value, string label) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 255 && !value.Any(char.IsControl)
            ? value
            : throw new ArgumentException($"Invalid {label}.");

    private static SocialProviderOperatorOutput Result(string operation, InstagramProviderResult result) =>
        new(operation, "succeeded", result.Payload, result.Id);

    private static SocialProviderOperatorOutput Delete(Action action, string operation)
    {
        action();
        return Success(operation);
    }

    private static SocialProviderOperatorOutput Success(string operation, object? data = null) =>
        new(operation, "succeeded", data);
}

internal sealed record OperatorInvocation(string Operation, string OutputPath, string? InputPath, string? ResourceId,
    string? DeliveryId, string? IdempotencyKey, string? ExpectedVersion, bool ConfirmWrite);

internal sealed record SocialProviderOperatorOutput(string Operation, string State, object? Data = null, string? Id = null);

internal sealed record OperatorHostnameInput(string Hostname);
internal sealed record OperatorConnectDomainInput(bool ConnectEnabled);
internal sealed record OperatorAutomationSettingsInput(bool CommentLinkTrackingEnabled);
internal sealed record OperatorWorkspaceInboxSyncInput(bool Enabled);
internal sealed record OperatorDeleteAccountInput(bool Purge = false);
internal sealed record OperatorValidatePostInput(string Csv);
internal sealed record OperatorLeadFormInput(InstagramProviderLeadFormRequestOption1 Request, bool Stage = false);
internal sealed record OperatorProfileListInput(SocialPageRequest? Page = null, ZernioProfileFilter? Filter = null);
internal sealed record OperatorTemplateListInput(SocialPageRequest? Page = null, bool ProviderTemplates = false);
internal sealed record OperatorWebhookDeliveryListInput(SocialPageRequest? Page = null, ZernioWebhookDeliveryFilter? Filter = null);
