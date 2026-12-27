using System.Numerics;
using Plenum.Core.Geometry;

namespace Plenum.Tests;

internal static class TestGeometry
{
    /// <summary>Double-sided horizontal square at height <paramref name="y"/>, spanning [-halfSize, halfSize] in X and Z.</summary>
    public static CollisionMesh Quad(float y, float halfSize)
    {
        Vector3[] vertices =
        [
            new(-halfSize, y, -halfSize),
            new(halfSize, y, -halfSize),
            new(halfSize, y, halfSize),
            new(-halfSize, y, halfSize),
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        return new CollisionMesh(vertices, indices);
    }

    /// <summary>Outward-wound axis-aligned cube spanning [-halfSize, halfSize] on every axis.</summary>
    public static CollisionMesh Box(float halfSize)
    {
        float h = halfSize;
        Vector3[] vertices =
        [
            new(-h, -h, -h),
            new(h, -h, -h),
            new(h, h, -h),
            new(-h, h, -h),
            new(-h, -h, h),
            new(h, -h, h),
            new(h, h, h),
            new(-h, h, h),
        ];
        int[] indices =
        [
            4, 5, 6, 4, 6, 7, // +Z
            1, 0, 3, 1, 3, 2, // -Z
            1, 6, 5, 1, 2, 6, // +X
            0, 4, 7, 0, 7, 3, // -X
            3, 7, 6, 3, 6, 2, // +Y
            0, 1, 5, 0, 5, 4, // -Y
        ];
        return new CollisionMesh(vertices, indices);
    }
}
