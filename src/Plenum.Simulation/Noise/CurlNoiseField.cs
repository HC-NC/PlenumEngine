using System;
using System.Numerics;
using System.Threading.Tasks;
using Plenum.Core.Vessel;
using Plenum.Simulation.Config;

namespace Plenum.Simulation.Noise;

/// <summary>
/// Divergence-free convection velocity field sampled from a vector potential of 4D gradient noise.
/// Values live on a regular grid over [-1.2R, 1.2R]^3 and are trilinearly interpolated per particle.
/// The raw field is normalised to a fixed RMS of 1, then scaled by <see cref="SimulationConfig.CurlSpeed"/>.
/// </summary>
public sealed class CurlNoiseField
{
    private const float ExtentFactor = 1.2f;

    private static readonly Vector3 OffsetA = Vector3.Zero;
    private static readonly Vector3 OffsetB = new(31.4f, 17.7f, -23.1f);
    private static readonly Vector3 OffsetC = new(-11.9f, 43.2f, 7.6f);
    private const float TimeOffsetA = 0f;
    private const float TimeOffsetB = 19.3f;
    private const float TimeOffsetC = -37.1f;

    private readonly int _resolution;
    private readonly float _frequency;
    private readonly float _timeScale;
    private readonly float _curlSpeed;
    private readonly float _gridMin;
    private readonly float _cellSize;

    private float _calibrationRms;

    public CurlNoiseField(SimulationConfig config, VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(vessel);
        config.ValidateParameters();
        vessel.Validate();

        _resolution = config.NoiseGridResolution;
        _frequency = config.CurlFrequency;
        _timeScale = config.CurlTimeScale;
        _curlSpeed = config.CurlSpeed;
        _gridMin = -ExtentFactor * vessel.Radius;

        int nodes = _resolution * _resolution * _resolution;
        Ux = new float[nodes];
        Uy = new float[nodes];
        Uz = new float[nodes];

        float extent = 2f * ExtentFactor * vessel.Radius;
        _cellSize = extent / (_resolution - 1);
    }

    public int Resolution => _resolution;

    public int NodeCount => _resolution * _resolution * _resolution;

    public float CalibrationRms => _calibrationRms;

    /// <summary>World-space coordinate of grid node (0, 0, 0).</summary>
    public float GridMin => _gridMin;

    /// <summary>World-space spacing between adjacent grid nodes.</summary>
    public float CellSize => _cellSize;

    /// <summary>Incremented every time <see cref="Rebuild"/> runs so backends can detect stale grids.</summary>
    public int Version { get; private set; }

    /// <summary>Read-only X components of the velocity grid, X-fastest node order.</summary>
    public ReadOnlySpan<float> GridUx => Ux;

    /// <summary>Read-only Y components of the velocity grid, X-fastest node order.</summary>
    public ReadOnlySpan<float> GridUy => Uy;

    /// <summary>Read-only Z components of the velocity grid, X-fastest node order.</summary>
    public ReadOnlySpan<float> GridUz => Uz;

    internal float[] Ux { get; }

    internal float[] Uy { get; }

    internal float[] Uz { get; }

    /// <summary>Rebuilds the grid for simulation time <paramref name="timeSeconds"/>.</summary>
    public void Rebuild(float timeSeconds)
    {
        Version++;
        if (_curlSpeed <= 0f)
        {
            Array.Clear(Ux);
            Array.Clear(Uy);
            Array.Clear(Uz);
            return;
        }

        int resolution = _resolution;
        int nodes = Ux.Length;
        float gridMin = _gridMin;
        float cell = _cellSize;
        float time = timeSeconds * _timeScale;
        float[] ux = Ux;
        float[] uy = Uy;
        float[] uz = Uz;

        Parallel.For(0, nodes, index =>
        {
            int i = index % resolution;
            int rem = index / resolution;
            int j = rem % resolution;
            int k = rem / resolution;

            var position = new Vector3(gridMin + i * cell, gridMin + j * cell, gridMin + k * cell);
            Vector3 raw = EvaluateRawCurl(position, time);
            ux[index] = raw.X;
            uy[index] = raw.Y;
            uz[index] = raw.Z;
        });

        if (_calibrationRms <= 0f)
        {
            double sumSquares = 0d;
            for (int index = 0; index < nodes; index++)
            {
                double x = ux[index];
                double y = uy[index];
                double z = uz[index];
                sumSquares += x * x + y * y + z * z;
            }

            float rms = (float)Math.Sqrt(sumSquares / nodes);
            _calibrationRms = rms > 1e-8f ? rms : 0f;
        }

        float scale = _calibrationRms > 0f ? _curlSpeed / _calibrationRms : 0f;
        if (scale <= 0f)
        {
            Array.Clear(Ux);
            Array.Clear(Uy);
            Array.Clear(Uz);
            return;
        }

        Parallel.For(0, nodes, index =>
        {
            ux[index] *= scale;
            uy[index] *= scale;
            uz[index] *= scale;
        });
    }

    public Vector3 Sample(Vector3 worldPosition) => SampleGrid(worldPosition);

    /// <summary>Trilinear gather for a lane-sized span of particle positions.</summary>
    internal void SampleLane(
        float[] xs,
        float[] ys,
        float[] zs,
        int start,
        int lanes,
        Span<float> outX,
        Span<float> outY,
        Span<float> outZ)
    {
        for (int lane = 0; lane < lanes; lane++)
        {
            int index = start + lane;
            Vector3 value = SampleGrid(new Vector3(xs[index], ys[index], zs[index]));
            outX[lane] = value.X;
            outY[lane] = value.Y;
            outZ[lane] = value.Z;
        }
    }

    private Vector3 SampleGrid(Vector3 position)
    {
        int resolution = _resolution;
        float gx = (position.X - _gridMin) / _cellSize;
        float gy = (position.Y - _gridMin) / _cellSize;
        float gz = (position.Z - _gridMin) / _cellSize;

        float clampedX = Math.Clamp(gx, 0f, resolution - 1.0001f);
        float clampedY = Math.Clamp(gy, 0f, resolution - 1.0001f);
        float clampedZ = Math.Clamp(gz, 0f, resolution - 1.0001f);

        int i0 = (int)clampedX;
        int j0 = (int)clampedY;
        int k0 = (int)clampedZ;
        if (i0 >= resolution - 1) i0 = resolution - 2;
        if (j0 >= resolution - 1) j0 = resolution - 2;
        if (k0 >= resolution - 1) k0 = resolution - 2;

        float fx = clampedX - i0;
        float fy = clampedY - j0;
        float fz = clampedZ - k0;

        int i1 = i0 + 1;
        int j1 = j0 + 1;
        int k1 = k0 + 1;

        int row00 = j0 * resolution;
        int row10 = j1 * resolution;
        int z0 = k0 * resolution * resolution;
        int z1 = k1 * resolution * resolution;

        int idx000 = z0 + row00 + i0;
        int idx100 = z0 + row00 + i1;
        int idx010 = z0 + row10 + i0;
        int idx110 = z0 + row10 + i1;
        int idx001 = z1 + row00 + i0;
        int idx101 = z1 + row00 + i1;
        int idx011 = z1 + row10 + i0;
        int idx111 = z1 + row10 + i1;

        return new Vector3(
            SampleComponent(Ux, idx000, idx100, idx010, idx110, idx001, idx101, idx011, idx111, fx, fy, fz),
            SampleComponent(Uy, idx000, idx100, idx010, idx110, idx001, idx101, idx011, idx111, fx, fy, fz),
            SampleComponent(Uz, idx000, idx100, idx010, idx110, idx001, idx101, idx011, idx111, fx, fy, fz));
    }

    private static float SampleComponent(
        float[] grid,
        int i000,
        int i100,
        int i010,
        int i110,
        int i001,
        int i101,
        int i011,
        int i111,
        float fx,
        float fy,
        float fz)
    {
        float c00 = grid[i000] + (grid[i100] - grid[i000]) * fx;
        float c10 = grid[i010] + (grid[i110] - grid[i010]) * fx;
        float c01 = grid[i001] + (grid[i101] - grid[i001]) * fx;
        float c11 = grid[i011] + (grid[i111] - grid[i011]) * fx;

        float c0 = c00 + (c10 - c00) * fy;
        float c1 = c01 + (c11 - c01) * fy;
        return c0 + (c1 - c0) * fz;
    }

    private Vector3 EvaluateRawCurl(Vector3 position, float time)
    {
        float epsilon = 0.5f / _frequency;
        Vector3 dx = new(epsilon, 0f, 0f);
        Vector3 dy = new(0f, epsilon, 0f);
        Vector3 dz = new(0f, 0f, epsilon);
        float inverseTwoEpsilon = 1f / (2f * epsilon);

        // Psi = (A, B, C); curl Psi = (dC/dy - dB/dz, dA/dz - dC/dx, dB/dx - dA/dy).
        float curlX = (PsiC(position + dy, time) - PsiC(position - dy, time) - PsiB(position + dz, time) + PsiB(position - dz, time)) * inverseTwoEpsilon;
        float curlY = (PsiA(position + dz, time) - PsiA(position - dz, time) - PsiC(position + dx, time) + PsiC(position - dx, time)) * inverseTwoEpsilon;
        float curlZ = (PsiB(position + dx, time) - PsiB(position - dx, time) - PsiA(position + dy, time) + PsiA(position - dy, time)) * inverseTwoEpsilon;
        return new Vector3(curlX, curlY, curlZ);
    }

    private float PsiA(Vector3 position, float time) =>
        GradientNoise4D.Noise(position.X * _frequency, position.Y * _frequency, position.Z * _frequency, time + TimeOffsetA);

    private float PsiB(Vector3 position, float time)
    {
        float x = (position.X + OffsetB.X) * _frequency;
        float y = (position.Y + OffsetB.Y) * _frequency;
        float z = (position.Z + OffsetB.Z) * _frequency;
        return GradientNoise4D.Noise(x, y, z, time + TimeOffsetB);
    }

    private float PsiC(Vector3 position, float time)
    {
        float x = (position.X + OffsetC.X) * _frequency;
        float y = (position.Y + OffsetC.Y) * _frequency;
        float z = (position.Z + OffsetC.Z) * _frequency;
        return GradientNoise4D.Noise(x, y, z, time + TimeOffsetC);
    }
}
