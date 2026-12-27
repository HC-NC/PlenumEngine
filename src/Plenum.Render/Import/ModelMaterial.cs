using System.Numerics;
using Raylib_cs;

namespace Plenum.Render.Import;

/// <summary>Simplified PBR-derived material used by the model_lit shader.</summary>
public readonly record struct ModelMaterial(
    Vector4 BaseColor,
    Vector3 Emissive,
    Texture2D AlbedoTexture,
    bool HasAlbedoTexture,
    ModelAlphaMode AlphaMode = ModelAlphaMode.Opaque,
    float AlphaCutoff = 0.5f,
    bool DoubleSided = false)
{
    public bool IsTransparent => AlphaMode == ModelAlphaMode.Blend;

    public static ModelMaterial Default => new(Vector4.One, Vector3.Zero, default, false);
}
