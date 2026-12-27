using System;
using System.Collections.Generic;
using System.Numerics;
using Plenum.Core.Geometry;
using Plenum.Simulation.Config;

namespace Plenum.Simulation.Solver;

/// <summary>
/// Read-only set of triangle BVHs (vessel-local space) that resolves particle contacts with imported
/// model geometry. Normal substeps resolve against a precomputed <see cref="SignedDistanceField"/>
/// (O(1) lookups); when a particle's substep displacement exceeds one SDF cell, the swept BVH query
/// takes over so fast particles cannot tunnel through thin branches. Upward-facing surfaces let slow
/// particles settle instead of bouncing.
/// </summary>
public sealed class MeshCollisionScene
{
    private const float ContactEpsilon = 1e-6f;
    private const float StickNormalSpeed = 0.05f;
    private const float UpwardNormalY = 0.2f;
    private const int Iterations = 2;

    private readonly TriangleBvh[] _meshes;
    private readonly SignedDistanceField? _field;

    private MeshCollisionScene(TriangleBvh[] meshes, SignedDistanceField? field)
    {
        _meshes = meshes;
        _field = field;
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

    /// <summary>Precomputed distance field used for the constant-time collision path, when available.</summary>
    public SignedDistanceField? Field => _field;

    public static MeshCollisionScene? Create(IReadOnlyList<CollisionMesh>? meshes, IProgress<float>? progress = null)
    {
        if (!TryCreateBvhs(meshes, out TriangleBvh[]? bvhs, out List<CollisionMesh>? collisionMeshes))
        {
            return null;
        }

        SignedDistanceField? field = SignedDistanceField.Create(collisionMeshes, progress);
        return new MeshCollisionScene(bvhs, field);
    }

    /// <summary>
    /// Creates the scene around a distance field that was built off the UI thread. Passing a null
    /// field keeps the exact swept-BVH path as a fallback.
    /// </summary>
    public static MeshCollisionScene? CreateWithField(IReadOnlyList<CollisionMesh>? meshes, SignedDistanceField? field)
    {
        if (!TryCreateBvhs(meshes, out TriangleBvh[]? bvhs, out _))
        {
            return null;
        }

        return new MeshCollisionScene(bvhs, field);
    }

    private static bool TryCreateBvhs(
        IReadOnlyList<CollisionMesh>? meshes,
        out TriangleBvh[] bvhs,
        out List<CollisionMesh> collisionMeshes)
    {
        bvhs = [];
        collisionMeshes = [];
        if (meshes is null || meshes.Count == 0)
        {
            return false;
        }

        var bvhList = new List<TriangleBvh>(meshes.Count);
        collisionMeshes = new List<CollisionMesh>(meshes.Count);
        foreach (CollisionMesh? mesh in meshes)
        {
            if (mesh is null || mesh.TriangleCount == 0)
            {
                continue;
            }

            bvhList.Add(new TriangleBvh(mesh));
            collisionMeshes.Add(mesh);
        }

        if (bvhList.Count == 0)
        {
            collisionMeshes = [];
            return false;
        }

        bvhs = bvhList.ToArray();
        return true;
    }

    /// <summary>
    /// Resolves a particle step in vessel-local space against the model meshes. Returns true when a
    /// contact was resolved.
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

        if (_field is not null)
        {
            float maxStep = _field.CellSize;
            float stepSquared = Vector3.DistanceSquared(previousLocalPosition, localPosition);
            if (stepSquared <= maxStep * maxStep)
            {
                return ResolveField(_field, ref localPosition, ref relativeVelocity, radius, config);
            }
        }

        return ResolveSwept(previousLocalPosition, ref localPosition, ref relativeVelocity, radius, config);
    }

    private bool ResolveField(
        SignedDistanceField field,
        ref Vector3 localPosition,
        ref Vector3 relativeVelocity,
        float radius,
        in SimulationConfig config)
    {
        bool anyContact = false;
        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            float distance = field.Sample(localPosition);
            if (distance >= radius - ContactEpsilon)
            {
                break;
            }

            Vector3 normal = field.Gradient(localPosition);
            if (normal.LengthSquared() < 0.5f)
            {
                normal = Vector3.UnitY;
            }

            localPosition += normal * (radius - distance);
            ApplyContactImpulse(ref relativeVelocity, normal, config);
            anyContact = true;
        }

        return anyContact;
    }

    private bool ResolveSwept(
        Vector3 previousLocalPosition,
        ref Vector3 localPosition,
        ref Vector3 relativeVelocity,
        float radius,
        in SimulationConfig config)
    {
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
            ApplyContactImpulse(ref relativeVelocity, contact.Normal, config);
            segmentStart = localPosition;
            anyContact = true;
        }

        return anyContact;
    }

    private static void ApplyContactImpulse(ref Vector3 relativeVelocity, Vector3 normal, in SimulationConfig config)
    {
        float normalSpeed = Vector3.Dot(relativeVelocity, normal);
        if (normalSpeed >= 0f)
        {
            return;
        }

        bool restingContact = normal.Y >= UpwardNormalY && normalSpeed > -StickNormalSpeed;
        float normalImpulse = restingContact ? normalSpeed : (1f + config.ModelRestitution) * normalSpeed;
        relativeVelocity -= normal * normalImpulse;

        Vector3 normalComponent = normal * Vector3.Dot(relativeVelocity, normal);
        Vector3 tangent = relativeVelocity - normalComponent;
        relativeVelocity = normalComponent + tangent * (1f - config.ModelFriction);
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
