using System;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;

namespace Plenum.Simulation.Vessel;

/// <summary>
/// Vessel shake oscillator, angular tilt oscillator, and the two bulk fluid vectors (linear, angular).
/// The rig is advanced at the simulation's fixed substep; pointer smoothing is sampled once per frame.
/// </summary>
public sealed class VesselRig
{
    private const float MaxTargetAngularSpeed = 10f;
    private const float MinLeverFraction = 0.25f;

    private readonly float _radius;

    private Vector3 _position;
    private Vector3 _velocity;
    private Vector3 _pointerVelocity;
    private Vector3 _tilt;
    private Vector3 _angularVelocity;
    private Vector3 _fluidLinear;
    private Vector3 _fluidAngular;
    private Vector3 _grabLeverLocal;
    private bool _grabbed;

    public VesselRig(VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();
        _radius = vessel.Radius;
    }

    public Vector3 Position => _position;

    public Quaternion Rotation => SmallAngle.ToQuaternion(_tilt);

    public VesselPose Pose => new(_position, Rotation);

    public Vector3 LinearVelocity => _velocity;

    public Vector3 AngularVelocity => _angularVelocity;

    public Vector3 TiltVector => _tilt;

    public Vector3 FluidLinearVelocity => _fluidLinear;

    public Vector3 FluidAngularVelocity => _fluidAngular;

    public Vector3 PointerVelocity => _pointerVelocity;

    public void Reset()
    {
        _position = Vector3.Zero;
        _velocity = Vector3.Zero;
        _pointerVelocity = Vector3.Zero;
        _tilt = Vector3.Zero;
        _angularVelocity = Vector3.Zero;
        _fluidLinear = Vector3.Zero;
        _fluidAngular = Vector3.Zero;
        _grabLeverLocal = Vector3.Zero;
        _grabbed = false;
    }

    /// <summary>Samples the frame's drag delta and updates the smoothed pointer velocity used by all substeps.</summary>
    public void BeginFrame(in RigInput input, float frameDeltaSeconds, in RigConfig rig)
    {
        float dt = float.IsFinite(frameDeltaSeconds) ? Math.Clamp(frameDeltaSeconds, 1e-4f, 0.25f) : 1f / 60f;

        if (input.Dragging)
        {
            Vector3 rawTarget = input.DragDeltaWorld / dt;
            float speed = rawTarget.Length();
            if (speed > rig.PointerSpeedLimit && speed > 1e-8f)
            {
                rawTarget *= rig.PointerSpeedLimit / speed;
            }

            float alpha = 1f - MathF.Exp(-dt / rig.PointerFollowTime);
            _pointerVelocity += (rawTarget - _pointerVelocity) * alpha;

            float smoothedSpeed = _pointerVelocity.Length();
            if (smoothedSpeed > rig.PointerSpeedLimit && smoothedSpeed > 1e-8f)
            {
                _pointerVelocity *= rig.PointerSpeedLimit / smoothedSpeed;
            }

            _grabbed = true;
            _grabLeverLocal = input.GrabLeverLocal;
        }
        else
        {
            _pointerVelocity *= MathF.Exp(-dt / rig.PointerFollowTime);
            if (_pointerVelocity.LengthSquared() < 1e-10f)
            {
                _pointerVelocity = Vector3.Zero;
            }

            _grabbed = false;
            _grabLeverLocal = Vector3.Zero;
        }
    }

    /// <summary>Advances vessel and fluid state by one fixed substep.</summary>
    public void Step(float h, in RigConfig rig)
    {
        if (h <= 0f || !float.IsFinite(h))
        {
            return;
        }

        StepLinear(h, rig);
        StepAngular(h, rig);
        StepFluid(h, rig);
    }

    private void StepLinear(float h, in RigConfig rig)
    {
        float omega = 2f * MathF.PI * rig.RestoreFrequencyHz;
        Vector3 acceleration =
            -_position * (omega * omega) -
            _velocity * (2f * rig.RestoreDampingRatio * omega) +
            (_pointerVelocity - _velocity) * rig.GripRate;

        _velocity += acceleration * h;
        _position += _velocity * h;

        float maxDisplacement = rig.MaxDisplacement * _radius;
        float displacement = _position.Length();
        if (maxDisplacement <= 0f)
        {
            _position = Vector3.Zero;
            _velocity = Vector3.Zero;
        }
        else if (displacement > maxDisplacement)
        {
            Vector3 normal = _position / displacement;
            _position = normal * maxDisplacement;
            float outward = Vector3.Dot(_velocity, normal);
            if (outward > 0f)
            {
                _velocity -= normal * outward;
            }
        }

        float maxVesselSpeed = 4f * rig.PointerSpeedLimit;
        float speed = _velocity.Length();
        if (speed > maxVesselSpeed && speed > 1e-8f)
        {
            _velocity *= maxVesselSpeed / speed;
        }
    }

    private void StepAngular(float h, in RigConfig rig)
    {
        Vector3 targetAngularVelocity = Vector3.Zero;
        if (_grabbed)
        {
            Vector3 leverWorld = Vector3.Transform(_grabLeverLocal, Rotation);
            float denominator = MathF.Max(leverWorld.LengthSquared(), MinLeverFraction * _radius * MinLeverFraction * _radius);
            targetAngularVelocity = Vector3.Cross(leverWorld, _pointerVelocity) * (rig.SwirlGain / denominator);

            float targetSpeed = targetAngularVelocity.Length();
            if (targetSpeed > MaxTargetAngularSpeed && targetSpeed > 1e-8f)
            {
                targetAngularVelocity *= MaxTargetAngularSpeed / targetSpeed;
            }
        }

        float omega = 2f * MathF.PI * rig.TiltRestoreHz;
        Vector3 acceleration =
            -_tilt * (omega * omega) -
            _angularVelocity * (2f * rig.TiltDampingRatio * omega) +
            (targetAngularVelocity - _angularVelocity) * rig.GripRate -
            (_angularVelocity - _fluidAngular) * (rig.FluidInertiaRatio * rig.FluidAngularCoupling);

        _angularVelocity += acceleration * h;
        _tilt += _angularVelocity * h;

        float maxTiltRadians = rig.MaxTiltDegrees * (MathF.PI / 180f);
        SmallAngle.ClampRotation(ref _tilt, ref _angularVelocity, maxTiltRadians);

        float angularSpeed = _angularVelocity.Length();
        if (angularSpeed > MaxTargetAngularSpeed * 2f && angularSpeed > 1e-8f)
        {
            _angularVelocity *= (MaxTargetAngularSpeed * 2f) / angularSpeed;
        }
    }

    private void StepFluid(float h, in RigConfig rig)
    {
        float lambdaU = 1f / rig.FluidLinearLagTime;
        Vector3 linearAcceleration =
            (_velocity - _fluidLinear) * lambdaU -
            _fluidLinear * rig.FluidEddyDecay;
        _fluidLinear += linearAcceleration * h;

        Vector3 angularAcceleration =
            (_angularVelocity - _fluidAngular) * rig.FluidAngularCoupling -
            _fluidAngular * rig.FluidEddyDecay;
        _fluidAngular += angularAcceleration * h;

        float maxFluidLinearSpeed = 4f * rig.PointerSpeedLimit;
        float linearSpeed = _fluidLinear.Length();
        if (linearSpeed > maxFluidLinearSpeed && linearSpeed > 1e-8f)
        {
            _fluidLinear *= maxFluidLinearSpeed / linearSpeed;
        }

        float maxFluidAngularSpeed = MaxTargetAngularSpeed * 2f;
        float fluidAngularSpeed = _fluidAngular.Length();
        if (fluidAngularSpeed > maxFluidAngularSpeed && fluidAngularSpeed > 1e-8f)
        {
            _fluidAngular *= maxFluidAngularSpeed / fluidAngularSpeed;
        }
    }
}
