using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

public sealed record SceneNode
{
    public required string Id { get; init; }

    public string? ParentId { get; init; }

    public string Name { get; init; } = "";

    /// <summary>Archive-relative asset path (forward slashes), or null for procedural geometry.</summary>
    public string? Source { get; init; }

    public ModelFormat Format { get; init; }

    /// <summary>Reserved for selecting a single node inside a multi-node glTF file.</summary>
    public int? SourceNodeIndex { get; init; }

    public Transform Transform { get; init; } = Transform.Identity;

    public NodeBehavior Behavior { get; init; } = NodeBehavior.Static;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extras { get; init; }
}
