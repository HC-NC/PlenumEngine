using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Plenum.Core.Geometry;
using Plenum.Core.Scene;
using Plenum.Core.Vessel;

namespace Plenum.Core.Import;

/// <summary>Builds a single-node manifest for a raw model dropped by the user.</summary>
public static class RawImportPlanner
{
    public const string DefaultPreset = "snowfall";
    public const int DefaultParticleCount = 30_000;

    public static SceneManifest Plan(
        RawModelInfo info,
        VesselSpec vessel,
        Guid id,
        DateTimeOffset createdUtc,
        string? preset = null,
        int? particleCount = null)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(vessel);

        if (info.Format is not (ModelFormat.Glb or ModelFormat.Obj))
        {
            throw new ArgumentException("Raw import planning supports only glb and obj models.", nameof(info));
        }

        if (string.IsNullOrWhiteSpace(info.FileName))
        {
            throw new ArgumentException("Raw model file name must not be empty.", nameof(info));
        }

        vessel.Validate();
        ModelPlacement placement = ModelFitter.Fit(info.Bounds, vessel);

        string fileName = SanitizeFileName(Path.GetFileName(info.FileName), info.Format);
        string sceneName = DeriveSceneName(fileName);
        string source = "models/" + fileName;

        var node = new SceneNode
        {
            Id = "node-0",
            Name = sceneName,
            Source = source,
            Format = info.Format,
            Transform = Transform.Identity with
            {
                Translation = placement.Translation,
                Scale = placement.UniformScale,
            },
            Behavior = NodeBehavior.Static,
        };

        return new SceneManifest
        {
            SchemaVersion = SceneManifest.CurrentSchemaVersion,
            Id = id,
            Name = sceneName,
            CreatedUtc = createdUtc,
            Vessel = vessel,
            Simulation = new SceneSimulation
            {
                Preset = string.IsNullOrWhiteSpace(preset) ? DefaultPreset : preset,
                ParticleCount = particleCount ?? DefaultParticleCount,
            },
            Nodes = new List<SceneNode> { node },
        };
    }

    public static string SanitizeFileName(string fileName, ModelFormat format)
    {
        string extension = format switch
        {
            ModelFormat.Glb => ".glb",
            ModelFormat.Obj => ".obj",
            _ => ".bin",
        };

        string stem = Path.GetFileNameWithoutExtension(fileName);
        var builder = new StringBuilder(stem.Length);
        foreach (char c in stem)
        {
            if (char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_')
            {
                builder.Append(c);
            }
            else if (c == ' ' || c == '.')
            {
                builder.Append('_');
            }
        }

        string sanitized = builder.ToString().Trim('_', '-');
        if (sanitized.Length == 0)
        {
            sanitized = "model";
        }

        if (sanitized.Length > 64)
        {
            sanitized = sanitized[..64].TrimEnd('_', '-');
        }

        return sanitized + extension;
    }

    public static string DeriveSceneName(string fileName)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName);
        var builder = new StringBuilder(stem.Length);
        bool previousWasSpace = false;
        foreach (char c in stem)
        {
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
            {
                builder.Append(c);
                previousWasSpace = false;
            }
            else if (!previousWasSpace)
            {
                builder.Append(' ');
                previousWasSpace = true;
            }
        }

        string name = builder.ToString().Trim();
        if (name.Length > 48)
        {
            name = name[..48].TrimEnd();
        }

        return string.IsNullOrEmpty(name)
            ? "Imported scene"
            : name;
    }
}
