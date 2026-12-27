using System;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;

namespace Plenum.Simulation.Particles;

/// <summary>Seeds a particle field uniformly inside the usable vessel volume (sphere, minus the floor cap for domes).</summary>
public static class ParticleInitializer
{
    public const float MinSize = 0.0035f;
    public const float MaxSize = 0.010f;

    private static readonly Vector3 WarmWhite = new(1.00f, 0.96f, 0.88f);
    private static readonly Vector3 PaleBlue = new(0.72f, 0.86f, 1.00f);
    private static readonly Vector3 SoftGold = new(1.00f, 0.82f, 0.55f);
    private static readonly Vector3 FaintPink = new(1.00f, 0.78f, 0.82f);

    public static void Initialize(ParticleField field, SimulationConfig config, VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(vessel);

        config.ValidateParameters();
        vessel.Validate();

        float radius = vessel.Radius - config.ParticleRadius;
        if (radius <= 1e-4f)
        {
            throw new SimulationConfigException("Particle radius leaves no room inside the vessel.");
        }

        bool hasFloor = vessel.Type == VesselType.DomeWithBase;
        float floorLimit = hasFloor ? vessel.FloorY + config.ParticleRadius : float.NegativeInfinity;
        float sizeRatio = MaxSize / MinSize;

        var rng = new Xorshift32(unchecked((uint)config.Seed));
        int count = field.Count;
        for (int i = 0; i < count; i++)
        {
            Vector3 position = SampleInsideSphere(ref rng, radius);
            if (hasFloor)
            {
                int attempts = 0;
                while (position.Y < floorLimit)
                {
                    position = SampleInsideSphere(ref rng, radius);
                    if (++attempts > 10_000)
                    {
                        throw new InvalidOperationException("Unable to place a particle above the vessel floor.");
                    }
                }
            }

            float sizeU = rng.NextFloat();
            float tintU = rng.NextFloat();
            Vector3 tint = tintU switch
            {
                < 0.55f => WarmWhite,
                < 0.80f => PaleBlue,
                < 0.94f => SoftGold,
                _ => FaintPink,
            };

            field.X[i] = position.X;
            field.Y[i] = position.Y;
            field.Z[i] = position.Z;
            field.Vx[i] = 0f;
            field.Vy[i] = 0f;
            field.Vz[i] = 0f;
            field.Size[i] = MinSize * MathF.Pow(sizeRatio, sizeU);
            field.Phase[i] = rng.NextFloat();
            field.TintR[i] = tint.X;
            field.TintG[i] = tint.Y;
            field.TintB[i] = tint.Z;
        }
    }

    private static Vector3 SampleInsideSphere(ref Xorshift32 rng, float radius)
    {
        for (int attempt = 0; attempt < 1_000_000; attempt++)
        {
            float x = rng.NextSigned();
            float y = rng.NextSigned();
            float z = rng.NextSigned();
            float lengthSquared = x * x + y * y + z * z;
            if (lengthSquared > 1e-8f && lengthSquared <= 1f)
            {
                return new Vector3(x, y, z) * radius;
            }
        }

        throw new InvalidOperationException("Random sphere sampling failed to converge.");
    }

    private struct Xorshift32
    {
        private uint _state;

        public Xorshift32(uint seed)
        {
            _state = seed == 0 ? 0x9E3779B9u : seed;
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public float NextFloat() => (NextUInt() >> 8) * (1f / 16_777_216f);

        public float NextSigned() => NextFloat() * 2f - 1f;
    }
}
