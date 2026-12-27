using System;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Solver;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation;

/// <summary>
/// Owns the particle field, vessel rig, curl field, and solver for one vessel form factor.
/// Call <see cref="Advance"/> once per rendered frame with the frame's pointer input.
/// </summary>
public sealed class ParticleSimulation
{
    private float _accumulator;
    private ParticleSolver _solver;

    public ParticleSimulation(VesselSpec vessel, SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();

        Vessel = vessel;
        Rig = new VesselRig(vessel);
        Config = null!;
        Field = null!;
        Noise = null!;
        _solver = null!;
        Reset(config);
    }

    public VesselSpec Vessel { get; }

    public SimulationConfig Config { get; private set; }

    public VesselRig Rig { get; }

    public ParticleField Field { get; private set; }

    public CurlNoiseField Noise { get; private set; }

    public float SimulationTime { get; private set; }

    public ParticleSnapshot Snapshot => new(Field, Rig.Pose, Vessel);

    /// <summary>Rebuilds particles, curl field, and rig for the supplied configuration (clamped to valid ranges).</summary>
    public void Reset(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        SimulationConfig clamped = config.Clamp();
        clamped.Validate();

        Config = clamped;
        Field = new ParticleField(clamped.ParticleCount);
        ParticleInitializer.Initialize(Field, clamped, Vessel);
        Noise = new CurlNoiseField(clamped, Vessel);
        _solver = new ParticleSolver(clamped, Vessel, Noise);
        Rig.Reset();
        SimulationTime = 0f;
        _accumulator = 0f;
        Noise.Rebuild(0f);
    }

    /// <summary>Updates rig tuning (swirl gain, grip sensitivity) without disturbing particle state.</summary>
    public void UpdateRig(RigConfig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);

        SimulationConfig updated = Config with { Rig = rig.Clamp() };
        updated.Validate();
        Config = updated;
    }

    /// <summary>
    /// Samples pointer input, runs as many fixed substeps as the frame budget allows, and returns the substep count.
    /// </summary>
    public int Advance(in RigInput input, float frameDeltaSeconds)
    {
        float frameDt = float.IsFinite(frameDeltaSeconds) ? Math.Clamp(frameDeltaSeconds, 0f, 0.25f) : 0f;
        Rig.BeginFrame(in input, frameDt, Config.Rig);
        _accumulator += frameDt;

        float h = Config.FixedTimeStep;
        int steps = 0;
        while (_accumulator >= h && steps < Config.MaxSubsteps)
        {
            if (steps == 0)
            {
                Noise.Rebuild(SimulationTime);
            }

            Rig.Step(h, Config.Rig);
            SimulationTime += h;

            _solver.Step(
                Field,
                Rig.Pose,
                Rig.LinearVelocity,
                Rig.AngularVelocity,
                Rig.FluidLinearVelocity,
                Rig.FluidAngularVelocity,
                h);

            _accumulator -= h;
            steps++;
        }

        // Bound catch-up work: drop excess backlog after a long hitch instead of spiralling.
        if (_accumulator > h)
        {
            _accumulator = h;
        }

        return steps;
    }
}
