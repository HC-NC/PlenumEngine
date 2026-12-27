using Plenum.Render.Gl;

namespace Plenum.Render.Import;

/// <summary>One GPU mesh together with its material.</summary>
public sealed class ModelSubMesh
{
    public ModelSubMesh(GpuMesh mesh, ModelMaterial material)
    {
        Mesh = mesh;
        Material = material;
    }

    public GpuMesh Mesh { get; }

    public ModelMaterial Material { get; }
}
