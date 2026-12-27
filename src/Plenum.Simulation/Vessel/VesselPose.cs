using System.Numerics;

namespace Plenum.Simulation.Vessel;

/// <summary>World-space rigid transform of the vessel. The vessel centre is <see cref="Position"/>.</summary>
public readonly record struct VesselPose(Vector3 Position, Quaternion Rotation)
{
    public static VesselPose Rest => new(Vector3.Zero, Quaternion.Identity);

    /// <summary>Row-vector matrix: rotation followed by translation.</summary>
    public Matrix4x4 ToMatrix() =>
        Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Position);

    public Vector3 LocalToWorld(Vector3 local) => Vector3.Transform(local, Rotation) + Position;

    public Vector3 WorldToLocal(Vector3 world) => Vector3.Transform(world - Position, Quaternion.Conjugate(Rotation));
}
