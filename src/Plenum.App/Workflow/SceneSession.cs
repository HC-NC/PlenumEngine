using System;
using Plenum.Core.Archive;
using Plenum.Core.Scene;
using Plenum.Core.Vessel;
using Plenum.Render.Scene;
using Plenum.Simulation.Config;

namespace Plenum.App.Workflow;

/// <summary>
/// Active scene: vessel specification, base simulation config, manifest/package, and renderable
/// interior models. Disposing releases imported GPU resources and package temp files.
/// </summary>
public sealed class SceneSession : IDisposable
{
    private bool _disposed;

    private SceneSession(
        string displayName,
        VesselSpec vessel,
        SimulationPreset preset,
        SimulationConfig baseConfig,
        RenderScene? renderScene,
        SceneManifest? manifest,
        ScenePackage? package,
        bool isRawImport,
        string? rawModelPath,
        string? rawFileName)
    {
        DisplayName = displayName;
        Vessel = vessel;
        Preset = preset;
        BaseConfig = baseConfig;
        RenderScene = renderScene;
        Manifest = manifest;
        Package = package;
        IsRawImport = isRawImport;
        RawModelPath = rawModelPath;
        RawFileName = rawFileName;
    }

    public string DisplayName { get; }

    public VesselSpec Vessel { get; }

    public SimulationPreset Preset { get; }

    /// <summary>Preset/package simulation config before app-level tuning overrides.</summary>
    public SimulationConfig BaseConfig { get; }

    public RenderScene? RenderScene { get; }

    public SceneManifest? Manifest { get; }

    public ScenePackage? Package { get; }

    public bool IsRawImport { get; }

    public string? RawModelPath { get; }

    public string? RawFileName { get; }

    /// <summary>True when the raw source model lives under the git-ignored local_assets directory.</summary>
    public bool IsLocalAssetSource
    {
        get
        {
            if (string.IsNullOrWhiteSpace(RawModelPath))
            {
                return false;
            }

            string normalized = RawModelPath.Replace('\\', '/');
            return normalized.StartsWith("local_assets/", StringComparison.OrdinalIgnoreCase) ||
                   normalized.Contains("/local_assets/", StringComparison.OrdinalIgnoreCase);
        }
    }

    public bool HasUnknownBehaviors
    {
        get
        {
            if (RenderScene is not null && RenderScene.HasUnknownBehaviors)
            {
                return true;
            }

            if (Manifest is not null)
            {
                foreach (SceneNode node in Manifest.Nodes)
                {
                    if (node.Behavior is not null && node.Behavior.Type == NodeBehaviorType.Unknown)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    public static SceneSession CreateDefault(VesselSpec vessel, SimulationPreset preset, int particleCount)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(preset);

        SimulationConfig config = preset.Config with { ParticleCount = particleCount };
        return new SceneSession(
            "Plenum",
            vessel,
            preset,
            config,
            null,
            null,
            null,
            false,
            null,
            null);
    }

    public static SceneSession CreateRaw(
        string displayName,
        VesselSpec vessel,
        SimulationPreset preset,
        SimulationConfig baseConfig,
        RenderScene renderScene,
        SceneManifest manifest,
        string modelPath,
        string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(preset);
        ArgumentNullException.ThrowIfNull(baseConfig);
        ArgumentNullException.ThrowIfNull(renderScene);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        return new SceneSession(
            displayName,
            vessel,
            preset,
            baseConfig,
            renderScene,
            manifest,
            null,
            true,
            modelPath,
            fileName);
    }

    public static SceneSession CreatePackage(
        string displayName,
        VesselSpec vessel,
        SimulationPreset preset,
        SimulationConfig baseConfig,
        RenderScene renderScene,
        SceneManifest manifest,
        ScenePackage package)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(preset);
        ArgumentNullException.ThrowIfNull(baseConfig);
        ArgumentNullException.ThrowIfNull(renderScene);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(package);

        return new SceneSession(
            displayName,
            vessel,
            preset,
            baseConfig,
            renderScene,
            manifest,
            package,
            false,
            null,
            null);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        RenderScene?.Dispose();
        Package?.Dispose();
    }
}
