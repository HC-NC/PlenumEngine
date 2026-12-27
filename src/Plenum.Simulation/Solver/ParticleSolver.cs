using System;
using System.Numerics;
using System.Threading.Tasks;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Vessel;

namespace Plenum.Simulation.Solver;

/// <summary>
/// One fixed-step particle update: fluid drag towards the local fluid velocity, gravity, wall/floor
/// collisions, and a speed clamp. Drag/gravity integration and position advance are SIMD lane-wise.
/// </summary>
public sealed class ParticleSolver
{
    private readonly SimulationConfig _config;
    private readonly VesselSpec _vessel;
    private readonly CurlNoiseField _noise;
    private readonly int _laneWidth;
    private readonly int _chunkSize;

    public ParticleSolver(SimulationConfig config, VesselSpec vessel, CurlNoiseField noise)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(noise);
        config.Validate();
        vessel.Validate();

        _config = config;
        _vessel = vessel;
        _noise = noise;
        _laneWidth = Vector<float>.Count;

        int choice = Math.Max(1, Environment.ProcessorCount);
        int targetChunk = Math.Max(_laneWidth, (config.ParticleCount + choice * 4 - 1) / (choice * 4));
        _chunkSize = (targetChunk + _laneWidth - 1) / _laneWidth * _laneWidth;
    }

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
        float gainScalar = MathF.Min(1f, _config.ParticleDragRate * h);
        float keepScalar = 1f - gainScalar;
        float gravityStep = -_config.Gravity * h;

        Vector<float> vGain = new(gainScalar);
        Vector<float> vKeep = new(keepScalar);
        Vector<float> vGravityY = new(gravityStep);
        Vector<float> vH = new(h);
        Vector<float> vCenterX = new(pose.Position.X);
        Vector<float> vCenterY = new(pose.Position.Y);
        Vector<float> vCenterZ = new(pose.Position.Z);
        Vector<float> vFluidX = new(fluidLinearVelocity.X);
        Vector<float> vFluidY = new(fluidLinearVelocity.Y);
        Vector<float> vFluidZ = new(fluidLinearVelocity.Z);
        Vector<float> vOmegaX = new(fluidAngularVelocity.X);
        Vector<float> vOmegaY = new(fluidAngularVelocity.Y);
        Vector<float> vOmegaZ = new(fluidAngularVelocity.Z);

        int count = field.Count;
        int chunkCount = (count + _chunkSize - 1) / _chunkSize;

        Parallel.For(0, chunkCount, chunkIndex =>
        {
            int start = chunkIndex * _chunkSize;
            int end = Math.Min(count, start + _chunkSize);
            int laneWidth = _laneWidth;
            float[] bufferX = new float[laneWidth];
            float[] bufferY = new float[laneWidth];
            float[] bufferZ = new float[laneWidth];

            int index = start;
            for (; index + laneWidth <= end; index += laneWidth)
            {
                _noise.SampleLane(field.X, field.Y, field.Z, index, laneWidth, bufferX, bufferY, bufferZ);

                Vector<float> curlX = new(bufferX, 0);
                Vector<float> curlY = new(bufferY, 0);
                Vector<float> curlZ = new(bufferZ, 0);

                Vector<float> px = new(field.X, index);
                Vector<float> py = new(field.Y, index);
                Vector<float> pz = new(field.Z, index);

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

                for (int lane = 0; lane < laneWidth; lane++)
                {
                    ResolveParticle(field, index + lane, localPose, vesselVelocity, angularVelocity);
                }
            }

            for (; index < end; index++)
            {
                Vector3 position = new(field.X[index], field.Y[index], field.Z[index]);
                Vector3 curl = _noise.Sample(position);
                Vector3 relative = position - localPose.Position;
                Vector3 swirl = Vector3.Cross(fluidAngularVelocity, relative);
                Vector3 fluid = fluidLinearVelocity + swirl + curl;

                Vector3 velocity = new Vector3(field.Vx[index], field.Vy[index], field.Vz[index]) * keepScalar + fluid * gainScalar;
                velocity.Y += gravityStep;
                position += velocity * h;

                field.X[index] = position.X;
                field.Y[index] = position.Y;
                field.Z[index] = position.Z;
                field.Vx[index] = velocity.X;
                field.Vy[index] = velocity.Y;
                field.Vz[index] = velocity.Z;

                ResolveParticle(field, index, localPose, vesselVelocity, angularVelocity);
            }
        });
    }

    private void ResolveParticle(
        ParticleField field,
        int index,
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
        }

        BoundaryCollider.Resolve(ref position, ref velocity, _vessel, pose, vesselVelocity, angularVelocity, _config);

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
