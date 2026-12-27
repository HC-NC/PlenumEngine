using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

[JsonConverter(typeof(ModelFormatJsonConverter))]
public enum ModelFormat
{
    Unknown,
    Glb,
    Obj,
}

public sealed class ModelFormatJsonConverter : JsonConverter<ModelFormat>
{
    public override ModelFormat Read(ref Utf8JsonReader reader, System.Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Model format must be a string.");
        }

        string? value = reader.GetString();
        if (string.Equals(value, "glb", System.StringComparison.OrdinalIgnoreCase))
        {
            return ModelFormat.Glb;
        }

        if (string.Equals(value, "obj", System.StringComparison.OrdinalIgnoreCase))
        {
            return ModelFormat.Obj;
        }

        return ModelFormat.Unknown;
    }

    public override void Write(Utf8JsonWriter writer, ModelFormat value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value switch
        {
            ModelFormat.Glb => "glb",
            ModelFormat.Obj => "obj",
            _ => "unknown",
        });
    }
}
