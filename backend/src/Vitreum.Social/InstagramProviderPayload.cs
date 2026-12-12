using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitreum.Social;

/// <summary>
/// Marker for the complete typed projection of a Zernio Instagram-relevant response node.
/// Concrete contracts are generated from the reviewed live Zernio v2 OpenAPI.
/// </summary>
public interface IInstagramProviderPayload;

/// <summary>
/// Base for generated provider objects. Documented properties are strongly typed on derived
/// contracts; fields added by Zernio before Vitreum regenerates the contract are retained here.
/// </summary>
public abstract class InstagramProviderObject : IInstagramProviderPayload
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; init; }
}

public interface IInstagramProviderOpenValue<TSelf>
    where TSelf : struct, IInstagramProviderOpenValue<TSelf>
{
    string Value { get; }

    static abstract TSelf From(string value);
}

public sealed class InstagramProviderOpenEnumConverter<TSelf> : JsonConverter<TSelf>
    where TSelf : struct, IInstagramProviderOpenValue<TSelf>
{
    public override TSelf Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected string for {typeof(TSelf).Name}.");
        }

        return TSelf.From(reader.GetString() ?? string.Empty);
    }

    public override void Write(Utf8JsonWriter writer, TSelf value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value);
}

/// <summary>
/// One complete provider result. Payload is the generated operation-specific typed contract.
/// Unknown fields added after the pinned schema remain on generated objects via JsonExtensionData;
/// the normal consumer contract never carries a duplicate full raw response.
/// </summary>
public sealed record InstagramProviderResult(
    string OperationId,
    IInstagramProviderPayload Payload,
    string? Id = null,
    string? CorrelationId = null)
{
    public T RequirePayload<T>() where T : class, IInstagramProviderPayload =>
        Payload as T
        ?? throw new InvalidOperationException(
            $"Operation {OperationId} returned {Payload.GetType().Name}, not {typeof(T).Name}.");
}
