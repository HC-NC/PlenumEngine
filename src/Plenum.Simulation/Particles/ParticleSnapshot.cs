using Plenum.Core.Vessel;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Particles;

/// <summary>
/// Read-only view of simulation state handed to the renderer without copying particles. When a GPU
/// backend is active, <see cref="GpuVertexBufferId"/> identifies the authoritative vertex buffer.
/// </summary>
public readonly record struct ParticleSnapshot(
    ParticleField Field,
    VesselPose Pose,
    VesselSpec Vessel,
    uint GpuVertexBufferId = 0,
    int GpuVertexCount = 0);
