using System;
using Plenum.Simulation.Config;

namespace Plenum.App.Input;

/// <summary>
/// User sensitivity for pointer-driven vessel shaking. Values scale the rig's grip rate so higher
/// sensitivity makes the vessel respond more eagerly to a drag.
/// </summary>
public sealed class ShakeSettings
{
    public const float MinSensitivity = 0.25f;
    public const float MaxSensitivity = 2.5f;
    public const float DefaultSensitivity = 1f;

    private float _sensitivity = DefaultSensitivity;

    public float Sensitivity
    {
        get => _sensitivity;
        set => _sensitivity = Math.Clamp(float.IsFinite(value) ? value : DefaultSensitivity, MinSensitivity, MaxSensitivity);
    }

    public RigConfig Apply(RigConfig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return rig with { GripRate = Math.Clamp(rig.GripRate * _sensitivity, 1f, 80f) };
    }
}
