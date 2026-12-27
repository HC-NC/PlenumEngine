using System.Numerics;

namespace Plenum.Render.Lighting;

/// <summary>Fixed studio-style lighting: warm key, cool fill, hemisphere ambient.</summary>
public static class LightRig
{
    public static Vector3 KeyDirection { get; } = Vector3.Normalize(new Vector3(-0.4f, 0.8f, 0.45f));

    public static Vector3 KeyColor { get; } = new(1.00f, 0.86f, 0.68f);

    public static Vector3 FillDirection { get; } = Vector3.Normalize(new Vector3(0.6f, -0.2f, -0.7f));

    public static Vector3 FillColor { get; } = new(0.45f, 0.60f, 1.00f);

    public static Vector3 AmbientSky { get; } = new(0.10f, 0.09f, 0.085f);

    public static Vector3 AmbientGround { get; } = new(0.045f, 0.035f, 0.030f);

    public static Vector3 BasePlateAlbedo { get; } = new(0.16f, 0.15f, 0.14f);
}
