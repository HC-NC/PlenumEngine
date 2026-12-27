using System;
using System.Numerics;
using Plenum.Render.Camera;
using Plenum.Simulation.Vessel;
using Raylib_cs;

namespace Plenum.App.Input;

/// <summary>
/// Translates primary-button mouse drags into <see cref="RigInput"/>. A press grabs the vessel at
/// the ray/sphere intersection (or the closest ray point when the ray misses) and drags use the
/// world displacement at that depth.
/// </summary>
public sealed class DragController
{
    public const float GrabRadiusFactor = 1.05f;

    private bool _dragging;
    private Vector3 _grabLeverLocal;
    private float _grabDepth = 3f;

    public bool IsDragging => _dragging;

    public RigInput Update(
        OrbitCamera camera,
        Vector2 viewportSize,
        Vector2 mousePosition,
        Vector2 mouseDelta,
        bool primaryPressed,
        bool primaryDown,
        bool pointerCapturedByUi,
        in VesselPose pose,
        float vesselRadius)
    {
        ArgumentNullException.ThrowIfNull(camera);

        if (!primaryDown)
        {
            _dragging = false;
        }

        if (primaryPressed && primaryDown && !pointerCapturedByUi && !_dragging &&
            viewportSize.X > 0f && viewportSize.Y > 0f)
        {
            Ray ray = ScreenProjection.ScreenToRay(camera, mousePosition, viewportSize.X, viewportSize.Y);
            Vector3 grabPoint = ComputeGrabPoint(ray, pose, vesselRadius);
            _dragging = true;
            _grabLeverLocal = Vector3.Transform(grabPoint - pose.Position, Quaternion.Inverse(pose.Rotation));
            _grabDepth = MathF.Max(0.1f, Vector3.Dot(grabPoint - camera.Position, camera.Forward));
        }

        if (_dragging && primaryDown)
        {
            Vector3 dragWorld = ScreenProjection.ScreenDeltaToWorld(camera, mouseDelta, viewportSize.Y, _grabDepth);
            return new RigInput(true, dragWorld, _grabLeverLocal);
        }

        return RigInput.Idle;
    }

    public void Cancel()
    {
        _dragging = false;
    }

    private static Vector3 ComputeGrabPoint(Ray ray, in VesselPose pose, float vesselRadius)
    {
        Vector3 center = pose.Position;
        Vector3 originToCenter = ray.Position - center;
        float b = Vector3.Dot(originToCenter, ray.Direction);
        float c = Vector3.Dot(originToCenter, originToCenter) - vesselRadius * GrabRadiusFactor * vesselRadius * GrabRadiusFactor;
        float discriminant = b * b - c;

        if (discriminant >= 0f)
        {
            float root = MathF.Sqrt(discriminant);
            float t = -b - root;
            if (t < 0f)
            {
                t = -b + root;
            }

            if (t >= 0f)
            {
                return ray.Position + ray.Direction * t;
            }
        }

        // Miss: grab the point on the ray closest to the vessel centre.
        float closestT = MathF.Max(0f, -b);
        return ray.Position + ray.Direction * closestT;
    }
}
