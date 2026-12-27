using System;

namespace Plenum.Simulation.Config;

public sealed record SimulationConfig
{
    public const int MinParticleCount = 20_000;

    /// <summary>CPU backend particle ceiling.</summary>
    public const int MaxParticleCount = 50_000;

    /// <summary>GPU backend particle ceiling.</summary>
    public const int MaxGpuParticleCount = 500_000;

    public int ParticleCount { get; init; } = 30_000;

    /// <summary>Upper bound for <see cref="ParticleCount"/>; 50k on CPU, up to 500k on the GPU backend.</summary>
    public int ParticleCountLimit { get; init; } = MaxParticleCount;

    public int Seed { get; init; } = 1337;

    /// <summary>Gravity magnitude in world units/s^2 along -Y.</summary>
    public float Gravity { get; init; } = 0.35f;

    public float ParticleDragRate { get; init; } = 3.0f;

    public float ParticleRadius { get; init; } = 0.004f;

    public float MaxSpeed { get; init; } = 8f;

    public float CurlSpeed { get; init; } = 0.22f;

    public float CurlFrequency { get; init; } = 1.4f;

    public float CurlTimeScale { get; init; } = 0.12f;

    public int NoiseGridResolution { get; init; } = 24;

    public float WallRestitution { get; init; } = 0.35f;

    public float WallFriction { get; init; } = 0.12f;

    public float FloorRestitution { get; init; } = 0.25f;

    public float FloorFriction { get; init; } = 0.30f;

    /// <summary>When true, particles collide with imported model meshes supplied to the simulation.</summary>
    public bool EnableModelCollision { get; init; } = true;

    public float ModelRestitution { get; init; } = 0.15f;

    public float ModelFriction { get; init; } = 0.35f;

    public float FixedTimeStep { get; init; } = 1f / 120f;

    public int MaxSubsteps { get; init; } = 4;

    public RigConfig Rig { get; init; } = new();

    public void Validate()
    {
        if (ParticleCountLimit < MinParticleCount || ParticleCountLimit > MaxGpuParticleCount)
        {
            throw new SimulationConfigException(
                $"ParticleCountLimit must be within [{MinParticleCount}, {MaxGpuParticleCount}] (was {ParticleCountLimit}).");
        }

        if (ParticleCount < MinParticleCount || ParticleCount > ParticleCountLimit)
        {
            throw new SimulationConfigException(
                $"ParticleCount must be within [{MinParticleCount}, {ParticleCountLimit}] (was {ParticleCount}).");
        }

        ValidateParameters();
    }

    /// <summary>Validates every parameter except the public particle-count range (used by test-sized fields).</summary>
    internal void ValidateParameters()
    {
        if (Gravity < 0f || !float.IsFinite(Gravity))
        {
            throw new SimulationConfigException($"Gravity must be finite and non-negative (was {Gravity}).");
        }

        RequirePositive(ParticleDragRate, nameof(ParticleDragRate));
        RequireRange(ParticleRadius, 0f, 0.05f, nameof(ParticleRadius));
        RequirePositive(MaxSpeed, nameof(MaxSpeed));
        RequireRange(CurlSpeed, 0f, 2f, nameof(CurlSpeed));
        RequirePositive(CurlFrequency, nameof(CurlFrequency));
        RequireRange(CurlTimeScale, 0f, 1f, nameof(CurlTimeScale));

        if (NoiseGridResolution is < 8 or > 64)
        {
            throw new SimulationConfigException($"NoiseGridResolution must be within [8, 64] (was {NoiseGridResolution}).");
        }

        RequireRange(WallRestitution, 0f, 1f, nameof(WallRestitution));
        RequireRange(WallFriction, 0f, 1f, nameof(WallFriction));
        RequireRange(FloorRestitution, 0f, 1f, nameof(FloorRestitution));
        RequireRange(FloorFriction, 0f, 1f, nameof(FloorFriction));
        RequireRange(ModelRestitution, 0f, 1f, nameof(ModelRestitution));
        RequireRange(ModelFriction, 0f, 1f, nameof(ModelFriction));

        if (!float.IsFinite(FixedTimeStep) || FixedTimeStep < 1f / 480f || FixedTimeStep > 1f / 30f)
        {
            throw new SimulationConfigException($"FixedTimeStep must be within [1/480, 1/30] seconds (was {FixedTimeStep}).");
        }

        if (MaxSubsteps is < 1 or > 16)
        {
            throw new SimulationConfigException($"MaxSubsteps must be within [1, 16] (was {MaxSubsteps}).");
        }

        if (Rig is null)
        {
            throw new SimulationConfigException("Rig configuration must not be null.");
        }

        Rig.Validate();
    }

    public SimulationConfig Clamp()
    {
        SimulationConfig d = new();
        int limit = Math.Clamp(ParticleCountLimit, MinParticleCount, MaxGpuParticleCount);
        return new SimulationConfig
        {
            ParticleCount = Math.Clamp(ParticleCount, MinParticleCount, limit),
            ParticleCountLimit = limit,
            Seed = Seed,
            Gravity = ClampFinite(Gravity, 0f, 5f, d.Gravity),
            ParticleDragRate = ClampFinite(ParticleDragRate, 0.2f, 20f, d.ParticleDragRate),
            ParticleRadius = ClampFinite(ParticleRadius, 0f, 0.05f, d.ParticleRadius),
            MaxSpeed = ClampFinite(MaxSpeed, 0.5f, 30f, d.MaxSpeed),
            CurlSpeed = ClampFinite(CurlSpeed, 0f, 2f, d.CurlSpeed),
            CurlFrequency = ClampFinite(CurlFrequency, 0.2f, 5f, d.CurlFrequency),
            CurlTimeScale = ClampFinite(CurlTimeScale, 0f, 1f, d.CurlTimeScale),
            NoiseGridResolution = Math.Clamp(NoiseGridResolution, 8, 48),
            WallRestitution = ClampFinite(WallRestitution, 0f, 1f, d.WallRestitution),
            WallFriction = ClampFinite(WallFriction, 0f, 1f, d.WallFriction),
            FloorRestitution = ClampFinite(FloorRestitution, 0f, 1f, d.FloorRestitution),
            FloorFriction = ClampFinite(FloorFriction, 0f, 1f, d.FloorFriction),
            EnableModelCollision = EnableModelCollision,
            ModelRestitution = ClampFinite(ModelRestitution, 0f, 1f, d.ModelRestitution),
            ModelFriction = ClampFinite(ModelFriction, 0f, 1f, d.ModelFriction),
            FixedTimeStep = ClampFinite(FixedTimeStep, 1f / 480f, 1f / 30f, d.FixedTimeStep),
            MaxSubsteps = Math.Clamp(MaxSubsteps, 1, 8),
            Rig = (Rig ?? new RigConfig()).Clamp(),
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
