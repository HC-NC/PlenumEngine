using System;
using System.Numerics;
using Plenum.Core.Geometry;
using Xunit;

namespace Plenum.Tests;

public sealed class TriangleBvhTests
{
    private static readonly Vector3 P0 = new(0f, 0f, 0f);
    private static readonly Vector3 P1 = new(0f, 0f, 1f);
    private static readonly Vector3 P2 = new(1f, 0f, 0f);

    [Fact]
    public void ClosestSegmentTriangle_MatchesAnalyticCases()
    {
        float above = GeometryQueries.ClosestSegmentTriangle(
            new Vector3(0.2f, 0.5f, 0.2f),
            new Vector3(0.2f, 0.5f, 0.2f),
            P0,
            P1,
            P2,
            out Vector3 segAbove,
            out Vector3 triAbove,
            out Vector3 normalAbove);
        Assert.Equal(0.5f, above, 4);
        Assert.Equal(new Vector3(0.2f, 0.5f, 0.2f), segAbove);
        Assert.Equal(new Vector3(0.2f, 0f, 0.2f), triAbove);
        Assert.Equal(new Vector3(0f, 1f, 0f), normalAbove);

        float below = GeometryQueries.ClosestSegmentTriangle(
            new Vector3(0.2f, -0.5f, 0.2f),
            new Vector3(0.2f, -0.5f, 0.2f),
            P0,
            P1,
            P2,
            out _,
            out _,
            out Vector3 normalBelow);
        Assert.Equal(0.5f, below, 4);
        Assert.Equal(new Vector3(0f, -1f, 0f), normalBelow);

        float crossing = GeometryQueries.ClosestSegmentTriangle(
            new Vector3(0.2f, 0.5f, 0.2f),
            new Vector3(0.2f, -0.5f, 0.2f),
            P0,
            P1,
            P2,
            out Vector3 segCross,
            out Vector3 triCross,
            out Vector3 normalCross);
        Assert.Equal(0f, crossing, 5);
        Assert.Equal(new Vector3(0.2f, 0f, 0.2f), segCross);
        Assert.Equal(segCross, triCross);
        Assert.Equal(new Vector3(0f, 1f, 0f), normalCross);

        float vertex = GeometryQueries.ClosestSegmentTriangle(
            new Vector3(-0.5f, 0.25f, -0.5f),
            new Vector3(-0.5f, 0.25f, -0.5f),
            P0,
            P1,
            P2,
            out _,
            out Vector3 triVertex,
            out Vector3 normalVertex);
        Assert.Equal(0.75f, vertex, 4);
        Assert.Equal(Vector3.Zero, triVertex);
        Assert.Equal(Vector3.Normalize(new Vector3(-0.5f, 0.25f, -0.5f)), normalVertex);

        float parallel = GeometryQueries.ClosestSegmentTriangle(
            new Vector3(-1f, 1f, 0.2f),
            new Vector3(1f, 1f, 0.2f),
            P0,
            P1,
            P2,
            out Vector3 segParallel,
            out Vector3 triParallel,
            out Vector3 normalParallel);
        Assert.Equal(1f, parallel, 4);
        Assert.Equal(new Vector3(0f, 1f, 0.2f), segParallel);
        Assert.Equal(new Vector3(0f, 0f, 0.2f), triParallel);
        Assert.Equal(new Vector3(0f, 1f, 0f), normalParallel);
    }

    [Fact]
    public void Bvh_MatchesBruteForceNearestTriangle()
    {
        var rng = new Random(1234);
        const int triangleCount = 180;
        var vertices = new Vector3[triangleCount * 3];
        var indices = new int[triangleCount * 3];
        for (int i = 0; i < triangleCount * 3; i++)
        {
            vertices[i] = new Vector3(
                (float)(rng.NextDouble() * 2d - 1d),
                (float)(rng.NextDouble() * 2d - 1d),
                (float)(rng.NextDouble() * 2d - 1d));
            indices[i] = i;
        }

        var mesh = new CollisionMesh(vertices, indices);
        var bvh = new TriangleBvh(mesh);
        const float maxDistance = 0.5f;

        for (int query = 0; query < 80; query++)
        {
            Vector3 a = new(
                (float)(rng.NextDouble() * 3d - 1.5d),
                (float)(rng.NextDouble() * 3d - 1.5d),
                (float)(rng.NextDouble() * 3d - 1.5d));
            Vector3 b = new(
                (float)(rng.NextDouble() * 3d - 1.5d),
                (float)(rng.NextDouble() * 3d - 1.5d),
                (float)(rng.NextDouble() * 3d - 1.5d));

            float bruteDistance = maxDistance;
            int bruteTriangle = -1;
            for (int triangle = 0; triangle < triangleCount; triangle++)
            {
                mesh.GetTriangle(triangle, out Vector3 p0, out Vector3 p1, out Vector3 p2);
                float distance = GeometryQueries.ClosestSegmentTriangle(a, b, p0, p1, p2, out _, out _, out _);
                if (distance > bruteDistance)
                {
                    continue;
                }

                if (bruteTriangle >= 0 &&
                    (distance > bruteDistance || (distance == bruteDistance && triangle > bruteTriangle)))
                {
                    continue;
                }

                bruteDistance = distance;
                bruteTriangle = triangle;
            }

            bool found = bvh.TryFindClosestContact(a, b, maxDistance, out SegmentContact contact);
            Assert.Equal(bruteTriangle >= 0, found);
            if (bruteTriangle >= 0)
            {
                Assert.Equal(bruteTriangle, contact.TriangleIndex);
                Assert.Equal(bruteDistance, contact.Distance, 5);
            }
        }
    }

    [Fact]
    public void Bvh_RejectsSegmentsBeyondMaxDistance()
    {
        var bvh = new TriangleBvh(TestGeometry.Quad(0f, 1f));
        bool found = bvh.TryFindClosestContact(new Vector3(0f, 5f, 0f), new Vector3(0f, 4f, 0f), 0.25f, out _);
        Assert.False(found);
    }
}
