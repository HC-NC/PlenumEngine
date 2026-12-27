using System;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

/// <summary>
/// Serializes transforms as { "translation": [x,y,z], "rotation": [x,y,z,w], "scale": s }.
/// Missing fields fall back to the identity transform so hand-edited manifests stay readable.
/// </summary>
public sealed class TransformJsonConverter : JsonConverter<Transform>
{
    public override Transform Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Transform must be an object.");
        }

        Transform result = Transform.Identity;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return result;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Unexpected token while reading transform.");
            }

            string name = reader.GetString() ?? "";
            reader.Read();

            if (string.Equals(name, "translation", StringComparison.OrdinalIgnoreCase))
            {
                result = result with { Translation = ReadVector3(ref reader) };
            }
            else if (string.Equals(name, "rotation", StringComparison.OrdinalIgnoreCase))
            {
                result = result with { Rotation = ReadQuaternion(ref reader) };
            }
            else if (string.Equals(name, "scale", StringComparison.OrdinalIgnoreCase))
            {
                if (reader.TokenType != JsonTokenType.Number)
                {
                    throw new JsonException("Transform scale must be a number.");
                }

                float scale = reader.GetSingle();
                if (!float.IsFinite(scale) || scale <= 0f)
                {
                    throw new JsonException("Transform scale must be finite and positive.");
                }

                result = result with { Scale = scale };
            }
            else
            {
                reader.Skip();
            }
        }

        throw new JsonException("Unexpected end of transform object.");
    }

    public override void Write(Utf8JsonWriter writer, Transform value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("translation");
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Translation.X);
        writer.WriteNumberValue(value.Translation.Y);
        writer.WriteNumberValue(value.Translation.Z);
        writer.WriteEndArray();
        writer.WritePropertyName("rotation");
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Rotation.X);
        writer.WriteNumberValue(value.Rotation.Y);
        writer.WriteNumberValue(value.Rotation.Z);
        writer.WriteNumberValue(value.Rotation.W);
        writer.WriteEndArray();
        writer.WriteNumber("scale", value.Scale);
        writer.WriteEndObject();
    }

    private static Vector3 ReadVector3(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected an array of three numbers.");
        }

        float x = ReadNumber(ref reader);
        float y = ReadNumber(ref reader);
        float z = ReadNumber(ref reader);
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("Expected exactly three numbers.");
        }

        return new Vector3(x, y, z);
    }

    private static Quaternion ReadQuaternion(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected an array of four numbers.");
        }

        float x = ReadNumber(ref reader);
        float y = ReadNumber(ref reader);
        float z = ReadNumber(ref reader);
        float w = ReadNumber(ref reader);
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("Expected exactly four numbers.");
        }

        var q = new Quaternion(x, y, z, w);
        float lengthSquared = q.LengthSquared();
        if (!float.IsFinite(lengthSquared) || lengthSquared < 1e-12f)
        {
            throw new JsonException("Rotation quaternion must be non-zero.");
        }

        return Quaternion.Normalize(q);
    }

    private static float ReadNumber(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.Number)
        {
            throw new JsonException("Expected a number.");
        }

        float value = reader.GetSingle();
        if (!float.IsFinite(value))
        {
            throw new JsonException("Expected a finite number.");
        }

        return value;
    }
}
