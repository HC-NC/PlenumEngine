using System;
using Plenum.App.Input;
using Plenum.Core.Vessel;
using Plenum.Simulation.Backends;
using Plenum.Simulation.Config;

namespace Plenum.App;

/// <summary>Mutable user-facing application state (preset, particle count, tuning, pause).</summary>
public sealed class AppState
{
    public const int DefaultParticleCount = 30_000;

    private float _swirlGain = SimulationPresets.Snowfall.Config.Rig.SwirlGain;

    public bool Paused { get; set; }

    public VesselSpec Vessel { get; set; } = new();

    public SimulationPreset Preset { get; set; } = SimulationPresets.Snowfall;

    public int ParticleCount { get; set; } = DefaultParticleCount;

    /// <summary>Requested simulation backend (Auto / GPU / CPU).</summary>
    public SimulationBackendKind SimulationBackend { get; set; } = SimulationBackendKind.Auto;

    /// <summary>Backend actually running the simulation after capability checks.</summary>
    public SimulationBackendStatus ActiveBackend { get; set; } = SimulationBackendStatus.Cpu;

    /// <summary>Capability summary shown under the backend selector and in the HUD.</summary>
    public string BackendDetail { get; set; } = "";

    public float SwirlGain
    {
        get => _swirlGain;
        set => _swirlGain = Math.Clamp(float.IsFinite(value) ? value : 1f, 0f, 10f);
    }

    public ShakeSettings Shake { get; } = new();

    public bool ShowPerformanceHud { get; set; } = true;
}
