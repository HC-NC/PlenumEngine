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
}
