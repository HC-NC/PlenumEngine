using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Plenum.App.Workflow;
using Plenum.Core.Archive;
using Plenum.Core.Scene;
using Plenum.Simulation.Config;

namespace Plenum.App.Export;

/// <summary>Writes a raw import session out as a self-contained .plenum package.</summary>
public static class PackageExporter
{
    public const string PackageExtension = ".plenum";

    public static string ExportRawImport(
        SceneSession session,
        SimulationPreset preset,
        int particleCount,
        float swirlGain)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preset);

        if (!session.IsRawImport)
        {
            throw new InvalidOperationException("Only raw model imports can be exported.");
        }

        string? modelPath = session.RawModelPath;
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            throw new InvalidOperationException("The raw import does not have a source model path.");
        }

        string fullModelPath = Path.GetFullPath(modelPath);
        if (!File.Exists(fullModelPath))
        {
            throw new FileNotFoundException("The source model file is no longer available.", fullModelPath);
        }

        SceneManifest sourceManifest = session.Manifest
            ?? throw new InvalidOperationException("The raw import does not have a manifest.");

        string directory = Path.GetDirectoryName(fullModelPath)
            ?? throw new InvalidOperationException("The source model directory could not be resolved.");
        string baseName = BuildBaseName(session.RawFileName ?? Path.GetFileName(fullModelPath));
        string outputPath = FindAvailablePath(directory, baseName);

        SceneManifest manifest = sourceManifest with
        {
            Simulation = new SceneSimulation
            {
                Preset = preset.Name,
                ParticleCount = particleCount,
                SwirlGain = swirlGain,
            },
        };

        var assets = new List<PackageAsset>();
        var seenSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (SceneNode node in manifest.Nodes)
        {
            if (node.Source is not null && seenSources.Add(node.Source))
            {
                assets.Add(new PackageAsset(node.Source, fullModelPath));
            }
        }

        SceneArchive.CreateAsync(outputPath, manifest, assets).GetAwaiter().GetResult();
        return outputPath;
    }

    public static string FindAvailablePath(string directory, string baseName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseName);

        string first = Path.Combine(directory, baseName + PackageExtension);
        if (!PathExists(first))
        {
            return first;
        }

        for (int index = 1; index < 10_000; index++)
        {
            string candidate = Path.Combine(directory, $"{baseName}_{index}{PackageExtension}");
            if (!PathExists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"Could not find an available export file name for '{baseName}'.");
    }

    private static bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

    private static string BuildBaseName(string rawFileName)
    {
        string stem = Path.GetFileNameWithoutExtension(rawFileName);
        var builder = new StringBuilder(stem.Length);
        foreach (char c in stem)
        {
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
            {
                builder.Append(c);
            }
            else if (c == ' ' || c == '.')
            {
                builder.Append('_');
            }
        }

        string result = builder.ToString().Trim('_', '-');
        if (result.Length == 0)
        {
            result = "scene";
        }

        if (result.Length > 64)
        {
            result = result[..64].TrimEnd('_', '-');
        }

        return result;
    }
}
