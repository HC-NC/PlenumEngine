using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Plenum.Core.Vessel;

namespace Plenum.Core.Scene;

public sealed record SceneManifest
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public Guid Id { get; init; }

    public string Name { get; init; } = "";

    public DateTimeOffset CreatedUtc { get; init; }

    public VesselSpec Vessel { get; init; } = new();

    public SceneSimulation? Simulation { get; init; }

    public IReadOnlyList<SceneNode> Nodes { get; init; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extras { get; init; }
}
