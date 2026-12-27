using Plenum.Core.Vessel;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Particles;

/// <summary>Read-only view of simulation state handed to the renderer without copying particles.</summary>
public readonly record struct ParticleSnapshot(ParticleField Field, VesselPose Pose, VesselSpec Vessel);
