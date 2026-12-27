using System;
using System.Numerics;

namespace Plenum.Simulation.Particles;

/// <summary>
/// Structure-of-arrays particle storage. Arrays are padded to a multiple of the SIMD lane width;
/// only indices [0, <see cref="Count"/>) are live.
/// </summary>
public sealed class ParticleField
{
    public static int LaneWidth { get; } = Vector<float>.Count;

    public ParticleField(int count)
    {
        if (count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Particle count must be positive.");
        }

        Count = count;
        int capacity = (count + LaneWidth - 1) / LaneWidth * LaneWidth;
        Capacity = capacity;

        X = new float[capacity];
        Y = new float[capacity];
        Z = new float[capacity];
        Vx = new float[capacity];
        Vy = new float[capacity];
        Vz = new float[capacity];
        Size = new float[capacity];
        Phase = new float[capacity];
        TintR = new float[capacity];
        TintG = new float[capacity];
        TintB = new float[capacity];
    }

    public int Count { get; }

    public int Capacity { get; }

    public float[] X { get; }

    public float[] Y { get; }

    public float[] Z { get; }

    public float[] Vx { get; }

    public float[] Vy { get; }

    public float[] Vz { get; }

    public float[] Size { get; }

    public float[] Phase { get; }

    public float[] TintR { get; }

    public float[] TintG { get; }

    public float[] TintB { get; }

    /// <summary>Reads one particle back into logical form (used by diagnostics and tools).</summary>
    public ParticleState GetParticle(int index)
    {
        if ((uint)index >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return new ParticleState
        {
            Position = new Vector3(X[index], Y[index], Z[index]),
            Velocity = new Vector3(Vx[index], Vy[index], Vz[index]),
            Size = Size[index],
            Phase = Phase[index],
            Tint = new Vector3(TintR[index], TintG[index], TintB[index]),
        };
    }

    /// <summary>Copies a particle into the field. Tint components are clamped to [0, 1].</summary>
    public void SetParticle(int index, ParticleState particle)
    {
        if ((uint)index >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        X[index] = particle.Position.X;
        Y[index] = particle.Position.Y;
        Z[index] = particle.Position.Z;
        Vx[index] = particle.Velocity.X;
        Vy[index] = particle.Velocity.Y;
        Vz[index] = particle.Velocity.Z;
        Size[index] = particle.Size;
        Phase[index] = particle.Phase;
        TintR[index] = Math.Clamp(particle.Tint.X, 0f, 1f);
        TintG[index] = Math.Clamp(particle.Tint.Y, 0f, 1f);
        TintB[index] = Math.Clamp(particle.Tint.Z, 0f, 1f);
    }
}
