using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plenum.Core.Vessel;

public sealed class VesselTypeJsonConverter : JsonConverter<VesselType>
{
    public override VesselType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Vessel type must be a string.");
        }

        string? value = reader.GetString();
        if (!TryParse(value, out VesselType type))
        {
            throw new JsonException($"Unknown vessel type '{value}'. Expected 'sphere' or 'domeWithBase'.");
        }

        return type;
    }

    public override void Write(Utf8JsonWriter writer, VesselType value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(ToJsonValue(value));
    }

    public static bool TryParse(string? value, out VesselType type)
    {
        if (string.Equals(value, "sphere", StringComparison.OrdinalIgnoreCase))
        {
            type = VesselType.Sphere;
            return true;
        }

        if (string.Equals(value, "domeWithBase", StringComparison.OrdinalIgnoreCase))
        {
            type = VesselType.DomeWithBase;
            return true;
        }

        type = default;
        return false;
    }

    public static string ToJsonValue(VesselType type) => type switch
    {
        VesselType.Sphere => "sphere",
        VesselType.DomeWithBase => "domeWithBase",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown vessel type."),
    };
}
