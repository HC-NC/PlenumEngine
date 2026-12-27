using System;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation;
using Plenum.Simulation.Config;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Vessel;
using Xunit;

namespace Plenum.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void Smoke_SettleOnModel()
    {
        var vessel = new VesselSpec { Type = VesselType.DomeWithBase, Radius = 1f };
        var config = new SimulationConfig
        {
            ParticleCount = 400,
            Seed = 7,
            Gravity = 0.6f,
            CurlSpeed = 0f,
            FixedTimeStep = 1f / 120f,
            MaxSubsteps = 4,
            ModelRestitution = 0.1f,
            ModelFriction = 0.4f,
        };

        var simulation = new ParticleSimulation(vessel, config, testSizedField: true);
        const float surfaceY = 0.05f;
        simulation.SetCollisionScene([TestGeometry.Quad(surfaceY, 0.3f)]);

        ParticleField field = simulation.Field;
        var rng = new Random(99);
        for (int i = 0; i < field.Count; i++)
        {
            field.X[i] = ((float)rng.NextDouble() * 2f - 1f) * 0.15f;
            field.Y[i] = 0.12f + (float)rng.NextDouble() * 0.15f;
            field.Z[i] = ((float)rng.NextDouble() * 2f - 1f) * 0.15f;
            field.Vx[i] = 0f;
            field.Vy[i] = 0f;
            field.Vz[i] = 0f;
        }

        for (int frame = 0; frame < 180; frame++)
        {
            simulation.Advance(RigInput.Idle, 1f / 60f);
        }

        int settled = 0;
        for (int i = 0; i < field.Count; i++)
        {
            Assert.True(field.Y[i] >= surfaceY - 0.002f, $"Particle {i} penetrated the model at y={field.Y[i]}.");
            if (field.Y[i] <= surfaceY + config.ParticleRadius + 0.01f)
            {
                settled++;
            }
        }

        Assert.True(settled >= field.Count * 0.95, $"Expected particles to settle on the model, only {settled}/{field.Count} did.");
    }

    [Fact]
    public void Smoke_ShakeDisplacesFluid()
    {
        var vessel = new VesselSpec { Type = VesselType.Sphere, Radius = 1f };
        var config = new SimulationConfig
        {
            ParticleCount = 300,
            Seed = 11,
            Gravity = 0.35f,
            CurlSpeed = 0.05f,
            FixedTimeStep = 1f / 120f,
            MaxSubsteps = 4,
        };

        var simulation = new ParticleSimulation(vessel, config, testSizedField: true);
        ParticleField field = simulation.Field;
        float MeanX()
        {
            float sum = 0f;
            for (int i = 0; i < field.Count; i++)
            {
                sum += field.X[i];
            }

            return sum / field.Count;
        }

        float initial = MeanX();
        const float dt = 1f / 60f;
        var grab = new Vector3(0f, 0.35f, 0f);
        for (int frame = 0; frame < 30; frame++)
        {
            simulation.Advance(new RigInput(true, new Vector3(2.5f * dt, 0f, 0f), grab), dt);
        }

        float peak = MeanX();
        Assert.True(peak > initial + 0.02f, $"Lateral shake should displace particles, moved from {initial} to {peak}.");

        for (int frame = 0; frame < 180; frame++)
        {
            simulation.Advance(RigInput.Idle, dt);
        }

        float settled = MeanX();
        float displacement = MathF.Abs(peak - initial);
        Assert.True(
            MathF.Abs(settled - initial) < displacement * 0.6f,
            $"Particles should drift back after the shake: initial={initial}, peak={peak}, settled={settled}.");
    }

    [Fact]
    public void Smoke_PresetDescriptionsArePresent()
    {
        foreach (SimulationPreset preset in SimulationPresets.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(preset.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(preset.Description));
            Assert.True(SimulationPresets.TryGet(preset.Name, out SimulationPreset resolved));
            Assert.Same(preset, resolved);
        }
    }
}
