using System;
using Plenum.Render.Meshes;
using Raylib_cs;

namespace Plenum.Render.Gl;

/// <summary>Static indexed-free GPU mesh with position (location 0), normal (1) and uv (2).</summary>
public sealed unsafe class GpuMesh : IDisposable
{
    private const int FloatType = 0x1406;
    private bool _disposed;

    public GpuMesh(MeshData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        VertexCount = data.VertexCount;

        VaoId = Rlgl.LoadVertexArray();
        fixed (float* pointer = data.Vertices)
        {
            VboId = Rlgl.LoadVertexBuffer(pointer, data.Vertices.Length * sizeof(float), false);
        }

        Rlgl.EnableVertexArray(VaoId);
        Rlgl.EnableVertexBuffer(VboId);

        Rlgl.EnableVertexAttribute(0);
        Rlgl.SetVertexAttribute(0, 3, FloatType, false, MeshData.StrideBytes, 0);
        Rlgl.EnableVertexAttribute(1);
        Rlgl.SetVertexAttribute(1, 3, FloatType, false, MeshData.StrideBytes, 3 * sizeof(float));
        Rlgl.EnableVertexAttribute(2);
        Rlgl.SetVertexAttribute(2, 2, FloatType, false, MeshData.StrideBytes, 6 * sizeof(float));

        Rlgl.DisableVertexBuffer();
        Rlgl.DisableVertexArray();
    }

    public uint VaoId { get; }

    public uint VboId { get; }

    public int VertexCount { get; }

    public void Draw()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Rlgl.EnableVertexArray(VaoId);
        Rlgl.EnableVertexBuffer(VboId);
        GlState.DrawArrays(0, VertexCount);
        Rlgl.DisableVertexBuffer();
        Rlgl.DisableVertexArray();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Rlgl.UnloadVertexArray(VaoId);
        Rlgl.UnloadVertexBuffer(VboId);
    }
}
