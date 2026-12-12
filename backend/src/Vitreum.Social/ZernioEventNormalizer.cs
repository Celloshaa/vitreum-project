using System.Text.Json;
namespace Vitreum.Social;
internal sealed class ZernioEventNormalizer : ISocialEventNormalizer
{
    public void Normalize(SocialInboundEvent item)
    {
        using var document = JsonDocument.Parse(item.PayloadJson);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        if (item.EventType == "social.message.received" && (!root.TryGetProperty("message", out var required) || required.ValueKind != JsonValueKind.Object)) throw new JsonException();
        // Any explicit origin marker is conservatively history unless explicitly live.
        var origin = Read(root, "origin");
        var historical = item.Historical || root.TryGetProperty("historical", out var flag) && flag.ValueKind == JsonValueKind.True || origin is not null && origin != "live";
        var message = root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.Object ? m : root;
        historical |= message.TryGetProperty("historical", out var nested) && nested.ValueKind == JsonValueKind.True;
        historical |= Read(message,"origin") is string messageOrigin && messageOrigin != "live";
        if (item.EventType == "social.message.received" && (Read(message,"conversationId") is null || Read(message,"platformMessageId") is null || Read(message,"direction") is null || Read(message,"platform") is null)) throw new JsonException();
        var inbound = item.EventType == "social.message.received" && Read(message,"direction") == "incoming" && Read(message,"platform") == "instagram";
        item.Normalize(Read(message,"conversationId"), Read(message,"platformMessageId") ?? Read(message,"id"),
            message.TryGetProperty("sender",out var sender) && sender.ValueKind == JsonValueKind.Object ? Read(sender,"id") : null,
            Read(message,"text"), historical, inbound);
    }
    private static string? Read(JsonElement value, string name) => value.TryGetProperty(name,out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
