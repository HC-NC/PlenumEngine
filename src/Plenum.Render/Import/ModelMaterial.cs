using System.Numerics;
using Raylib_cs;

namespace Plenum.Render.Import;

/// <summary>Simplified PBR-derived material used by the model_lit shader.</summary>
public readonly record struct ModelMaterial(
    Vector4 BaseColor,
    Vector3 Emissive,
    Texture2D AlbedoTexture,
    bool HasAlbedoTexture)
{
    public bool IsTransparent => BaseColor.W < 0.999f;

    public static ModelMaterial Default => new(Vector4.One, Vector3.Zero, default, false);
}
