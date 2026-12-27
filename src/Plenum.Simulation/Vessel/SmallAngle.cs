using System;
using System.Numerics;

namespace Plenum.Simulation.Vessel;

/// <summary>Helpers for rotation-vector (axis * angle) orientation and its velocity.</summary>
public static class SmallAngle
{
    public static Quaternion ToQuaternion(Vector3 rotationVector)
    {
        float angle = rotationVector.Length();
        if (angle < 1e-6f)
        {
            return Quaternion.Identity;
        }

        Vector3 axis = rotationVector / angle;
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, angle));
    }

    /// <summary>Limits the rotation-vector magnitude and removes any outward component of its velocity at the limit.</summary>
    public static void ClampRotation(ref Vector3 rotation, ref Vector3 angularVelocity, float maxRadians)
    {
        if (maxRadians <= 0f)
        {
            rotation = Vector3.Zero;
            angularVelocity = Vector3.Zero;
            return;
        }

        float angle = rotation.Length();
        if (angle <= maxRadians || angle < 1e-8f)
        {
            return;
        }

        Vector3 axis = rotation / angle;
        rotation = axis * maxRadians;
        float outward = Vector3.Dot(angularVelocity, axis);
        if (outward > 0f)
        {
            angularVelocity -= axis * outward;
        }
    }
}
