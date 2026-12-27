using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

/// <summary>
/// Forward-compatible behavior descriptor. Unknown behavior types are retained verbatim so an
/// opened manifest can be saved again without losing data written by newer versions.
/// </summary>
[JsonConverter(typeof(NodeBehaviorJsonConverter))]
public sealed record NodeBehavior
{
    public static NodeBehavior Static { get; } = new();

    public NodeBehaviorType Type { get; init; } = NodeBehaviorType.Static;

    /// <summary>Original type string when <see cref="Type"/> is <see cref="NodeBehaviorType.Unknown"/>.</summary>
    public string? RawType { get; init; }

    /// <summary>Raw parameter object, preserved even when Milestone 1 does not interpret it.</summary>
    [JsonIgnore]
    public JsonObject? Parameters { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extras { get; init; }
}
