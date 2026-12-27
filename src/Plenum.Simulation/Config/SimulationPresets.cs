using System;
using System.Collections.Generic;

namespace Plenum.Simulation.Config;

public static class SimulationPresets
{
    public static SimulationPreset Calm { get; } = new(
        "calm",
        "Calm",
        "Gentle drift, low gravity and turbulence",
        new SimulationConfig
        {
            Gravity = 0.25f,
            ParticleDragRate = 3.2f,
            CurlSpeed = 0.16f,
            CurlFrequency = 1.1f,
            CurlTimeScale = 0.10f,
            ParticleRadius = 0.0035f,
            Rig = new RigConfig
            {
                SwirlGain = 0.8f,
                FluidEddyDecay = 0.25f,
            },
        });

    public static SimulationPreset Snowfall { get; } = new(
        "snowfall",
        "Snowfall",
        "Balanced falling snow (default)",
        new SimulationConfig());

    public static SimulationPreset Blizzard { get; } = new(
        "blizzard",
        "Blizzard",
        "Fast, turbulent, bouncy snow",
        new SimulationConfig
        {
            Gravity = 0.55f,
            ParticleDragRate = 2.2f,
            CurlSpeed = 0.55f,
            CurlFrequency = 2.2f,
            CurlTimeScale = 0.25f,
            WallRestitution = 0.45f,
            MaxSpeed = 10f,
            Rig = new RigConfig
            {
                SwirlGain = 1.3f,
                FluidEddyDecay = 0.45f,
                FluidLinearLagTime = 0.07f,
            },
        });

    public static SimulationPreset Vortex { get; } = new(
        "vortex",
        "Vortex",
        "Strong swirl and fluid spin",
        new SimulationConfig
        {
            Gravity = 0.30f,
            ParticleDragRate = 2.4f,
            CurlSpeed = 0.35f,
            CurlFrequency = 1.8f,
            CurlTimeScale = 0.20f,
            Rig = new RigConfig
            {
                SwirlGain = 2.2f,
                FluidAngularCoupling = 3.5f,
                FluidEddyDecay = 0.18f,
                FluidInertiaRatio = 0.09f,
            },
        });

    public static IReadOnlyList<SimulationPreset> All { get; } = [Calm, Snowfall, Blizzard, Vortex];

    public static bool TryGet(string? name, out SimulationPreset preset)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            foreach (SimulationPreset candidate in All)
            {
                if (string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    preset = candidate;
                    return true;
                }
            }
        }

        preset = Snowfall;
        return false;
    }

    public static SimulationPreset GetOrDefault(string? name)
    {
        TryGet(name, out SimulationPreset preset);
        return preset;
    }
}
