using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Plenum.Core.Geometry;

/// <summary>
/// Uniform 3D signed distance field over one or more <see cref="CollisionMesh"/> instances, sampled
/// with O(1) trilinear lookups and central-difference gradients. Distances are negative inside
/// closed surfaces and use angle-weighted pseudonormals for the sign, so open surfaces (single
/// quads) also resolve correctly on both sides.
/// </summary>
public sealed class SignedDistanceField
{
    public const float DefaultCellSize = 0.01f;
    public const float DefaultMargin = 0.08f;
    public const int DefaultMaxNodes = 4_000_000;

    private const float DegenerateNormalSquared = 1e-20f;
    private const float FeatureEpsilon = 1e-4f;

    private readonly float[] _distances;
    private readonly Vector3 _origin;
    private readonly float _cellSize;
    private readonly int _sizeX;
    private readonly int _sizeY;
    private readonly int _sizeZ;
    private readonly float _band;

    private SignedDistanceField(
        float[] distances,
        Vector3 origin,
        float cellSize,
        int sizeX,
        int sizeY,
        int sizeZ,
        float band)
    {
        _distances = distances;
        _origin = origin;
        _cellSize = cellSize;
        _sizeX = sizeX;
        _sizeY = sizeY;
        _sizeZ = sizeZ;
        _band = band;
    }

    public Vector3 Origin => _origin;

    public float CellSize => _cellSize;

    /// <summary>Distances beyond this band are clamped to the band value (no contact possible).</summary>
    public float Band => _band;

    public int SizeX => _sizeX;

    public int SizeY => _sizeY;

    public int SizeZ => _sizeZ;

    public int NodeCount => _distances.Length;

    /// <summary>Raw node distances in X-fastest order (index = (z * SizeY + y) * SizeX + x), for GPU upload.</summary>
    public ReadOnlySpan<float> Distances => _distances;

    /// <summary>
    /// Builds a distance field for the supplied meshes. <paramref name="progress"/> receives
    /// completion percentages in [0, 100] as Z slices finish.
    /// </summary>
    public static SignedDistanceField? Create(
        IReadOnlyList<CollisionMesh>? meshes,
        IProgress<float>? progress = null,
        float preferredCellSize = DefaultCellSize,
        float margin = DefaultMargin,
        int maxNodes = DefaultMaxNodes)
    {
        progress?.Report(0f);
        if (meshes is null || meshes.Count == 0 || maxNodes < 8)
        {
            return null;
        }

        Bounds3 bounds = Bounds3.Empty;
        var sources = new List<Source>(meshes.Count);
        bool anyClosed = false;
        foreach (CollisionMesh? mesh in meshes)
        {
            if (mesh is null || mesh.TriangleCount == 0 || mesh.Bounds.IsEmpty)
            {
                continue;
            }

            bounds = bounds.Union(mesh.Bounds);
            bool closed = IsClosed(mesh);
            anyClosed |= closed;
            sources.Add(new Source(mesh, new TriangleBvh(mesh), BuildPseudonormals(mesh), closed));
        }

        if (sources.Count == 0 || bounds.IsEmpty)
        {
            return null;
        }

        float safeMargin = MathF.Max(margin, 0f);
        float safePreferredCell = MathF.Max(preferredCellSize, 1e-5f);
        Vector3 gridMin = bounds.Min - new Vector3(safeMargin);
        Vector3 gridSize = bounds.Size + new Vector3(safeMargin * 2f);
        float longest = MathF.Max(gridSize.X, MathF.Max(gridSize.Y, gridSize.Z));

        // Keep the grid isotropic: pick one cell size and derive node counts from the extents.
        float cell = safePreferredCell;
        int sizeX;
        int sizeY;
        int sizeZ;
        while (true)
        {
            sizeX = Math.Max(2, (int)MathF.Ceiling(gridSize.X / cell) + 1);
            sizeY = Math.Max(2, (int)MathF.Ceiling(gridSize.Y / cell) + 1);
            sizeZ = Math.Max(2, (int)MathF.Ceiling(gridSize.Z / cell) + 1);
            long total = (long)sizeX * sizeY * sizeZ;
            if (total <= maxNodes)
            {
                break;
            }

            cell = MathF.Max(cell * 1.1f, longest / (MathF.Pow(maxNodes, 1f / 3f) - 1f));
            if (!float.IsFinite(cell) || cell <= 0f)
            {
                return null;
            }
        }

        float band = safeMargin + cell * 2f;
        var distances = new float[sizeX * sizeY * sizeZ];
        Source[] sourceArray = sources.ToArray();

        // Unreached nodes use +infinity as a sentinel so the flood fill can distinguish exterior
        // nodes (reachable from the grid boundary) from enclosed interiors of closed meshes.
        float farValue = anyClosed ? float.PositiveInfinity : band;
        int completedSlices = 0;
        Parallel.For(0, sizeZ, z =>
        {
            float pz = gridMin.Z + z * cell;
            int rowBase = z * sizeY * sizeX;
            for (int y = 0; y < sizeY; y++)
            {
                float py = gridMin.Y + y * cell;
                int sliceBase = rowBase + y * sizeX;
                for (int x = 0; x < sizeX; x++)
                {
                    var point = new Vector3(gridMin.X + x * cell, py, pz);
                    distances[sliceBase + x] = EvaluateDistance(sourceArray, point, band, farValue);
                }
            }

            int done = Interlocked.Increment(ref completedSlices);
            progress?.Report(done * 100f / sizeZ);
        });

        if (anyClosed)
        {
            FloodFillExterior(distances, sizeX, sizeY, sizeZ, band);
        }

        progress?.Report(100f);
        return new SignedDistanceField(distances, gridMin, cell, sizeX, sizeY, sizeZ, band);
    }

    /// <summary>Trilinearly sampled signed distance at <paramref name="point"/>. Returns the band value outside the grid.</summary>
    public float Sample(Vector3 point)
    {
        float gx = (point.X - _origin.X) / _cellSize;
        float gy = (point.Y - _origin.Y) / _cellSize;
        float gz = (point.Z - _origin.Z) / _cellSize;

        if (!(gx >= 0f && gy >= 0f && gz >= 0f &&
              gx <= _sizeX - 1 && gy <= _sizeY - 1 && gz <= _sizeZ - 1))
        {
            return _band;
        }

        int x0 = (int)gx;
        int y0 = (int)gy;
        int z0 = (int)gz;
        if (x0 >= _sizeX - 1)
        {
            x0 = _sizeX - 2;
        }

        if (y0 >= _sizeY - 1)
        {
            y0 = _sizeY - 2;
        }

        if (z0 >= _sizeZ - 1)
        {
            z0 = _sizeZ - 2;
        }

        float tx = gx - x0;
        float ty = gy - y0;
        float tz = gz - z0;

        int rowStride = _sizeX;
        int sliceStride = _sizeX * _sizeY;
        int i000 = z0 * sliceStride + y0 * rowStride + x0;
        int i100 = i000 + 1;
        int i010 = i000 + rowStride;
        int i110 = i010 + 1;
        int i001 = i000 + sliceStride;
        int i101 = i001 + 1;
        int i011 = i001 + rowStride;
        int i111 = i011 + 1;

        float[] d = _distances;
        float c00 = d[i000] + (d[i100] - d[i000]) * tx;
        float c10 = d[i010] + (d[i110] - d[i010]) * tx;
        float c01 = d[i001] + (d[i101] - d[i001]) * tx;
        float c11 = d[i011] + (d[i111] - d[i011]) * tx;
        float c0 = c00 + (c10 - c00) * ty;
        float c1 = c01 + (c11 - c01) * ty;
        return c0 + (c1 - c0) * tz;
    }

    /// <summary>Unit gradient (direction of increasing distance) via central differences, or zero if degenerate.</summary>
    public Vector3 Gradient(Vector3 point)
    {
        float h = _cellSize;
        float dx = Sample(point + new Vector3(h, 0f, 0f)) - Sample(point - new Vector3(h, 0f, 0f));
        float dy = Sample(point + new Vector3(0f, h, 0f)) - Sample(point - new Vector3(0f, h, 0f));
        float dz = Sample(point + new Vector3(0f, 0f, h)) - Sample(point - new Vector3(0f, 0f, h));
        var gradient = new Vector3(dx, dy, dz);
        float lengthSquared = gradient.LengthSquared();
        return lengthSquared > 1e-12f ? gradient / MathF.Sqrt(lengthSquared) : Vector3.Zero;
    }

    private static float EvaluateDistance(Source[] sources, Vector3 point, float band, float farValue)
    {
        float bestDistance = band;
        int bestSource = -1;
        SegmentContact bestContact = default;

        for (int i = 0; i < sources.Length; i++)
        {
            if (!sources[i].Bvh.TryFindClosestContact(point, point, bestDistance, out SegmentContact contact))
            {
                continue;
            }

            if (bestSource >= 0 && contact.Distance >= bestDistance)
            {
                continue;
            }

            bestDistance = contact.Distance;
            bestSource = i;
            bestContact = contact;
        }

        if (bestSource < 0)
        {
            return farValue;
        }

        Source source = sources[bestSource];
        if (!source.Closed)
        {
            // Open sheets have no meaningful inside, so the field stores unsigned distance there:
            // the gradient points away from the sheet on whichever side the particle is on.
            return bestDistance;
        }

        Vector3 pseudonormal = Pseudonormal(source, bestContact.TriangleIndex, bestContact.TrianglePoint);
        float side = Vector3.Dot(point - bestContact.TrianglePoint, pseudonormal);
        return side < 0f ? -bestDistance : bestDistance;
    }

    private static void FloodFillExterior(float[] distances, int sizeX, int sizeY, int sizeZ, float band)
    {
        int sliceStride = sizeX * sizeY;
        int[] stack = new int[Math.Min(distances.Length, 1 << 16)];
        int top = 0;

        void Seed(int index)
        {
            if (distances[index] != float.PositiveInfinity)
            {
                return;
            }

            distances[index] = band;
            if (top == stack.Length)
            {
                Array.Resize(ref stack, stack.Length * 2);
            }

            stack[top++] = index;
        }

        for (int z = 0; z < sizeZ; z++)
        {
            for (int y = 0; y < sizeY; y++)
            {
                int row = z * sliceStride + y * sizeX;
                Seed(row);
                Seed(row + sizeX - 1);
            }

            int lastSlice = z * sliceStride;
            for (int x = 0; x < sizeX; x++)
            {
                Seed(lastSlice + x);
                Seed(lastSlice + (sizeY - 1) * sizeX + x);
            }
        }

        while (top > 0)
        {
            int index = stack[--top];
            int z = index / sliceStride;
            int remainder = index - z * sliceStride;
            int y = remainder / sizeX;
            int x = remainder - y * sizeX;

            if (x > 0) Seed(index - 1);
            if (x < sizeX - 1) Seed(index + 1);
            if (y > 0) Seed(index - sizeX);
            if (y < sizeY - 1) Seed(index + sizeX);
            if (z > 0) Seed(index - sliceStride);
            if (z < sizeZ - 1) Seed(index + sliceStride);
        }

        for (int i = 0; i < distances.Length; i++)
        {
            if (distances[i] == float.PositiveInfinity)
            {
                distances[i] = -band;
            }
        }
    }

    private static bool IsClosed(CollisionMesh mesh)
    {
        ReadOnlySpan<int> indices = mesh.Indices;
        var edgeCounts = new Dictionary<long, int>(mesh.TriangleCount * 2);
        for (int triangle = 0; triangle < mesh.TriangleCount; triangle++)
        {
            int offset = triangle * 3;
            int i0 = indices[offset];
            int i1 = indices[offset + 1];
            int i2 = indices[offset + 2];
            if (i0 == i1 || i1 == i2 || i2 == i0)
            {
                return false;
            }

            IncrementEdge(edgeCounts, i0, i1);
            IncrementEdge(edgeCounts, i1, i2);
            IncrementEdge(edgeCounts, i2, i0);
        }

        foreach (int count in edgeCounts.Values)
        {
            if (count != 2)
            {
                return false;
            }
        }

        return edgeCounts.Count > 0;
    }

    private static void IncrementEdge(Dictionary<long, int> counts, int a, int b)
    {
        int min = Math.Min(a, b);
        int max = Math.Max(a, b);
        long key = ((long)min << 32) | (uint)max;
        counts.TryGetValue(key, out int count);
        counts[key] = count + 1;
    }

    private static Vector3 Pseudonormal(Source source, int triangle, Vector3 trianglePoint)
    {
        CollisionMesh mesh = source.Mesh;
        mesh.GetTriangle(triangle, out Vector3 p0, out Vector3 p1, out Vector3 p2);
        Vector3 rawNormal = Vector3.Cross(p1 - p0, p2 - p0);
        Vector3 faceNormal = rawNormal.LengthSquared() > DegenerateNormalSquared
            ? Vector3.Normalize(rawNormal)
            : Vector3.UnitY;

        Vector3 v0 = p1 - p0;
        Vector3 v1 = p2 - p0;
        Vector3 v2 = trianglePoint - p0;
        float d00 = Vector3.Dot(v0, v0);
        float d01 = Vector3.Dot(v0, v1);
        float d11 = Vector3.Dot(v1, v1);
        float d20 = Vector3.Dot(v2, v0);
        float d21 = Vector3.Dot(v2, v1);
        float denominator = d00 * d11 - d01 * d01;
        if (MathF.Abs(denominator) < DegenerateNormalSquared)
        {
            return faceNormal;
        }

        float v = (d11 * d20 - d01 * d21) / denominator;
        float w = (d00 * d21 - d01 * d20) / denominator;
        float u = 1f - v - w;

        int offset = triangle * 3;
        int i0 = mesh.Indices[offset];
        int i1 = mesh.Indices[offset + 1];
        int i2 = mesh.Indices[offset + 2];
        Vector3[] vertexNormals = source.VertexPseudonormals;

        if (v <= FeatureEpsilon && w <= FeatureEpsilon)
        {
            return SafeNormalize(vertexNormals[i0], faceNormal);
        }

        if (u <= FeatureEpsilon && w <= FeatureEpsilon)
        {
            return SafeNormalize(vertexNormals[i1], faceNormal);
        }

        if (u <= FeatureEpsilon && v <= FeatureEpsilon)
        {
            return SafeNormalize(vertexNormals[i2], faceNormal);
        }

        if (w <= FeatureEpsilon)
        {
            return SafeNormalize(vertexNormals[i0] + vertexNormals[i1], faceNormal);
        }

        if (u <= FeatureEpsilon)
        {
            return SafeNormalize(vertexNormals[i1] + vertexNormals[i2], faceNormal);
        }

        if (v <= FeatureEpsilon)
        {
            return SafeNormalize(vertexNormals[i2] + vertexNormals[i0], faceNormal);
        }

        return faceNormal;
    }

    private static Vector3[] BuildPseudonormals(CollisionMesh mesh)
    {
        var normals = new Vector3[mesh.VertexCount];
        ReadOnlySpan<Vector3> vertices = mesh.Vertices;
        ReadOnlySpan<int> indices = mesh.Indices;
        for (int triangle = 0; triangle < mesh.TriangleCount; triangle++)
        {
            int offset = triangle * 3;
            int i0 = indices[offset];
            int i1 = indices[offset + 1];
            int i2 = indices[offset + 2];
            Vector3 p0 = vertices[i0];
            Vector3 p1 = vertices[i1];
            Vector3 p2 = vertices[i2];
            Vector3 rawNormal = Vector3.Cross(p1 - p0, p2 - p0);
            float normalLengthSquared = rawNormal.LengthSquared();
            if (normalLengthSquared <= DegenerateNormalSquared)
            {
                continue;
            }

            Vector3 unitNormal = rawNormal / MathF.Sqrt(normalLengthSquared);
            normals[i0] += unitNormal * CornerAngle(p1 - p0, p2 - p0);
            normals[i1] += unitNormal * CornerAngle(p2 - p1, p0 - p1);
            normals[i2] += unitNormal * CornerAngle(p0 - p2, p1 - p2);
        }

        for (int i = 0; i < normals.Length; i++)
        {
            normals[i] = SafeNormalize(normals[i], Vector3.UnitY);
        }

        return normals;
    }

    private static float CornerAngle(Vector3 a, Vector3 b)
    {
        float la = a.LengthSquared();
        float lb = b.LengthSquared();
        if (la <= DegenerateNormalSquared || lb <= DegenerateNormalSquared)
        {
            return 0f;
        }

        float cosine = Math.Clamp(Vector3.Dot(a, b) / MathF.Sqrt(la * lb), -1f, 1f);
        return MathF.Acos(cosine);
    }

    private static Vector3 SafeNormalize(Vector3 value, Vector3 fallback)
    {
        float lengthSquared = value.LengthSquared();
        return lengthSquared > DegenerateNormalSquared ? value / MathF.Sqrt(lengthSquared) : fallback;
    }

    private readonly record struct Source(CollisionMesh Mesh, TriangleBvh Bvh, Vector3[] VertexPseudonormals, bool Closed);
}
