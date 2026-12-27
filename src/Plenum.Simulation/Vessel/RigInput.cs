using System.Numerics;

namespace Plenum.Simulation.Vessel;

/// <summary>Pointer interaction sampled for the current frame.</summary>
/// <param name="Dragging">True while the primary mouse button holds the vessel.</param>
/// <param name="DragDeltaWorld">World-space pointer displacement this frame at the grab depth.</param>
/// <param name="GrabLeverLocal">Grab point relative to the vessel centre, in the vessel-local rest frame.</param>
public readonly record struct RigInput(bool Dragging, Vector3 DragDeltaWorld, Vector3 GrabLeverLocal)
{
    public static RigInput Idle => new(false, Vector3.Zero, Vector3.Zero);
}
