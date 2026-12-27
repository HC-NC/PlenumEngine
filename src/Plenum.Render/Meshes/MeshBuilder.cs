using System.Collections.Generic;
using System.Numerics;

namespace Plenum.Render.Meshes;

internal sealed class MeshBuilder
{
    private readonly List<float> _data = new();

    public int VertexCount => _data.Count / MeshData.FloatsPerVertex;

    public int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
    {
        _data.Add(position.X);
        _data.Add(position.Y);
        _data.Add(position.Z);
        _data.Add(normal.X);
        _data.Add(normal.Y);
        _data.Add(normal.Z);
        _data.Add(uv.X);
        _data.Add(uv.Y);
        return VertexCount - 1;
    }

    public MeshData ToMeshData() => new(_data.ToArray(), VertexCount);
}
