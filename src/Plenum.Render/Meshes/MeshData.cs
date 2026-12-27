using System;

namespace Plenum.Render.Meshes;

/// <summary>Interleaved CPU mesh: position (3), normal (3), texture coordinate (2) per vertex.</summary>
public sealed class MeshData
{
    public const int FloatsPerVertex = 8;
    public const int StrideBytes = FloatsPerVertex * sizeof(float);

    public MeshData(float[] vertices, int vertexCount)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        if (vertexCount <= 0 || vertices.Length != vertexCount * FloatsPerVertex)
        {
            throw new ArgumentException("Vertex buffer length does not match the vertex count.", nameof(vertices));
        }

        Vertices = vertices;
        VertexCount = vertexCount;
    }

    public float[] Vertices { get; }

    public int VertexCount { get; }
}
