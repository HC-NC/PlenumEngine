using System;
using System.Numerics;

namespace Plenum.Core.Geometry;

/// <summary>Triangle mesh in a single coordinate space, used for particle collision queries.</summary>
public sealed class CollisionMesh
{
    private readonly Vector3[] _vertices;
    private readonly int[] _indices;

    public CollisionMesh(Vector3[] vertices, int[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);
        if (indices.Length % 3 != 0)
        {
            throw new ArgumentException("Index count must be a multiple of three.", nameof(indices));
        }

        _vertices = vertices;
        _indices = indices;

        Bounds3 bounds = Bounds3.Empty;
        for (int i = 0; i < vertices.Length; i++)
        {
            bounds = bounds.Encapsulate(vertices[i]);
        }

        Bounds = bounds;
    }

    public Bounds3 Bounds { get; }

    public int VertexCount => _vertices.Length;

    public int IndexCount => _indices.Length;

    public int TriangleCount => _indices.Length / 3;

    public ReadOnlySpan<Vector3> Vertices => _vertices;

    public ReadOnlySpan<int> Indices => _indices;

    public void GetTriangle(int triangle, out Vector3 p0, out Vector3 p1, out Vector3 p2)
    {
        int offset = triangle * 3;
        p0 = _vertices[_indices[offset]];
        p1 = _vertices[_indices[offset + 1]];
        p2 = _vertices[_indices[offset + 2]];
    }

    /// <summary>Returns a copy with every vertex transformed by <paramref name="matrix"/>.</summary>
    public CollisionMesh Transformed(Matrix4x4 matrix)
    {
        var transformed = new Vector3[_vertices.Length];
        for (int i = 0; i < transformed.Length; i++)
        {
            transformed[i] = Vector3.Transform(_vertices[i], matrix);
        }

        return new CollisionMesh(transformed, _indices);
    }
}
