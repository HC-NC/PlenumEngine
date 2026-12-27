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

    /// <summary>Preset/package simulation config before app-level tuning overrides.</summary>
    public SimulationConfig BaseConfig { get; }

    public RenderScene? RenderScene { get; }

    public SceneManifest? Manifest { get; }

    public ScenePackage? Package { get; }

    public bool IsRawImport { get; }

    public string? RawModelPath { get; }

    public string? RawFileName { get; }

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
            config,
            null,
            null,
            null,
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
