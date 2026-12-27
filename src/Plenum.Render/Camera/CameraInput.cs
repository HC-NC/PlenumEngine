using System.Numerics;

namespace Plenum.Render.Camera;

/// <summary>Per-frame orbit camera request from mouse input.</summary>
public readonly record struct CameraInput(Vector2 OrbitDeltaPixels, float ZoomSteps, bool ResetRequested)
{
    public static CameraInput None => default;
}
