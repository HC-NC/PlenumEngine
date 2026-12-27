using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

/// <summary>Optional simulation overrides stored in a manifest. Null fields keep the preset/default value.</summary>
public sealed record SceneSimulation
{
    public string? Preset { get; init; }

    public int? ParticleCount { get; init; }

    public float? Gravity { get; init; }

    public float? CurlSpeed { get; init; }

    public float? SwirlGain { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extras { get; init; }
}
