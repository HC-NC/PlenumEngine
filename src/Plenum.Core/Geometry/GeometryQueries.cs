using System;
using System.Numerics;

namespace Plenum.Core.Geometry;

/// <summary>Exact closest-point queries between segments and triangles used by particle collision.</summary>
public static class GeometryQueries
{
    private const float Epsilon = 1e-7f;
    private const float DegenerateNormalSquared = 1e-20f;

    /// <summary>
    /// Finds the closest pair of points between segment <paramref name="a"/>-<paramref name="b"/> and the
    /// triangle <paramref name="p0"/><paramref name="p1"/><paramref name="p2"/>. The returned normal is unit
    /// length and points from the triangle toward the segment; when the segment touches or crosses the
    /// triangle it is the triangle plane normal oriented toward the segment's start point.
    /// </summary>
    public static float ClosestSegmentTriangle(
        Vector3 a,
        Vector3 b,
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        out Vector3 segmentPoint,
        out Vector3 trianglePoint,
        out Vector3 normal)
    {
        Vector3 rawNormal = Vector3.Cross(p1 - p0, p2 - p0);
        float normalLengthSquared = rawNormal.LengthSquared();
        if (!float.IsFinite(normalLengthSquared) || normalLengthSquared < DegenerateNormalSquared)
        {
            return ClosestSegmentDegenerateTriangle(a, b, p0, p1, p2, out segmentPoint, out trianglePoint, out normal);
        }

        Vector3 unitNormal = rawNormal / MathF.Sqrt(normalLengthSquared);
        float da = Vector3.Dot(a - p0, unitNormal);
        float db = Vector3.Dot(b - p0, unitNormal);

        float bestDistance = float.PositiveInfinity;
        Vector3 bestSegmentPoint = a;
        Vector3 bestTrianglePoint = p0;

        // Interior of the triangle: project both endpoints onto the plane and clip the projected
        // segment against the triangle's three edge half-planes.
        Vector3 projectedA = a - unitNormal * da;
        Vector3 projectedB = b - unitNormal * db;
        if (TryClipProjectedSegment(projectedA, projectedB, p0, p1, p2, unitNormal, out float tMin, out float tMax))
        {
            float deltaD = db - da;
            float t = MathF.Abs(deltaD) > Epsilon ? -da / deltaD : 0f;
            t = Math.Clamp(t, tMin, tMax);
            float signedDistance = da + deltaD * t;
            float distance = MathF.Abs(signedDistance);
            Vector3 projected = projectedA + (projectedB - projectedA) * t;
            bestDistance = distance;
            bestSegmentPoint = a + (b - a) * t;
            bestTrianglePoint = projected;
        }

        // Boundary of the triangle: closest points on the three edges.
        Vector3[] edges = [p0, p1, p2];
        for (int i = 0; i < 3; i++)
        {
            Vector3 e0 = edges[i];
            Vector3 e1 = edges[(i + 1) % 3];
            float edgeDistance = ClosestSegmentSegment(a, b, e0, e1, out Vector3 segPoint, out Vector3 edgePoint);
            if (edgeDistance < bestDistance)
            {
                bestDistance = edgeDistance;
                bestSegmentPoint = segPoint;
                bestTrianglePoint = edgePoint;
            }
        }

        segmentPoint = bestSegmentPoint;
        trianglePoint = bestTrianglePoint;
        if (bestDistance > Epsilon)
        {
            normal = (bestSegmentPoint - bestTrianglePoint) / bestDistance;
        }
        else
        {
            normal = OrientPlaneNormal(unitNormal, da, db);
        }

        return bestDistance;
    }

    private static bool TryClipProjectedSegment(
        Vector3 projectedA,
        Vector3 projectedB,
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        Vector3 unitNormal,
        out float tMin,
        out float tMax)
    {
        tMin = 0f;
        tMax = 1f;
        Vector3 delta = projectedB - projectedA;
        ReadOnlySpan<Vector3> edges = [p0, p1, p2];
        for (int i = 0; i < 3; i++)
        {
            Vector3 edgeStart = edges[i];
            Vector3 edge = edges[(i + 1) % 3] - edgeStart;
            float s0 = Vector3.Dot(Vector3.Cross(edge, projectedA - edgeStart), unitNormal);
            float s1 = Vector3.Dot(Vector3.Cross(edge, projectedB - edgeStart), unitNormal);
            float ds = s1 - s0;
            if (MathF.Abs(ds) <= Epsilon)
            {
                if (s0 < -Epsilon)
                {
                    return false;
                }

                continue;
            }

            float t = -s0 / ds;
            if (ds > 0f)
            {
                if (t > tMin)
                {
                    tMin = t;
                }
            }
            else if (t < tMax)
            {
                tMax = t;
            }

            if (tMin > tMax)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 OrientPlaneNormal(Vector3 unitNormal, float da, float db)
    {
        if (da > Epsilon)
        {
            return unitNormal;
        }

        if (da < -Epsilon)
        {
            return -unitNormal;
        }

        if (db > Epsilon)
        {
            return unitNormal;
        }

        if (db < -Epsilon)
        {
            return -unitNormal;
        }

        return unitNormal;
    }

    private static float ClosestSegmentDegenerateTriangle(
        Vector3 a,
        Vector3 b,
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        out Vector3 segmentPoint,
        out Vector3 trianglePoint,
        out Vector3 normal)
    {
        float best = ClosestSegmentSegment(a, b, p0, p1, out segmentPoint, out trianglePoint);
        float d12 = ClosestSegmentSegment(a, b, p1, p2, out Vector3 s12, out Vector3 e12);
        if (d12 < best)
        {
            best = d12;
            segmentPoint = s12;
            trianglePoint = e12;
        }

        float d20 = ClosestSegmentSegment(a, b, p2, p0, out Vector3 s20, out Vector3 e20);
        if (d20 < best)
        {
            best = d20;
            segmentPoint = s20;
            trianglePoint = e20;
        }

        if (best > Epsilon)
        {
            normal = (segmentPoint - trianglePoint) / best;
        }
        else
        {
            normal = (b - a).LengthSquared() > Epsilon ? -(b - a) : Vector3.UnitY;
            if (normal.LengthSquared() > Epsilon)
            {
                normal = Vector3.Normalize(normal);
            }
        }

        return best;
    }

    /// <summary>Closest points between segments <paramref name="a"/>-<paramref name="b"/> and <paramref name="c"/>-<paramref name="d"/>.</summary>
    public static float ClosestSegmentSegment(
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d,
        out Vector3 pointOnFirst,
        out Vector3 pointOnSecond)
    {
        Vector3 d1 = b - a;
        Vector3 d2 = d - c;
        Vector3 r = a - c;
        float aDot = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);

        float s;
        float t;
        if (aDot <= Epsilon && e <= Epsilon)
        {
            s = 0f;
            t = 0f;
        }
        else if (aDot <= Epsilon)
        {
            s = 0f;
            t = Math.Clamp(f / e, 0f, 1f);
        }
        else
        {
            float cDot = Vector3.Dot(d1, r);
            if (e <= Epsilon)
            {
                t = 0f;
                s = Math.Clamp(-cDot / aDot, 0f, 1f);
            }
            else
            {
                float bDot = Vector3.Dot(d1, d2);
                float denominator = aDot * e - bDot * bDot;
                s = MathF.Abs(denominator) > Epsilon
                    ? Math.Clamp((bDot * f - cDot * e) / denominator, 0f, 1f)
                    : 0f;
                t = (bDot * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Math.Clamp(-cDot / aDot, 0f, 1f);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Math.Clamp((bDot - cDot) / aDot, 0f, 1f);
                }
            }
        }

        pointOnFirst = a + d1 * s;
        pointOnSecond = c + d2 * t;
        return Vector3.Distance(pointOnFirst, pointOnSecond);
    }
}
