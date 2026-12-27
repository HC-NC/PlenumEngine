using System;
using System.Collections.Generic;
using System.Numerics;
using Plenum.Core.Geometry;
using Plenum.Simulation.Config;

namespace Plenum.Simulation.Solver;

/// <summary>
/// Read-only set of triangle BVHs (vessel-local space) that resolves particle contacts with imported
/// model geometry. Particles are swept from their previous position so fast flakes cannot tunnel
/// through thin branches, and upward-facing surfaces let slow particles settle instead of bouncing.
/// </summary>
public sealed class MeshCollisionScene
{
    private const float ContactEpsilon = 1e-6f;
    private const float StickNormalSpeed = 0.05f;
    private const float UpwardNormalY = 0.2f;
    private const int Iterations = 2;

    private readonly TriangleBvh[] _meshes;

    private MeshCollisionScene(TriangleBvh[] meshes)
    {
        _meshes = meshes;
    }

    public int MeshCount => _meshes.Length;

    public int TriangleCount
    {
        get
        {
            int total = 0;
            foreach (TriangleBvh mesh in _meshes)
            {
                total += mesh.TriangleCount;
            }

            return total;
        }
    }

    public static MeshCollisionScene? Create(IReadOnlyList<CollisionMesh>? meshes)
    {
        if (meshes is null || meshes.Count == 0)
        {
            return null;
        }

        var bvhs = new List<TriangleBvh>(meshes.Count);
        foreach (CollisionMesh? mesh in meshes)
        {
            if (mesh is null || mesh.TriangleCount == 0)
            {
                continue;
            }

            bvhs.Add(new TriangleBvh(mesh));
        }

        return bvhs.Count == 0 ? null : new MeshCollisionScene(bvhs.ToArray());
    }

    /// <summary>
    /// Resolves a swept particle segment in vessel-local space against the model meshes.
    /// Returns true when a contact was resolved.
    /// </summary>
    public bool Resolve(
        Vector3 previousLocalPosition,
        ref Vector3 localPosition,
        ref Vector3 relativeVelocity,
        in SimulationConfig config)
    {
        float radius = config.ParticleRadius;
        if (radius <= 0f)
        {
            return false;
        }

        bool anyContact = false;
        Vector3 segmentStart = previousLocalPosition;
        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            if (!TryFindNearest(segmentStart, localPosition, radius, out SegmentContact contact) ||
                contact.Distance >= radius - ContactEpsilon)
            {
                break;
            }

            localPosition = contact.TrianglePoint + contact.Normal * radius;
            Vector3 normal = contact.Normal;
            float normalSpeed = Vector3.Dot(relativeVelocity, normal);
            if (normalSpeed < 0f)
            {
                bool restingContact = normal.Y >= UpwardNormalY && normalSpeed > -StickNormalSpeed;
                float normalImpulse = restingContact ? normalSpeed : (1f + config.ModelRestitution) * normalSpeed;
                relativeVelocity -= normal * normalImpulse;

                Vector3 normalComponent = normal * Vector3.Dot(relativeVelocity, normal);
                Vector3 tangent = relativeVelocity - normalComponent;
                relativeVelocity = normalComponent + tangent * (1f - config.ModelFriction);
            }

            segmentStart = localPosition;
            anyContact = true;
        }

        return anyContact;
    }

    private bool TryFindNearest(Vector3 a, Vector3 b, float maxDistance, out SegmentContact nearest)
    {
        nearest = default;
        bool found = false;
        float bestDistance = maxDistance;
        foreach (TriangleBvh mesh in _meshes)
        {
            if (!mesh.TryFindClosestContact(a, b, maxDistance, out SegmentContact contact))
            {
                continue;
            }

            if (found &&
                (contact.Distance > bestDistance ||
                 (contact.Distance == bestDistance && contact.TriangleIndex > nearest.TriangleIndex)))
            {
                continue;
            }

            nearest = contact;
            bestDistance = contact.Distance;
            found = true;
        }

        return found;
    }
}
