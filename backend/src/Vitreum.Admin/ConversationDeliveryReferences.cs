using System.Globalization;
using System.Text.Json.Nodes;

namespace Vitreum.Admin;

internal static class ConversationDeliveryStates
{
    public static bool IsDelivered(string state) => state is "succeeded" or "confirmed" or "sent" or "reconciled";
}

internal sealed record ConversationDeliveryPartPlan(
    int PartIndex,
    Guid OperationId,
    string CommandIdentity,
    string State = "pending");

internal static class ConversationDeliveryReferences
{
    public static string CreatePending(IReadOnlyList<ConversationDeliveryPartPlan> parts)
    {
        var array = new JsonArray();
        foreach (var part in parts.OrderBy(item => item.PartIndex))
        {
            array.Add(new JsonObject
            {
                ["partIndex"] = part.PartIndex,
                ["operationId"] = part.OperationId.ToString("D"),
                ["commandIdentity"] = part.CommandIdentity,
                ["state"] = part.State,
                ["resourceId"] = null,
                ["providerRequestId"] = null,
                ["providerReadAt"] = null,
                ["updatedAt"] = null
            });
        }

        return new JsonObject
        {
            ["delivery"] = new JsonObject { ["parts"] = array }
        }.ToJsonString();
    }

    public static bool TrySetPartState(
        string? references,
        int partIndex,
        string state,
        string? resourceId,
        string? providerRequestId,
        DateTimeOffset now,
        out string updated)
    {
        var root = Parse(references);
        updated = references ?? "{}";
        if (!TryGetParts(root, out var parts))
        {
            return false;
        }

        var part = parts.OfType<JsonObject>()
            .FirstOrDefault(item => ReadInt(item["partIndex"]) == partIndex);
        if (part is null)
        {
            return false;
        }

        part["state"] = state;
        if (resourceId is not null)
        {
            part["resourceId"] = resourceId;
        }

        if (providerRequestId is not null)
        {
            part["providerRequestId"] = providerRequestId;
        }

        part["updatedAt"] = FormatTime(now);
        updated = root.ToJsonString();
        return true;
    }

    public static string? ReadPartState(string? references, int partIndex)
    {
        var root = Parse(references);
        if (!TryGetParts(root, out var parts))
        {
            return null;
        }

        return parts.OfType<JsonObject>()
            .FirstOrDefault(item => ReadInt(item["partIndex"]) == partIndex)?["state"]?.GetValue<string>();
    }

    public static bool TryMarkRead(
        string? references,
        int partIndex,
        DateTimeOffset at,
        out string updated)
    {
        var root = Parse(references);
        updated = references ?? "{}";
        if (!TryGetParts(root, out var parts))
        {
            if (partIndex != 0)
            {
                return false;
            }

            var previous = ReadTime(root["providerReadAt"]);
            if (previous is not null && previous >= at)
            {
                return true;
            }

            root["providerReadAt"] = FormatTime(at);
            updated = root.ToJsonString();
            return true;
        }

        var part = parts.OfType<JsonObject>()
            .FirstOrDefault(item => ReadInt(item["partIndex"]) == partIndex);
        if (part is null)
        {
            return false;
        }

        var prior = ReadTime(part["providerReadAt"]);
        if (prior is not null && prior >= at)
        {
            return true;
        }

        part["providerReadAt"] = FormatTime(at);
        var times = parts.OfType<JsonObject>()
            .Select(item => ReadTime(item["providerReadAt"]))
            .ToArray();
        if (times.Length > 0 && times.All(time => time is not null))
        {
            root["providerReadAt"] = FormatTime(times.Max()!.Value);
        }
        else
        {
            root.Remove("providerReadAt");
        }

        updated = root.ToJsonString();
        return true;
    }

    private static JsonObject Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new JsonObject();
        }

        return JsonNode.Parse(value) as JsonObject ?? new JsonObject();
    }

    private static bool TryGetParts(JsonObject root, out JsonArray parts)
    {
        if (root["delivery"] is JsonObject delivery && delivery["parts"] is JsonArray array)
        {
            parts = array;
            return true;
        }

        parts = [];
        return false;
    }

    private static int? ReadInt(JsonNode? node)
    {
        if (node is JsonValue value && value.TryGetValue<int>(out var number))
        {
            return number;
        }

        return null;
    }

    private static DateTimeOffset? ReadTime(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue<DateTimeOffset>(out var timestamp))
        {
            return timestamp;
        }

        return value.TryGetValue<string>(out var text) &&
               DateTimeOffset.TryParse(
                   text,
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                   out var parsed)
            ? parsed
            : null;
    }

    private static string FormatTime(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
}
