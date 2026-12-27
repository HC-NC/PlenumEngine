using System.Numerics;

namespace Plenum.Simulation.Particles;

/// <summary>Logical particle state. Storage is columnar in <see cref="ParticleField"/>.</summary>
public readonly record struct ParticleState
{
    public Vector3 Position { get; init; }

    public Vector3 Velocity { get; init; }

    public float Size { get; init; }

    public float Phase { get; init; }

    public Vector3 Tint { get; init; }
}
