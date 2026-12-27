using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Plenum.Core.Scene;

public static class ManifestValidator
{
    public static void Validate(SceneManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        if (manifest.SchemaVersion < 1 || manifest.SchemaVersion > SceneManifest.CurrentSchemaVersion)
        {
            throw new JsonException(
                $"Unsupported manifest schemaVersion {manifest.SchemaVersion}. This build supports versions 1..{SceneManifest.CurrentSchemaVersion}.");
        }

        if (manifest.Name is null)
        {
            throw new JsonException("Manifest name must not be null.");
        }

        if (manifest.Vessel is null)
        {
            throw new JsonException("Manifest vessel must not be null.");
        }

        try
        {
            manifest.Vessel.Validate();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new JsonException($"Invalid vessel specification: {ex.Message}", ex);
        }

        if (manifest.Simulation is not null)
        {
            ValidateSimulation(manifest.Simulation);
        }

        if (manifest.Nodes is null)
        {
            throw new JsonException("Manifest nodes must not be null.");
        }

        var byId = new Dictionary<string, SceneNode>(StringComparer.Ordinal);
        foreach (SceneNode? node in manifest.Nodes)
        {
            if (node is null)
            {
                throw new JsonException("Manifest nodes must not contain null entries.");
            }

            if (string.IsNullOrWhiteSpace(node.Id))
            {
                throw new JsonException("Every scene node requires a non-empty id.");
            }

            if (!byId.TryAdd(node.Id, node))
            {
                throw new JsonException($"Duplicate scene node id '{node.Id}'.");
            }

            if (node.Name is null)
            {
                throw new JsonException($"Scene node '{node.Id}' has a null name.");
            }

            if (node.Behavior is null)
            {
                throw new JsonException($"Scene node '{node.Id}' has a null behavior.");
            }

            if (node.ParentId is not null && string.Equals(node.ParentId, node.Id, StringComparison.Ordinal))
            {
                throw new JsonException($"Scene node '{node.Id}' cannot be its own parent.");
            }

            if (node.Source is not null && !IsSafeSourcePath(node.Source))
            {
                throw new JsonException($"Scene node '{node.Id}' has an unsafe or invalid source path.");
            }

            if (node.Transform.Scale is <= 0f || !float.IsFinite(node.Transform.Scale))
            {
                throw new JsonException($"Scene node '{node.Id}' has a non-positive transform scale.");
            }
        }

        foreach (SceneNode node in byId.Values)
        {
            if (node.ParentId is not null && !byId.ContainsKey(node.ParentId))
            {
                throw new JsonException($"Scene node '{node.Id}' references missing parent '{node.ParentId}'.");
            }

            // Walking at most one full list length guarantees termination even if nothing else did.
            string? current = node.ParentId;
            int steps = 0;
            while (current is not null && steps < byId.Count)
            {
                if (string.Equals(current, node.Id, StringComparison.Ordinal))
                {
                    throw new JsonException($"Scene node '{node.Id}' is part of a parent cycle.");
                }

                current = byId[current].ParentId;
                steps++;
            }
        }
    }

    public static bool IsSafeSourcePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 240)
        {
            return false;
        }

        if (path[0] == '/' || path.Contains('\\') || path.Contains(':'))
        {
            return false;
        }

        string[] segments = path.Split('/');
        foreach (string segment in segments)
        {
            if (segment.Length == 0 || segment == "." || segment == "..")
            {
                return false;
            }

            foreach (char c in segment)
            {
                if (char.IsControl(c) || c == '"' || c == '<' || c == '>' || c == '|' || c == '?' || c == '*')
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void ValidateSimulation(SceneSimulation simulation)
    {
        if (simulation.ParticleCount is < 0)
        {
            throw new JsonException("Simulation particleCount must not be negative.");
        }

        ValidateFinite(simulation.Gravity, "gravity");
        ValidateFinite(simulation.CurlSpeed, "curlSpeed");
        ValidateFinite(simulation.SwirlGain, "swirlGain");
    }

    private static void ValidateFinite(float? value, string name)
    {
        if (value is { } v && !float.IsFinite(v))
        {
            throw new JsonException($"Simulation {name} must be finite.");
        }
    }
}
