using System;
using System.Numerics;
using Raylib_cs;

namespace Plenum.Render.Camera;

/// <summary>Mouse-to-world helpers derived from <see cref="OrbitCamera"/>.</summary>
public static class ScreenProjection
{
    public static Ray ScreenToRay(OrbitCamera camera, Vector2 mouse, float viewportWidth, float viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (viewportWidth <= 0f || viewportHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportWidth), "Viewport must be positive.");
        }

        float ndcX = 2f * mouse.X / viewportWidth - 1f;
        float ndcY = 1f - 2f * mouse.Y / viewportHeight;
        Vector3 direction = Vector3.Normalize(
            camera.Forward +
            camera.Right * (ndcX * camera.Aspect * camera.TanHalfFovY) +
            camera.Up * (ndcY * camera.TanHalfFovY));

        return new Ray(camera.Position, direction);
    }

    /// <summary>World-space size of one screen pixel at the given view depth.</summary>
    public static float WorldUnitsPerPixel(OrbitCamera camera, float viewportHeightPixels, float depth)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (viewportHeightPixels <= 0f)
        {
            return 0f;
        }

        return 2f * camera.TanHalfFovY * MathF.Max(depth, 0.001f) / viewportHeightPixels;
    }

    /// <summary>Converts a screen pixel delta (Y down) into a world-space drag at a given depth.</summary>
    public static Vector3 ScreenDeltaToWorld(OrbitCamera camera, Vector2 pixelDelta, float viewportHeightPixels, float depth)
    {
        float units = WorldUnitsPerPixel(camera, viewportHeightPixels, depth);
        return camera.Right * (pixelDelta.X * units) - camera.Up * (pixelDelta.Y * units);
    }

    /// <summary>Projects a world point into viewport pixels (origin top-left). Returns false when behind the camera.</summary>
    public static bool TryProject(OrbitCamera camera, Vector2 viewport, Vector3 world, out Vector2 screen)
    {
        ArgumentNullException.ThrowIfNull(camera);

        Vector4 clip = Vector4.Transform(new Vector4(world, 1f), camera.ViewMatrix * camera.ProjectionMatrix);
        if (clip.W <= 1e-5f)
        {
            screen = default;
            return false;
        }

        float ndcX = clip.X / clip.W;
        float ndcY = clip.Y / clip.W;
        screen = new Vector2(
            (ndcX * 0.5f + 0.5f) * viewport.X,
            (1f - (ndcY * 0.5f + 0.5f)) * viewport.Y);
        return true;
    }
}
