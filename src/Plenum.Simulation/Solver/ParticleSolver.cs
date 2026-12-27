using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Solver;

/// <summary>
/// One fixed-step particle update: accumulates force fields (gravity, viscous fluid drag, curl
/// turbulence, plus any extra registered fields), integrates velocity and position, then resolves
/// vessel and model collisions and clamps speed. The default built-in force set is evaluated
/// lane-wise with SIMD; the scalar path is the reference implementation over the field list.
/// </summary>
public sealed class ParticleSolver
{
    private readonly SimulationConfig _config;
    private readonly VesselSpec _vessel;
    private readonly CurlNoiseField _noise;
    private readonly IForceField[] _fields;
    private readonly bool _hasExtraFields;
    private readonly int _laneWidth;
    private readonly int _chunkSize;
    private MeshCollisionScene? _meshScene;

    public ParticleSolver(
        SimulationConfig config,
        VesselSpec vessel,
        CurlNoiseField noise,
        MeshCollisionScene? meshScene = null,
        IReadOnlyList<IForceField>? extraFields = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(noise);
        config.ValidateParameters();
        vessel.Validate();

        _config = config;
        _vessel = vessel;
        _noise = noise;
        _meshScene = meshScene;
        _laneWidth = Vector<float>.Count;

        var fields = new List<IForceField>
        {
            GravityField.Instance,
            FluidDragField.Instance,
            new CurlTurbulenceField(noise),
        };
        int builtInCount = fields.Count;
        if (extraFields is not null)
        {
            foreach (IForceField? field in extraFields)
            {
                if (field is not null)
                {
                    fields.Add(field);
                }
            }
        }

        _fields = fields.ToArray();
        _hasExtraFields = _fields.Length > builtInCount;

        int choice = Math.Max(1, Environment.ProcessorCount);
        int targetChunk = Math.Max(_laneWidth, (config.ParticleCount + choice * 4 - 1) / (choice * 4));
        _chunkSize = (targetChunk + _laneWidth - 1) / _laneWidth * _laneWidth;
    }

    /// <summary>Replaces the model collision geometry without disturbing particle state.</summary>
    public void SetCollisionScene(MeshCollisionScene? meshScene) => _meshScene = meshScene;

    public void Step(
        ParticleField field,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity,
        Vector3 fluidLinearVelocity,
        Vector3 fluidAngularVelocity,
        float h)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (h <= 0f || !float.IsFinite(h))
        {
            return;
        }

        VesselPose localPose = pose;
        int count = field.Count;
        int chunkCount = (count + _chunkSize - 1) / _chunkSize;
        bool useSimd = !_hasExtraFields;

        Parallel.For(0, chunkCount, chunkIndex =>
        {
            int start = chunkIndex * _chunkSize;
            int end = Math.Min(count, start + _chunkSize);
            int laneWidth = _laneWidth;
            int index = start;

            if (useSimd)
            {
                float gainScalar = MathF.Min(1f, _config.ParticleDragRate * h);
                float keepScalar = 1f - gainScalar;
                float gravityStep = -_config.Gravity * h;

                Vector<float> vGain = new(gainScalar);
                Vector<float> vKeep = new(keepScalar);
                Vector<float> vGravityY = new(gravityStep);
                Vector<float> vH = new(h);
                Vector<float> vCenterX = new(localPose.Position.X);
                Vector<float> vCenterY = new(localPose.Position.Y);
                Vector<float> vCenterZ = new(localPose.Position.Z);
                Vector<float> vFluidX = new(fluidLinearVelocity.X);
                Vector<float> vFluidY = new(fluidLinearVelocity.Y);
                Vector<float> vFluidZ = new(fluidLinearVelocity.Z);
                Vector<float> vOmegaX = new(fluidAngularVelocity.X);
                Vector<float> vOmegaY = new(fluidAngularVelocity.Y);
                Vector<float> vOmegaZ = new(fluidAngularVelocity.Z);

                float[] bufferX = new float[laneWidth];
                float[] bufferY = new float[laneWidth];
                float[] bufferZ = new float[laneWidth];
                float[] oldX = new float[laneWidth];
                float[] oldY = new float[laneWidth];
                float[] oldZ = new float[laneWidth];

                for (; index + laneWidth <= end; index += laneWidth)
                {
                    _noise.SampleLane(field.X, field.Y, field.Z, index, laneWidth, bufferX, bufferY, bufferZ);

                    Vector<float> curlX = new(bufferX, 0);
                    Vector<float> curlY = new(bufferY, 0);
                    Vector<float> curlZ = new(bufferZ, 0);

                    Vector<float> px = new(field.X, index);
                    Vector<float> py = new(field.Y, index);
                    Vector<float> pz = new(field.Z, index);
                    Vector<float> oldPx = px;
                    Vector<float> oldPy = py;
                    Vector<float> oldPz = pz;

                    Vector<float> rx = px - vCenterX;
                    Vector<float> ry = py - vCenterY;
                    Vector<float> rz = pz - vCenterZ;

                    Vector<float> swirlX = vOmegaY * rz - vOmegaZ * ry;
                    Vector<float> swirlY = vOmegaZ * rx - vOmegaX * rz;
                    Vector<float> swirlZ = vOmegaX * ry - vOmegaY * rx;

                    Vector<float> ux = vFluidX + swirlX + curlX;
                    Vector<float> uy = vFluidY + swirlY + curlY;
                    Vector<float> uz = vFluidZ + swirlZ + curlZ;

                    Vector<float> vx = new(field.Vx, index);
                    Vector<float> vy = new(field.Vy, index);
                    Vector<float> vz = new(field.Vz, index);

                    vx = vx * vKeep + ux * vGain;
                    vy = vy * vKeep + uy * vGain + vGravityY;
                    vz = vz * vKeep + uz * vGain;

                    px += vx * vH;
                    py += vy * vH;
                    pz += vz * vH;

                    px.CopyTo(field.X, index);
                    py.CopyTo(field.Y, index);
                    pz.CopyTo(field.Z, index);
                    vx.CopyTo(field.Vx, index);
                    vy.CopyTo(field.Vy, index);
                    vz.CopyTo(field.Vz, index);
                    oldPx.CopyTo(oldX, 0);
                    oldPy.CopyTo(oldY, 0);
                    oldPz.CopyTo(oldZ, 0);

                    for (int lane = 0; lane < laneWidth; lane++)
                    {
                        ResolveParticle(
                            field,
                            index + lane,
                            new Vector3(oldX[lane], oldY[lane], oldZ[lane]),
                            localPose,
                            vesselVelocity,
                            angularVelocity);
                    }
                }
            }

            for (; index < end; index++)
            {
                StepScalarParticle(
                    field,
                    index,
                    localPose,
                    vesselVelocity,
                    angularVelocity,
                    fluidLinearVelocity,
                    fluidAngularVelocity,
                    h);
            }
        });
    }

    private void StepScalarParticle(
        ParticleField field,
        int index,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity,
        Vector3 fluidLinearVelocity,
        Vector3 fluidAngularVelocity,
        float h)
    {
        Vector3 position = new(field.X[index], field.Y[index], field.Z[index]);
        Vector3 velocity = new(field.Vx[index], field.Vy[index], field.Vz[index]);
        Vector3 previousPosition = position;

        var context = new ForceContext(
            position,
            velocity,
            pose,
            fluidLinearVelocity,
            fluidAngularVelocity,
            _config);
        Vector3 acceleration = Vector3.Zero;
        for (int fieldIndex = 0; fieldIndex < _fields.Length; fieldIndex++)
        {
            _fields[fieldIndex].Accumulate(ref acceleration, in context);
        }

        velocity += acceleration * h;
        position += velocity * h;

        field.X[index] = position.X;
        field.Y[index] = position.Y;
        field.Z[index] = position.Z;
        field.Vx[index] = velocity.X;
        field.Vy[index] = velocity.Y;
        field.Vz[index] = velocity.Z;

        ResolveParticle(field, index, previousPosition, pose, vesselVelocity, angularVelocity);
    }

    private void ResolveParticle(
        ParticleField field,
        int index,
        Vector3 previousPosition,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity)
    {
        var position = new Vector3(field.X[index], field.Y[index], field.Z[index]);
        var velocity = new Vector3(field.Vx[index], field.Vy[index], field.Vz[index]);

        if (!IsFinite(position) || !IsFinite(velocity))
        {
            position = new Vector3(0f, _vessel.FloorY + 0.05f, 0f);
            velocity = Vector3.Zero;
            previousPosition = position;
        }

        BoundaryCollider.Resolve(
            ref position,
            ref velocity,
            previousPosition,
            _vessel,
            pose,
            vesselVelocity,
            angularVelocity,
            _meshScene,
            _config);

        if (!IsFinite(position) || !IsFinite(velocity))
        {
            position = new Vector3(0f, _vessel.FloorY + 0.05f, 0f);
            velocity = Vector3.Zero;
        }

        float speedSquared = velocity.LengthSquared();
        float maxSpeed = _config.MaxSpeed;
        if (speedSquared > maxSpeed * maxSpeed)
        {
            velocity *= maxSpeed / MathF.Sqrt(speedSquared);
        }

        field.X[index] = position.X;
        field.Y[index] = position.Y;
        field.Z[index] = position.Z;
        field.Vx[index] = velocity.X;
        field.Vy[index] = velocity.Y;
        field.Vz[index] = velocity.Z;
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
