using System;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Solver;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Backends;

/// <summary>
/// Contract between <see cref="ParticleSimulation"/> and the code that executes fixed particle
/// substeps. The CPU implementation lives in this headless assembly; a GPU implementation lives in
/// the renderer and implements the same interface.
/// </summary>
public interface IParticleBackend : IDisposable
{
    SimulationBackendStatus Status { get; }

    /// <summary>Why a preferred backend could not be used, when applicable.</summary>
    string? UnavailableReason { get; }

    /// <summary>Prepares backend-owned state for a fresh particle field and configuration.</summary>
    void Load(ParticleField field, SimulationConfig config, VesselSpec vessel, CurlNoiseField noise);

    void SetCollisionScene(MeshCollisionScene? scene);

    void Step(
        ParticleField field,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity,
        Vector3 fluidLinearVelocity,
        Vector3 fluidAngularVelocity,
        float h);

    /// <summary>Copies authoritative backend state back into the CPU field before backend switches or exports.</summary>
    void SyncToField(ParticleField field);
}
