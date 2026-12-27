using System;
using System.Collections.Generic;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Solver;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Backends;

/// <summary>Headless SIMD CPU backend wrapping <see cref="ParticleSolver"/>.</summary>
public sealed class CpuParticleBackend : IParticleBackend
{
    private readonly IReadOnlyList<IForceField>? _extraFields;
    private ParticleSolver? _solver;
    private MeshCollisionScene? _meshScene;

    public CpuParticleBackend(IReadOnlyList<IForceField>? extraFields = null)
    {
        _extraFields = extraFields;
    }

    public SimulationBackendStatus Status => SimulationBackendStatus.Cpu;

    public string? UnavailableReason => null;

    public void Load(ParticleField field, SimulationConfig config, VesselSpec vessel, CurlNoiseField noise)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(noise);
        _solver = new ParticleSolver(config, vessel, noise, _meshScene, _extraFields);
    }

    public void SetCollisionScene(MeshCollisionScene? scene)
    {
        _meshScene = scene;
        _solver?.SetCollisionScene(scene);
    }

    public void Step(
        ParticleField field,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity,
        Vector3 fluidLinearVelocity,
        Vector3 fluidAngularVelocity,
        float h)
    {
        ArgumentNullException.ThrowIfNull(field);
        _solver?.Step(
            field,
            pose,
            vesselVelocity,
            angularVelocity,
            fluidLinearVelocity,
            fluidAngularVelocity,
            h);
    }

    public void SyncToField(ParticleField field)
    {
        // The CPU solver mutates the field in place.
    }

    public void Dispose()
    {
        _solver = null;
    }
}
