using System;
using Plenum.Core.Vessel;

namespace Plenum.Render.Meshes;

/// <summary>Builds the procedural glass shell and base plate for a vessel specification.</summary>
public static class VesselMeshFactory
{
    public static MeshData CreateGlass(VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();

        if (vessel.Type == VesselType.Sphere)
        {
            return ProcSphere.CreateFull(vessel.Radius);
        }

        // The dome glass is the sphere clipped at the floor plane; the base plate seals the opening.
        return ProcSphere.CreateFromMinY(vessel.Radius, vessel.FloorY);
    }

    public static MeshData CreateBase(VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();

        if (vessel.Type != VesselType.DomeWithBase)
        {
            throw new InvalidOperationException("Only the DomeWithBase vessel has a base plate.");
        }

        return ProcLathe.CreateBase(vessel);
    }
}
