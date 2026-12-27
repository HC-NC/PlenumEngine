using System;
using System.Globalization;
using System.Numerics;
using Plenum.Core.Geometry;
using Plenum.Core.Vessel;
using Plenum.Render.Compute;
using Plenum.Simulation;
using Plenum.Simulation.Backends;
using Plenum.Simulation.Config;
using Plenum.Simulation.Vessel;

namespace Plenum.App.Workflow;

/// <summary>Diagnostic entry point (<c>--verify-backend</c>) comparing CPU and GPU simulations.</summary>
public static class BackendVerification
{
    private const int Frames = 30;

    public static void Run(SimulationBackendFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        GpuCapabilities capabilities = factory.Capabilities;
        Console.WriteLine(
            string.Format(
                CultureInfo.InvariantCulture,
                "verify-backend: transformFeedbackSupported={0} summary={1}",
                capabilities.TransformFeedbackSupported,
                capabilities.Summary));
        if (!capabilities.TransformFeedbackSupported)
        {
            Console.WriteLine($"verify-backend: reason={capabilities.UnavailableReason}");
            return;
        }

        RunCase("no-mesh", null);
        RunCase("sdf-quad", BuildQuad());
    }

    private static void RunCase(string label, CollisionMesh? mesh)
    {
        var vessel = new VesselSpec { Type = VesselType.Sphere, Radius = 1f };
        var config = new SimulationConfig
        {
            ParticleCount = 20_000,
            Seed = 1337,
            Gravity = 0.35f,
            CurlSpeed = 0.22f,
            FixedTimeStep = 1f / 120f,
            MaxSubsteps = 4,
            ParticleCountLimit = SimulationConfig.MaxGpuParticleCount,
        };

        using var cpuSim = new ParticleSimulation(vessel, config, null, new CpuParticleBackend());
        using var gpuSim = new ParticleSimulation(vessel, config, null, new GpuParticleBackend());
        if (mesh is not null)
        {
            var meshes = new[] { mesh };
            SignedDistanceField? field = SignedDistanceField.Create(meshes);
            cpuSim.SetCollisionField(meshes, field);
            gpuSim.SetCollisionField(meshes, field);
        }

        for (int frame = 0; frame < Frames; frame++)
        {
            cpuSim.Advance(RigInput.Idle, 1f / 60f);
            gpuSim.Advance(RigInput.Idle, 1f / 60f);
        }

        cpuSim.SyncToField();
        gpuSim.SyncToField();

        var cpuField = cpuSim.Field;
        var gpuField = gpuSim.Field;
        float maxPositionDelta = 0f;
        float maxVelocityDelta = 0f;
        double sumPositionDelta = 0d;
        int worstIndex = -1;
        for (int i = 0; i < cpuField.Count; i++)
        {
            float dx = cpuField.X[i] - gpuField.X[i];
            float dy = cpuField.Y[i] - gpuField.Y[i];
            float dz = cpuField.Z[i] - gpuField.Z[i];
            float positionDelta = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            sumPositionDelta += positionDelta;
            if (positionDelta > maxPositionDelta)
            {
                maxPositionDelta = positionDelta;
                worstIndex = i;
            }

            float vx = cpuField.Vx[i] - gpuField.Vx[i];
            float vy = cpuField.Vy[i] - gpuField.Vy[i];
            float vz = cpuField.Vz[i] - gpuField.Vz[i];
            maxVelocityDelta = MathF.Max(maxVelocityDelta, MathF.Sqrt(vx * vx + vy * vy + vz * vz));
        }

        double meanPositionDelta = cpuField.Count > 0 ? sumPositionDelta / cpuField.Count : 0d;
        Console.WriteLine(
            string.Format(
                CultureInfo.InvariantCulture,
                "verify-backend: {0} frames={1} particles={2} maxPosDelta={3:E3} meanPosDelta={4:E3} maxVelDelta={5:E3}",
                label,
                Frames,
                cpuField.Count,
                maxPositionDelta,
                meanPositionDelta,
                maxVelocityDelta));
        if (worstIndex >= 0)
        {
            Console.WriteLine(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "  worst[{0}] CPU=({1:F5},{2:F5},{3:F5}) GPU=({4:F5},{5:F5},{6:F5})",
                    worstIndex,
                    cpuField.X[worstIndex],
                    cpuField.Y[worstIndex],
                    cpuField.Z[worstIndex],
                    gpuField.X[worstIndex],
                    gpuField.Y[worstIndex],
                    gpuField.Z[worstIndex]));
        }
    }

    private static CollisionMesh BuildQuad()
    {
        const float y = 0.05f;
        const float half = 0.3f;
        Vector3[] vertices =
        [
            new(-half, y, -half),
            new(half, y, -half),
            new(half, y, half),
            new(-half, y, half),
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        return new CollisionMesh(vertices, indices);
    }
}
