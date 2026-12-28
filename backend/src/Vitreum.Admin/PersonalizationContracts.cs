using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitreum.Admin;

public sealed record PersonalizationToneDto(
    string Key,
    string DisplayNameFa,
    string Text,
    bool Overridden);

public sealed record PersonalizationChannelDto(
    string ChannelKey,
    string HistoryScope,
    IReadOnlyList<string> AllowedCapabilities,
    IReadOnlyList<string> ServerCapabilities,
    string? ResponsePolicy,
    bool ResponsePolicyOverridden,
    string? ToneKey,
    string EffectiveToneKey,
    string EffectiveToneText);

public sealed record PersonalizationNodeInstructionDto(
    string NodeKey,
    string DisplayNameFa,
    string DefaultText,
    string? OverrideText);

public sealed record PersonalizationDto(
    string? ResponseInstruction,
    string ToneKey,
    string ToneText,
    string? Warmth,
    string? Enthusiasm,
    string? HeadersAndLists,
    string? Emoji,
    IReadOnlyList<PersonalizationToneDto> Tones,
    IReadOnlyList<PersonalizationChannelDto> Channels,
    IReadOnlyList<PersonalizationNodeInstructionDto> NodeInstructions);

public sealed record PersonalizationErrorDto(string Code, string Message);

public sealed record PersonalizationErrorEnvelopeDto(PersonalizationErrorDto Error);

[JsonConverter(typeof(UpdatePersonalizationChannelRequestConverter))]
public sealed class UpdatePersonalizationChannelRequest
{
    internal HashSet<string> Present { get; } = new(StringComparer.Ordinal);

    public string? ChannelKey { get; set; }
    public string? ResponsePolicy { get; set; }
    public string? ToneKey { get; set; }
    public IReadOnlyList<string>? AllowedCapabilities { get; set; }
}

public sealed class UpdatePersonalizationNodeInstructionRequest
{
    public string? NodeKey { get; set; }
    public string? Text { get; set; }
    internal bool TextSpecified { get; set; }
}

[JsonConverter(typeof(UpdatePersonalizationRequestConverter))]
public sealed class UpdatePersonalizationRequest
{
    internal HashSet<string> Present { get; } = new(StringComparer.Ordinal);

    public string? ResponseInstruction { get; set; }
    public string? ToneKey { get; set; }
    public string? ToneText { get; set; }
    public string? Warmth { get; set; }
    public string? Enthusiasm { get; set; }
    public string? HeadersAndLists { get; set; }
    public string? Emoji { get; set; }
    public IReadOnlyList<UpdatePersonalizationChannelRequest>? Channels { get; set; }
    public IReadOnlyList<UpdatePersonalizationNodeInstructionRequest>? NodeInstructions { get; set; }
}

internal static class PersonalizationJsonReader
{
    internal static string ReadString(ref Utf8JsonReader reader, string field)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Field '{field}' must be a string.");
        }

        return reader.GetString() ?? string.Empty;
    }

    internal static string? ReadNullableString(ref Utf8JsonReader reader, string field)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString();
        }

        throw new JsonException($"Field '{field}' must be a string or null.");
    }

    internal static List<string>? ReadStringListOrNull(ref Utf8JsonReader reader, string field)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException($"Field '{field}' must be an array of strings or null.");
        }

        var values = new List<string>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return values;
            }

            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException($"Field '{field}' must contain only strings.");
            }

            values.Add(reader.GetString() ?? string.Empty);
        }

        throw new JsonException($"Unexpected end of JSON in '{field}'.");
    }

    internal static List<UpdatePersonalizationNodeInstructionRequest> ReadNodeInstructions(
        ref Utf8JsonReader reader,
        string field)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return [];
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException($"Field '{field}' must be an array of objects or null.");
        }

        var items = new List<UpdatePersonalizationNodeInstructionRequest>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return items;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException($"Each '{field}' entry must be an object.");
            }

            var item = new UpdatePersonalizationNodeInstructionRequest();
            var sawNodeKey = false;
            while (true)
            {
                if (!reader.Read())
                {
                    throw new JsonException("Unexpected end of JSON.");
                }

                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException("A property name is required.");
                }

                var name = reader.GetString() ?? string.Empty;
                if (!reader.Read())
                {
                    throw new JsonException("Unexpected end of JSON.");
                }

                switch (name.ToLowerInvariant())
                {
                    case "nodekey":
                        item.NodeKey = ReadString(ref reader, name);
                        sawNodeKey = true;
                        break;
                    case "text":
                        item.Text = ReadNullableString(ref reader, name);
                        item.TextSpecified = true;
                        break;
                    default:
                        throw new JsonException($"Unknown node instruction field '{name}'.");
                }
            }

            if (!sawNodeKey)
            {
                throw new JsonException("Node instruction entries require nodeKey.");
            }

            items.Add(item);
        }

        throw new JsonException("Unexpected end of JSON.");
    }
}

internal sealed class UpdatePersonalizationChannelRequestConverter : JsonConverter<UpdatePersonalizationChannelRequest>
{
    public override UpdatePersonalizationChannelRequest Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A channel entry must be an object.");
        }

        var item = new UpdatePersonalizationChannelRequest();
        while (true)
        {
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON.");
            }

            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return item;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("A property name is required.");
            }

            var name = reader.GetString() ?? string.Empty;
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON.");
            }

            switch (name.ToLowerInvariant())
            {
                case "channelkey":
                    item.ChannelKey = PersonalizationJsonReader.ReadString(ref reader, name);
                    item.Present.Add(nameof(UpdatePersonalizationChannelRequest.ChannelKey));
                    break;
                case "responsepolicy":
                    item.ResponsePolicy = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    item.Present.Add(nameof(UpdatePersonalizationChannelRequest.ResponsePolicy));
                    break;
                case "tonekey":
                    item.ToneKey = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    item.Present.Add(nameof(UpdatePersonalizationChannelRequest.ToneKey));
                    break;
                case "allowedcapabilities":
                    item.AllowedCapabilities = PersonalizationJsonReader.ReadStringListOrNull(ref reader, name);
                    item.Present.Add(nameof(UpdatePersonalizationChannelRequest.AllowedCapabilities));
                    break;
                default:
                    throw new JsonException($"Unknown channel field '{name}'.");
            }
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        UpdatePersonalizationChannelRequest value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        WriteStringIfPresent(
            writer,
            value,
            nameof(value.ChannelKey),
            "channelKey",
            value.ChannelKey);
        WriteStringIfPresent(
            writer,
            value,
            nameof(value.ResponsePolicy),
            "responsePolicy",
            value.ResponsePolicy);
        WriteStringIfPresent(
            writer,
            value,
            nameof(value.ToneKey),
            "toneKey",
            value.ToneKey);
        if (value.Present.Contains(nameof(value.AllowedCapabilities)) ||
            value.AllowedCapabilities is not null)
        {
            writer.WritePropertyName("allowedCapabilities");
            if (value.AllowedCapabilities is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteStartArray();
                foreach (var capability in value.AllowedCapabilities)
                {
                    writer.WriteStringValue(capability);
                }

                writer.WriteEndArray();
            }
        }

        writer.WriteEndObject();
    }

    private static void WriteStringIfPresent(
        Utf8JsonWriter writer,
        UpdatePersonalizationChannelRequest value,
        string property,
        string jsonName,
        string? text)
    {
        if (!value.Present.Contains(property) && text is null)
        {
            return;
        }

        writer.WriteString(jsonName, text);
    }
}

internal sealed class UpdatePersonalizationRequestConverter : JsonConverter<UpdatePersonalizationRequest>
{
    public override UpdatePersonalizationRequest Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A personalization patch must be an object.");
        }

        var request = new UpdatePersonalizationRequest();
        while (true)
        {
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON.");
            }

            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return request;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("A property name is required.");
            }

            var name = reader.GetString() ?? string.Empty;
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON.");
            }

            switch (name.ToLowerInvariant())
            {
                case "responseinstruction":
                    request.ResponseInstruction =
                        PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.ResponseInstruction));
                    break;
                case "tonekey":
                    request.ToneKey = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.ToneKey));
                    break;
                case "tonetext":
                    request.ToneText = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.ToneText));
                    break;
                case "warmth":
                    request.Warmth = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.Warmth));
                    break;
                case "enthusiasm":
                    request.Enthusiasm = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.Enthusiasm));
                    break;
                case "headersandlists":
                    request.HeadersAndLists =
                        PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.HeadersAndLists));
                    break;
                case "emoji":
                    request.Emoji = PersonalizationJsonReader.ReadNullableString(ref reader, name);
                    request.Present.Add(nameof(UpdatePersonalizationRequest.Emoji));
                    break;
                case "channels":
                    request.Channels = ReadChannels(ref reader, options);
                    break;
                case "nodeinstructions":
                    request.NodeInstructions = PersonalizationJsonReader.ReadNodeInstructions(
                        ref reader,
                        name);
                    break;
                default:
                    throw new JsonException($"Unknown personalization field '{name}'.");
            }
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        UpdatePersonalizationRequest value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        WriteStringIfPresent(
            writer,
            value,
            nameof(value.ResponseInstruction),
            "responseInstruction",
            value.ResponseInstruction);
        WriteStringIfPresent(writer, value, nameof(value.ToneKey), "toneKey", value.ToneKey);
        WriteStringIfPresent(writer, value, nameof(value.ToneText), "toneText", value.ToneText);
        WriteStringIfPresent(writer, value, nameof(value.Warmth), "warmth", value.Warmth);
        WriteStringIfPresent(
            writer,
            value,
            nameof(value.Enthusiasm),
            "enthusiasm",
            value.Enthusiasm);
        WriteStringIfPresent(
            writer,
            value,
            nameof(value.HeadersAndLists),
            "headersAndLists",
            value.HeadersAndLists);
        WriteStringIfPresent(writer, value, nameof(value.Emoji), "emoji", value.Emoji);

        if (value.Channels is not null)
        {
            writer.WritePropertyName("channels");
            writer.WriteStartArray();
            foreach (var channel in value.Channels)
            {
                JsonSerializer.Serialize(writer, channel, options);
            }

            writer.WriteEndArray();
        }

        if (value.NodeInstructions is not null)
        {
            writer.WritePropertyName("nodeInstructions");
            writer.WriteStartArray();
            foreach (var instruction in value.NodeInstructions)
            {
                writer.WriteStartObject();
                if (instruction.NodeKey is not null)
                {
                    writer.WriteString("nodeKey", instruction.NodeKey);
                }

                if (instruction.TextSpecified || instruction.Text is not null)
                {
                    writer.WriteString("text", instruction.Text);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteStringIfPresent(
        Utf8JsonWriter writer,
        UpdatePersonalizationRequest value,
        string property,
        string jsonName,
        string? text)
    {
        if (!value.Present.Contains(property) && text is null)
        {
            return;
        }

        writer.WriteString(jsonName, text);
    }

    private static List<UpdatePersonalizationChannelRequest>? ReadChannels(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Field 'channels' must be an array of objects or null.");
        }

        var channels = new List<UpdatePersonalizationChannelRequest>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return channels;
            }

            var channel = JsonSerializer.Deserialize<UpdatePersonalizationChannelRequest>(ref reader, options)
                ?? throw new JsonException("Each 'channels' entry must be an object.");
            channels.Add(channel);
        }

        throw new JsonException("Unexpected end of JSON in 'channels'.");
    }
}
