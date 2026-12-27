using System;

namespace Plenum.Simulation.Config;

public sealed record RigConfig
{
    public float RestoreFrequencyHz { get; init; } = 2.2f;

    public float RestoreDampingRatio { get; init; } = 0.35f;

    public float PointerFollowTime { get; init; } = 0.05f;

    public float GripRate { get; init; } = 20f;

    public float MaxDisplacement { get; init; } = 0.12f;

    public float PointerSpeedLimit { get; init; } = 8f;

    public float MaxTiltDegrees { get; init; } = 12f;

    public float TiltRestoreHz { get; init; } = 1.6f;

    public float TiltDampingRatio { get; init; } = 0.40f;

    public float FluidLinearLagTime { get; init; } = 0.08f;

    public float FluidAngularCoupling { get; init; } = 2.5f;

    public float FluidEddyDecay { get; init; } = 0.35f;

    public float FluidInertiaRatio { get; init; } = 0.06f;

    public float SwirlGain { get; init; } = 1.0f;

    public void Validate()
    {
        RequirePositive(RestoreFrequencyHz, nameof(RestoreFrequencyHz));
        RequireRange(RestoreDampingRatio, 0f, 2f, nameof(RestoreDampingRatio));
        RequirePositive(PointerFollowTime, nameof(PointerFollowTime));
        RequirePositive(GripRate, nameof(GripRate));
        RequireRange(MaxDisplacement, 0f, 0.5f, nameof(MaxDisplacement));
        RequirePositive(PointerSpeedLimit, nameof(PointerSpeedLimit));
        RequireRange(MaxTiltDegrees, 0f, 45f, nameof(MaxTiltDegrees));
        RequirePositive(TiltRestoreHz, nameof(TiltRestoreHz));
        RequireRange(TiltDampingRatio, 0f, 2f, nameof(TiltDampingRatio));
        RequirePositive(FluidLinearLagTime, nameof(FluidLinearLagTime));
        RequireRange(FluidAngularCoupling, 0f, 30f, nameof(FluidAngularCoupling));
        RequireRange(FluidEddyDecay, 0f, 10f, nameof(FluidEddyDecay));
        RequireRange(FluidInertiaRatio, 0f, 1f, nameof(FluidInertiaRatio));
        RequireRange(SwirlGain, 0f, 10f, nameof(SwirlGain));
    }

    public RigConfig Clamp()
    {
        RigConfig d = new();
        return new RigConfig
        {
            RestoreFrequencyHz = ClampFinite(RestoreFrequencyHz, 0.2f, 10f, d.RestoreFrequencyHz),
            RestoreDampingRatio = ClampFinite(RestoreDampingRatio, 0f, 2f, d.RestoreDampingRatio),
            PointerFollowTime = ClampFinite(PointerFollowTime, 0.005f, 0.5f, d.PointerFollowTime),
            GripRate = ClampFinite(GripRate, 1f, 80f, d.GripRate),
            MaxDisplacement = ClampFinite(MaxDisplacement, 0f, 0.5f, d.MaxDisplacement),
            PointerSpeedLimit = ClampFinite(PointerSpeedLimit, 0.5f, 30f, d.PointerSpeedLimit),
            MaxTiltDegrees = ClampFinite(MaxTiltDegrees, 0f, 45f, d.MaxTiltDegrees),
            TiltRestoreHz = ClampFinite(TiltRestoreHz, 0.2f, 10f, d.TiltRestoreHz),
            TiltDampingRatio = ClampFinite(TiltDampingRatio, 0f, 2f, d.TiltDampingRatio),
            FluidLinearLagTime = ClampFinite(FluidLinearLagTime, 0.005f, 0.5f, d.FluidLinearLagTime),
            FluidAngularCoupling = ClampFinite(FluidAngularCoupling, 0f, 30f, d.FluidAngularCoupling),
            FluidEddyDecay = ClampFinite(FluidEddyDecay, 0f, 10f, d.FluidEddyDecay),
            FluidInertiaRatio = ClampFinite(FluidInertiaRatio, 0f, 1f, d.FluidInertiaRatio),
            SwirlGain = ClampFinite(SwirlGain, 0f, 10f, d.SwirlGain),
        };
    }

    private static void RequirePositive(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            throw new SimulationConfigException($"{name} must be finite and positive (was {value}).");
        }
    }

    private static void RequireRange(float value, float min, float max, string name)
    {
        if (!float.IsFinite(value) || value < min || value > max)
        {
            throw new SimulationConfigException($"{name} must be within [{min}, {max}] (was {value}).");
        }
    }

    private static float ClampFinite(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
