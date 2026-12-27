using System.Numerics;

namespace Plenum.Core.Vessel;

/// <summary>
/// The largest sphere that fits inside the usable interior volume of a vessel.
/// For a dome with a base this sits above the floor plane; for a sphere it is the vessel itself.
/// </summary>
public readonly record struct VesselEnvelope(
    Vector3 Center,
    float Radius,
    bool HasFloor,
    float FloorY);
