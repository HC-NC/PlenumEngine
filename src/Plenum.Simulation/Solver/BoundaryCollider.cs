using System;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Solver;

/// <summary>
/// Resolves a particle against the moving glass sphere, the dome floor plane, and imported model
/// meshes. Collision work is performed in vessel-local space so the vessel and models are static
/// there; the wall velocity is v_vessel + omega x r.
/// </summary>
public static class BoundaryCollider
{
    private const int Iterations = 2;

    public static void Resolve(
        ref Vector3 worldPosition,
        ref Vector3 worldVelocity,
        Vector3 previousWorldPosition,
        VesselSpec vessel,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity,
        MeshCollisionScene? meshScene,
        in SimulationConfig config)
    {
        Quaternion inverseRotation = Quaternion.Conjugate(pose.Rotation);
        Vector3 localPosition = pose.WorldToLocal(worldPosition);
        Vector3 localAbsoluteVelocity = Vector3.Transform(worldVelocity, inverseRotation);
        Vector3 localVesselVelocity = Vector3.Transform(vesselVelocity, inverseRotation);
        Vector3 localAngularVelocity = Vector3.Transform(angularVelocity, inverseRotation);

        Vector3 wallVelocity = localVesselVelocity + Vector3.Cross(localAngularVelocity, localPosition);
        Vector3 relativeVelocity = localAbsoluteVelocity - wallVelocity;

        if (meshScene is not null && config.EnableModelCollision)
        {
            Vector3 localPrevious = pose.WorldToLocal(previousWorldPosition);
            if (meshScene.Resolve(localPrevious, ref localPosition, ref relativeVelocity, config))
            {
                // Re-express the absolute velocity relative to the wall velocity at the pushed position.
                Vector3 newWallVelocity = localVesselVelocity + Vector3.Cross(localAngularVelocity, localPosition);
                Vector3 localAbsoluteVelocityAfterContact = relativeVelocity + wallVelocity;
                relativeVelocity = localAbsoluteVelocityAfterContact - newWallVelocity;
            }
        }

        float wallRadius = MathF.Max(1e-4f, vessel.Radius - config.ParticleRadius);
        bool hasFloor = vessel.Type == VesselType.DomeWithBase;
        float floorY = vessel.FloorY + config.ParticleRadius;

        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            ResolveSphere(ref localPosition, ref relativeVelocity, wallRadius, config);
            if (hasFloor)
            {
                ResolveFloor(ref localPosition, ref relativeVelocity, floorY, config);
            }
        }

        Vector3 finalWallVelocity = localVesselVelocity + Vector3.Cross(localAngularVelocity, localPosition);
        Vector3 finalLocalVelocity = relativeVelocity + finalWallVelocity;

        worldPosition = pose.LocalToWorld(localPosition);
        worldVelocity = Vector3.Transform(finalLocalVelocity, pose.Rotation);
    }

    private static void ResolveSphere(ref Vector3 position, ref Vector3 relativeVelocity, float wallRadius, in SimulationConfig config)
    {
        float distanceSquared = position.LengthSquared();
        float radiusSquared = wallRadius * wallRadius;
        if (distanceSquared <= radiusSquared || distanceSquared < 1e-12f)
        {
            return;
        }

        float distance = MathF.Sqrt(distanceSquared);
        Vector3 normal = position / distance;
        position = normal * wallRadius;

        float normalSpeed = Vector3.Dot(relativeVelocity, normal);
        if (normalSpeed > 0f)
        {
            relativeVelocity -= normal * ((1f + config.WallRestitution) * normalSpeed);
        }

        float remainingNormal = Vector3.Dot(relativeVelocity, normal);
        Vector3 tangent = relativeVelocity - normal * remainingNormal;
        relativeVelocity = normal * remainingNormal + tangent * (1f - config.WallFriction);
    }

    private static void ResolveFloor(ref Vector3 position, ref Vector3 relativeVelocity, float floorY, in SimulationConfig config)
    {
        if (position.Y >= floorY)
        {
            return;
        }

        position.Y = floorY;

        if (relativeVelocity.Y < 0f)
        {
            relativeVelocity.Y = -config.FloorRestitution * relativeVelocity.Y;
        }

        float friction = 1f - config.FloorFriction;
        relativeVelocity.X *= friction;
        relativeVelocity.Z *= friction;
    }
}
