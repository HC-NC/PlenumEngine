using System;
using System.Collections.Generic;
using System.Diagnostics;
using Plenum.Core.Geometry;
using Plenum.Core.Vessel;
using Plenum.Simulation.Backends;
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
public sealed class ParticleSimulation : IDisposable
{
    private float _accumulator;
    private readonly IParticleBackend _backend;
    private MeshCollisionScene? _meshScene;
    private bool _disposed;

    public ParticleSimulation(
        VesselSpec vessel,
        SimulationConfig config,
        IReadOnlyList<IForceField>? extraFields = null,
        IParticleBackend? backend = null)
        : this(vessel, config, extraFields, backend, validate: true)
    {
    }

    /// <summary>Test constructor that accepts particle counts below the public minimum.</summary>
    internal ParticleSimulation(VesselSpec vessel, SimulationConfig config, bool testSizedField)
        : this(vessel, config, null, null, validate: !testSizedField)
    {
    }

    private ParticleSimulation(
        VesselSpec vessel,
        SimulationConfig config,
        IReadOnlyList<IForceField>? extraFields,
        IParticleBackend? backend,
        bool validate)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();

        Vessel = vessel;
        Rig = new VesselRig(vessel);
        _backend = backend ?? new CpuParticleBackend(extraFields);
        Config = null!;
        Field = null!;
        Noise = null!;
        if (validate)
        {
            Reset(config);
        }
        else
        {
            ResetForTests(config);
        }
    }

    public SimulationBackendStatus BackendStatus => _backend.Status;

    public string? BackendUnavailableReason => _backend.UnavailableReason;

    public VesselSpec Vessel { get; }

    public SimulationConfig Config { get; private set; }

    public VesselRig Rig { get; }

    public ParticleField Field { get; private set; }

    public CurlNoiseField Noise { get; private set; }

    public float SimulationTime { get; private set; }

    /// <summary>CPU milliseconds spent inside the solver during the last <see cref="Advance"/> call.</summary>
    public float LastStepMilliseconds { get; private set; }

    /// <summary>Number of fixed substeps executed during the last <see cref="Advance"/> call.</summary>
    public int LastSubsteps { get; private set; }

    public ParticleSnapshot Snapshot
    {
        get
        {
            if (_backend is IGpuParticleBuffer gpu)
            {
                return new ParticleSnapshot(Field, Rig.Pose, Vessel, gpu.VertexBufferId, gpu.VertexCount);
            }

            return new ParticleSnapshot(Field, Rig.Pose, Vessel);
        }
    }

    /// <summary>Copies authoritative backend state back into <see cref="Field"/> (needed before switching backends or exporting).</summary>
    public void SyncToField() => _backend.SyncToField(Field);

    /// <summary>
    /// Sets the vessel-local collision geometry for imported models (already transformed into vessel space).
    /// Call after construction; <see cref="Reset"/> preserves it.
    /// </summary>
    public void SetCollisionScene(IReadOnlyList<CollisionMesh>? meshes)
    {
        _meshScene = MeshCollisionScene.Create(meshes);
        _backend.SetCollisionScene(_meshScene);
    }

    /// <summary>
    /// Applies collision geometry together with a distance field built off the UI thread. A null
    /// field keeps the swept-BVH fallback.
    /// </summary>
    public void SetCollisionField(IReadOnlyList<CollisionMesh>? meshes, SignedDistanceField? field)
    {
        _meshScene = MeshCollisionScene.CreateWithField(meshes, field);
        _backend.SetCollisionScene(_meshScene);
    }

    /// <summary>Rebuilds particles, curl field, and rig for the supplied configuration (clamped to valid ranges).</summary>
    public void Reset(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        SimulationConfig clamped = config.Clamp();
        clamped.Validate();
        ResetCore(clamped);
    }

    /// <summary>Test hook: resets without clamping the particle count to the public minimum.</summary>
    internal void ResetForTests(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ResetCore(config);
    }

    private void ResetCore(SimulationConfig config)
    {
        Config = config;
        Field = new ParticleField(config.ParticleCount);
        ParticleInitializer.Initialize(Field, config, Vessel);
        Noise = new CurlNoiseField(config, Vessel);
        _backend.Load(Field, config, Vessel, Noise);
        _backend.SetCollisionScene(_meshScene);
        Rig.Reset();
        SimulationTime = 0f;
        _accumulator = 0f;
        LastStepMilliseconds = 0f;
        LastSubsteps = 0;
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
        long stepStart = 0;
        double stepTicks = 0d;
        while (_accumulator >= h && steps < Config.MaxSubsteps)
        {
            if (steps == 0)
            {
                Noise.Rebuild(SimulationTime);
            }

            Rig.Step(h, Config.Rig);
            SimulationTime += h;

            stepStart = Stopwatch.GetTimestamp();
            _backend.Step(
                Field,
                Rig.Pose,
                Rig.LinearVelocity,
                Rig.AngularVelocity,
                Rig.FluidLinearVelocity,
                Rig.FluidAngularVelocity,
                h);
            stepTicks += Stopwatch.GetTimestamp() - stepStart;

            _accumulator -= h;
            steps++;
        }

        LastStepMilliseconds = steps > 0 ? (float)(stepTicks * 1000d / Stopwatch.Frequency) : 0f;
        LastSubsteps = steps;

        // Bound catch-up work: drop excess backlog after a long hitch instead of spiralling.
        if (_accumulator > h)
        {
            _accumulator = h;
        }

        return steps;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _backend.Dispose();
    }
}
