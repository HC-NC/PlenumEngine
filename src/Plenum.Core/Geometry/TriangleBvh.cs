using System;
using System.Collections.Generic;
using System.Numerics;

namespace Plenum.Core.Geometry;

/// <summary>Closest point of a swept particle segment to a triangle, with a unit normal pointing off the surface.</summary>
public readonly record struct SegmentContact(
    int TriangleIndex,
    float Distance,
    Vector3 SegmentPoint,
    Vector3 TrianglePoint,
    Vector3 Normal);

/// <summary>
/// Bounding-volume hierarchy over a <see cref="CollisionMesh"/> used to find the nearest triangle to a
/// swept particle segment. Traversal is allocation-free and read-only, so it is safe to share across
/// parallel solver chunks.
/// </summary>
public sealed class TriangleBvh
{
    private const int LeafSize = 4;

    private readonly CollisionMesh _mesh;
    private readonly Bounds3[] _nodeBounds;
    private readonly int[] _left;
    private readonly int[] _right;
    private readonly int[] _start;
    private readonly int[] _count;
    private readonly int[] _order;
    private int _nodeCount;

    public TriangleBvh(CollisionMesh mesh)
    {
        _mesh = mesh ?? throw new ArgumentNullException(nameof(mesh));
        int triangleCount = mesh.TriangleCount;
        if (triangleCount == 0)
        {
            _nodeBounds = [];
            _left = [];
            _right = [];
            _start = [];
            _count = [];
            _order = [];
            return;
        }

        int maxNodes = Math.Max(1, triangleCount * 2);
        _nodeBounds = new Bounds3[maxNodes];
        _left = new int[maxNodes];
        _right = new int[maxNodes];
        _start = new int[maxNodes];
        _count = new int[maxNodes];
        _order = new int[triangleCount];

        var triangleBounds = new Bounds3[triangleCount];
        var centroids = new Vector3[triangleCount];
        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            mesh.GetTriangle(triangle, out Vector3 p0, out Vector3 p1, out Vector3 p2);
            triangleBounds[triangle] = new Bounds3(Vector3.Min(p0, Vector3.Min(p1, p2)), Vector3.Max(p0, Vector3.Max(p1, p2)));
            centroids[triangle] = (p0 + p1 + p2) / 3f;
            _order[triangle] = triangle;
        }

        BuildNode(0, triangleCount, triangleBounds, centroids);
    }

    public CollisionMesh Mesh => _mesh;

    public int TriangleCount => _mesh.TriangleCount;

    public int NodeCount => _nodeCount;

    /// <summary>
    /// Finds the triangle closest to segment <paramref name="a"/>-<paramref name="b"/> within
    /// <paramref name="maxDistance"/>. Ties are resolved by the lower triangle index.
    /// </summary>
    public bool TryFindClosestContact(
        Vector3 a,
        Vector3 b,
        float maxDistance,
        out SegmentContact contact)
    {
        contact = default;
        if (_nodeCount == 0 || maxDistance < 0f || !float.IsFinite(maxDistance))
        {
            return false;
        }

        Vector3 min = Vector3.Min(a, b) - new Vector3(maxDistance);
        Vector3 max = Vector3.Max(a, b) + new Vector3(maxDistance);
        var queryBounds = new Bounds3(min, max);

        Span<int> stack = stackalloc int[64];
        int stackTop = 0;
        stack[stackTop++] = 0;

        float bestDistance = maxDistance;
        int bestTriangle = -1;
        Vector3 bestSegmentPoint = default;
        Vector3 bestTrianglePoint = default;
        Vector3 bestNormal = default;

        while (stackTop > 0)
        {
            int node = stack[--stackTop];
            if (!_nodeBounds[node].Intersects(queryBounds))
            {
                continue;
            }

            if (_left[node] < 0)
            {
                int start = _start[node];
                int end = start + _count[node];
                for (int i = start; i < end; i++)
                {
                    int triangle = _order[i];
                    _mesh.GetTriangle(triangle, out Vector3 p0, out Vector3 p1, out Vector3 p2);
                    float distance = GeometryQueries.ClosestSegmentTriangle(
                        a,
                        b,
                        p0,
                        p1,
                        p2,
                        out Vector3 segmentPoint,
                        out Vector3 trianglePoint,
                        out Vector3 normal);

                    if (distance > bestDistance)
                    {
                        continue;
                    }

                    if (bestTriangle >= 0 &&
                        (distance > bestDistance || (distance == bestDistance && triangle > bestTriangle)))
                    {
                        continue;
                    }

                    bestDistance = distance;
                    bestTriangle = triangle;
                    bestSegmentPoint = segmentPoint;
                    bestTrianglePoint = trianglePoint;
                    bestNormal = normal;
                }
            }
            else
            {
                stack[stackTop++] = _left[node];
                stack[stackTop++] = _right[node];
            }
        }

        if (bestTriangle < 0)
        {
            return false;
        }

        contact = new SegmentContact(bestTriangle, bestDistance, bestSegmentPoint, bestTrianglePoint, bestNormal);
        return true;
    }

    private int BuildNode(int start, int count, Bounds3[] triangleBounds, Vector3[] centroids)
    {
        int node = _nodeCount++;
        Bounds3 bounds = Bounds3.Empty;
        for (int i = start; i < start + count; i++)
        {
            bounds = bounds.Union(triangleBounds[_order[i]]);
        }

        _nodeBounds[node] = bounds;
        if (count <= LeafSize)
        {
            _left[node] = -1;
            _right[node] = -1;
            _start[node] = start;
            _count[node] = count;
            return node;
        }

        Vector3 size = bounds.Size;
        int axis = 0;
        if (size.Y > size.X && size.Y >= size.Z)
        {
            axis = 1;
        }
        else if (size.Z > size.X && size.Z > size.Y)
        {
            axis = 2;
        }

        Comparer<int> comparer = axis switch
        {
            1 => Comparer<int>.Create((x, y) =>
            {
                int compare = centroids[x].Y.CompareTo(centroids[y].Y);
                return compare != 0 ? compare : x.CompareTo(y);
            }),
            2 => Comparer<int>.Create((x, y) =>
            {
                int compare = centroids[x].Z.CompareTo(centroids[y].Z);
                return compare != 0 ? compare : x.CompareTo(y);
            }),
            _ => Comparer<int>.Create((x, y) =>
            {
                int compare = centroids[x].X.CompareTo(centroids[y].X);
                return compare != 0 ? compare : x.CompareTo(y);
            }),
        };

        Array.Sort(_order, start, count, comparer);
        int mid = count / 2;
        int left = BuildNode(start, mid, triangleBounds, centroids);
        int right = BuildNode(start + mid, count - mid, triangleBounds, centroids);
        _left[node] = left;
        _right[node] = right;
        _start[node] = 0;
        _count[node] = 0;
        return node;
    }
}
