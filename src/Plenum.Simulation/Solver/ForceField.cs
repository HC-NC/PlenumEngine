using System.Numerics;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Solver;

/// <summary>Per-particle inputs available to every <see cref="IForceField"/>.</summary>
public readonly record struct ForceContext(
    Vector3 Position,
    Vector3 Velocity,
    VesselPose Pose,
    Vector3 FluidLinearVelocity,
    Vector3 FluidAngularVelocity,
    SimulationConfig Config);

/// <summary>
/// A force contribution to the unified fluid + snow model. The solver accumulates every field's
/// acceleration before integrating velocity and position; new fields (wind, thermal convection, ...)
/// only need to implement this interface and be passed to the solver.
/// </summary>
public interface IForceField
{
    void Accumulate(ref Vector3 acceleration, in ForceContext context);
}

/// <summary>Downward gravity along -Y.</summary>
public sealed class GravityField : IForceField
{
    public static GravityField Instance { get; } = new();

    public void Accumulate(ref Vector3 acceleration, in ForceContext context)
    {
        acceleration.Y -= context.Config.Gravity;
    }
}

/// <summary>
/// Viscous drag toward the bulk fluid velocity: linear vessel translation plus the rotational
/// component (fluid angular velocity cross lever arm). This is what transfers lateral shakes and
/// swirls from the vessel into the snow.
/// </summary>
public sealed class FluidDragField : IForceField
{
    public static FluidDragField Instance { get; } = new();

    public void Accumulate(ref Vector3 acceleration, in ForceContext context)
    {
        Vector3 relative = context.Position - context.Pose.Position;
        Vector3 fluid = context.FluidLinearVelocity + Vector3.Cross(context.FluidAngularVelocity, relative);
        acceleration += (fluid - context.Velocity) * context.Config.ParticleDragRate;
    }
}

/// <summary>Drag toward the divergence-free curl-noise turbulence field.</summary>
public sealed class CurlTurbulenceField : IForceField
{
    private readonly CurlNoiseField _noise;

    public CurlTurbulenceField(CurlNoiseField noise)
    {
        _noise = noise ?? throw new System.ArgumentNullException(nameof(noise));
    }

    public void Accumulate(ref Vector3 acceleration, in ForceContext context)
    {
        Vector3 curl = _noise.Sample(context.Position);
        acceleration += curl * context.Config.ParticleDragRate;
    }
}
