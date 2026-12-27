using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

/// <summary>
/// Reads and writes { "type": "...", "parameters": { ... } }. Unknown behavior type strings are
/// preserved in <see cref="NodeBehavior.RawType"/> rather than rejected.
/// </summary>
public sealed class NodeBehaviorJsonConverter : JsonConverter<NodeBehavior>
{
    public override NodeBehavior Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return NodeBehavior.Static;
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Node behavior must be an object.");
        }

        string? rawType = null;
        JsonObject? parameters = null;
        Dictionary<string, JsonElement>? extras = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                NodeBehaviorType type = NodeBehaviorType.Static;
                string? preservedType = null;
                if (!string.IsNullOrWhiteSpace(rawType) && !NodeBehaviorTypes.TryParse(rawType, out type))
                {
                    type = NodeBehaviorType.Unknown;
                    preservedType = rawType;
                }

                return new NodeBehavior
                {
                    Type = type,
                    RawType = preservedType,
                    Parameters = parameters,
                    Extras = extras,
                };
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Unexpected token while reading node behavior.");
            }

            string name = reader.GetString() ?? "";
            reader.Read();

            if (string.Equals(name, "type", StringComparison.OrdinalIgnoreCase))
            {
                if (reader.TokenType != JsonTokenType.String)
                {
                    throw new JsonException("Node behavior type must be a string.");
                }

                rawType = reader.GetString();
            }
            else if (string.Equals(name, "parameters", StringComparison.OrdinalIgnoreCase))
            {
                if (reader.TokenType == JsonTokenType.Null)
                {
                    parameters = null;
                }
                else
                {
                    JsonNode? node = JsonNode.Parse(ref reader);
                    parameters = node as JsonObject ?? throw new JsonException("Node behavior parameters must be an object.");
                }
            }
            else
            {
                using JsonDocument document = JsonDocument.ParseValue(ref reader);
                extras ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                extras[name] = document.RootElement.Clone();
            }
        }

        throw new JsonException("Unexpected end of node behavior object.");
    }

    public override void Write(Utf8JsonWriter writer, NodeBehavior value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        string typeName = value.Type switch
        {
            NodeBehaviorType.Static => "static",
            NodeBehaviorType.SpringSway => "springSway",
            NodeBehaviorType.RigidBody => "rigidBody",
            NodeBehaviorType.EmissivePulse => "emissivePulse",
            NodeBehaviorType.Unknown => string.IsNullOrWhiteSpace(value.RawType) ? "unknown" : value.RawType,
            _ => string.IsNullOrWhiteSpace(value.RawType) ? "unknown" : value.RawType,
        };

        writer.WriteString("type", typeName);

        if (value.Parameters is not null)
        {
            writer.WritePropertyName("parameters");
            value.Parameters.WriteTo(writer, options);
        }

        if (value.Extras is not null)
        {
            foreach (KeyValuePair<string, JsonElement> pair in value.Extras)
            {
                if (string.Equals(pair.Key, "type", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(pair.Key, "parameters", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                writer.WritePropertyName(pair.Key);
                pair.Value.WriteTo(writer);
            }
        }

        writer.WriteEndObject();
    }
}
