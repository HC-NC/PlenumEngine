using System;
using System.Numerics;
using Raylib_cs;

namespace Plenum.Render.Camera;

/// <summary>Orbit camera targeting the vessel rest centre (the world origin).</summary>
public sealed class OrbitCamera
{
    public const float DefaultYaw = 0.62f;
    public const float DefaultPitch = 0.26f;
    public const float DefaultDistance = 3.5f;
    public const float DefaultFovYDegrees = 40f;

    private const float OrbitSensitivity = 0.006f;
    private const float ZoomSensitivity = 0.12f;
    private const float MaxPitch = 80f * (MathF.PI / 180f);
    private const float MinDistance = 1.6f;
    private const float MaxDistance = 8.0f;

    public OrbitCamera(float aspect)
    {
        Aspect = aspect > 0f ? aspect : 16f / 9f;
        Reset();
    }

    public Vector3 Target { get; set; } = Vector3.Zero;

    public float Yaw { get; private set; }

    public float Pitch { get; private set; }

    public float Distance { get; private set; }

    public float FovYDegrees { get; set; } = DefaultFovYDegrees;

    public float Aspect { get; private set; }

    public float NearPlane { get; set; } = 0.05f;

    public float FarPlane { get; set; } = 60f;

    public Vector3 Position
    {
        get
        {
            float cosPitch = MathF.Cos(Pitch);
            var offset = new Vector3(
                MathF.Sin(Yaw) * cosPitch,
                MathF.Sin(Pitch),
                MathF.Cos(Yaw) * cosPitch);
            return Target + offset * Distance;
        }
    }

    public Vector3 Forward => Vector3.Normalize(Target - Position);

    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));

    public Vector3 Up => Vector3.Cross(Right, Forward);

    public float TanHalfFovY => MathF.Tan(FovYDegrees * 0.5f * (MathF.PI / 180f));

    public Matrix4x4 ViewMatrix => Matrix4x4.CreateLookAt(Position, Target, Vector3.UnitY);

    public Matrix4x4 ProjectionMatrix =>
        Matrix4x4.CreatePerspectiveFieldOfView(FovYDegrees * (MathF.PI / 180f), Aspect, NearPlane, FarPlane);

    public void Reset()
    {
        Yaw = DefaultYaw;
        Pitch = DefaultPitch;
        Distance = DefaultDistance;
    }

    public void UpdateAspect(float aspect)
    {
        if (float.IsFinite(aspect) && aspect > 0f)
        {
            Aspect = aspect;
        }
    }

    public void Apply(in CameraInput input)
    {
        if (input.ResetRequested)
        {
            Reset();
        }

        Yaw -= input.OrbitDeltaPixels.X * OrbitSensitivity;
        Pitch = Math.Clamp(Pitch + input.OrbitDeltaPixels.Y * OrbitSensitivity, -MaxPitch, MaxPitch);

        if (float.IsFinite(input.ZoomSteps) && input.ZoomSteps != 0f)
        {
            Distance = Math.Clamp(Distance * MathF.Exp(-input.ZoomSteps * ZoomSensitivity), MinDistance, MaxDistance);
        }
    }

    public Raylib_cs.Camera3D ToRaylibCamera() => new()
    {
        Position = Position,
        Target = Target,
        Up = Vector3.UnitY,
        FovY = FovYDegrees,
        Projection = CameraProjection.Perspective,
    };
}
