using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation.Backends;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Vessel;
using Xunit;

namespace Plenum.Tests;

public sealed class BackendTests
{
    [Fact]
    public void CpuBackend_StepsParticleInPlace()
    {
        var vessel = new VesselSpec { Type = VesselType.Sphere, Radius = 1f };
        var config = new SimulationConfig
        {
            ParticleCount = 64,
            Gravity = 0f,
            CurlSpeed = 0f,
            ParticleDragRate = 1f,
            FixedTimeStep = 1f / 120f,
        };
        var field = new ParticleField(64);
        for (int i = 0; i < field.Count; i++)
        {
            field.X[i] = 0f;
            field.Y[i] = 0f;
            field.Z[i] = 0f;
            field.Vx[i] = 1f;
            field.Vy[i] = 0f;
            field.Vz[i] = 0f;
        }

        var noise = new CurlNoiseField(config, vessel);
        noise.Rebuild(0f);
        using var backend = new CpuParticleBackend();
        backend.Load(field, config, vessel, noise);
        backend.Step(field, VesselPose.Rest, Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero, 1f / 120f);
        backend.SyncToField(field);

        Assert.Equal(SimulationBackendStatus.Cpu, backend.Status);
        Assert.Null(backend.UnavailableReason);
        Assert.True(field.X[0] > 0f, "CPU backend should advance the particle along its velocity.");
    }

    [Fact]
    public void Selector_AutoFallsBackSilentlyWhenGpuUnsupported()
    {
        SimulationBackendChoice choice = SimulationBackendSelector.Select(
            SimulationBackendKind.Auto,
            gpuSupported: false,
            "OpenGL 3.3 context");

        Assert.Equal(SimulationBackendStatus.Cpu, choice.Status);
        Assert.Null(choice.FallbackReason);
    }

    [Fact]
    public void Selector_GpuRequestReportsFallbackReason()
    {
        SimulationBackendChoice choice = SimulationBackendSelector.Select(
            SimulationBackendKind.Gpu,
            gpuSupported: false,
            "OpenGL 3.3 context");

        Assert.Equal(SimulationBackendStatus.Cpu, choice.Status);
        Assert.NotNull(choice.FallbackReason);
        Assert.Contains("OpenGL 3.3 context", choice.FallbackReason);
    }

    [Fact]
    public void Selector_AutoPrefersGpuWhenSupported()
    {
        SimulationBackendChoice choice = SimulationBackendSelector.Select(SimulationBackendKind.Auto, gpuSupported: true);

        Assert.Equal(SimulationBackendStatus.Gpu, choice.Status);
        Assert.Null(choice.FallbackReason);
    }

    [Fact]
    public void Config_DefaultLimitClampsToCpuCap()
    {
        SimulationConfig config = new SimulationConfig { ParticleCount = 200_000 }.Clamp();

        Assert.Equal(SimulationConfig.MaxParticleCount, config.ParticleCountLimit);
        Assert.Equal(SimulationConfig.MaxParticleCount, config.ParticleCount);
        config.Validate();
    }

    [Fact]
    public void Config_GpuLimitAllowsHigherCountAndRejectsOverLimit()
    {
        SimulationConfig config = new SimulationConfig
        {
            ParticleCount = 200_000,
            ParticleCountLimit = SimulationConfig.MaxGpuParticleCount,
        }.Clamp();

        Assert.Equal(200_000, config.ParticleCount);
        Assert.Equal(SimulationConfig.MaxGpuParticleCount, config.ParticleCountLimit);
        config.Validate();

        var tooMany = new SimulationConfig
        {
            ParticleCount = SimulationConfig.MaxGpuParticleCount + 1,
            ParticleCountLimit = SimulationConfig.MaxGpuParticleCount,
        };
        Assert.Throws<SimulationConfigException>(() => tooMany.Validate());
    }
}
