using System;
using System.Collections.Generic;
using System.Numerics;
using Plenum.Core.Vessel;

namespace Plenum.Render.Meshes;

/// <summary>Revolves a (radius, y) profile around the Y axis to produce the dome's solid base plate.</summary>
public static class ProcLathe
{
    public static MeshData CreateBase(VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();

        float radius = vessel.Radius;
        float floorY = vessel.FloorY;
        float thickness = MathF.Max(radius * vessel.BaseHeight, 0.002f);
        float topRadius = vessel.BaseTopRadius;
        float bevel = MathF.Min(radius * vessel.BaseBevel, MathF.Min(thickness * 0.45f, topRadius * 0.45f));
        float bottomY = floorY - thickness;
        float sideTopY = floorY - bevel;
        float sideBottomY = bottomY + bevel;

        var profile = new List<Vector2>
        {
            new(0f, floorY),
            new(topRadius - bevel, floorY),
            new(topRadius, sideTopY),
        };

        if (sideTopY - sideBottomY > 1e-5f)
        {
            profile.Add(new Vector2(topRadius, sideBottomY));
        }

        profile.Add(new Vector2(topRadius - bevel, bottomY));
        profile.Add(new Vector2(0f, bottomY));

        return Revolve(profile, 64);
    }

    public static MeshData Revolve(IReadOnlyList<Vector2> profile, int longitudeSegments)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Count < 2 || longitudeSegments < 3)
        {
            throw new ArgumentException("Lathe requires a profile of at least two points and three longitude segments.");
        }

        var builder = new MeshBuilder();
        float vStep = 1f / (profile.Count - 1);

        for (int k = 0; k < profile.Count - 1; k++)
        {
            Vector2 p0 = profile[k];
            Vector2 p1 = profile[k + 1];
            Vector2 tangent = p1 - p0;
            float length = tangent.Length();
            if (length < 1e-6f)
            {
                continue;
            }

            Vector2 normal2 = new(-tangent.Y / length, tangent.X / length);
            float v0 = k * vStep;
            float v1 = (k + 1) * vStep;

            for (int j = 0; j < longitudeSegments; j++)
            {
                float u0 = (float)j / longitudeSegments;
                float u1 = (float)(j + 1) / longitudeSegments;
                float theta0 = u0 * MathF.PI * 2f;
                float theta1 = u1 * MathF.PI * 2f;

                Vector3 a = Point(p0, normal2, theta0);
                Vector3 b = Point(p0, normal2, theta1);
                Vector3 c = Point(p1, normal2, theta0);
                Vector3 d = Point(p1, normal2, theta1);
                Vector3 na = Normal(p0, normal2, theta0);
                Vector3 nb = Normal(p0, normal2, theta1);
                Vector3 nc = Normal(p1, normal2, theta0);
                Vector3 nd = Normal(p1, normal2, theta1);

                AddVertex(builder, a, na, new Vector2(u0, v0));
                AddVertex(builder, b, nb, new Vector2(u1, v0));
                AddVertex(builder, c, nc, new Vector2(u0, v1));

                AddVertex(builder, b, nb, new Vector2(u1, v0));
                AddVertex(builder, d, nd, new Vector2(u1, v1));
                AddVertex(builder, c, nc, new Vector2(u0, v1));
            }
        }

        return builder.ToMeshData();
    }

    private static Vector3 Point(Vector2 profilePoint, Vector2 normal2, float theta)
    {
        float cos = MathF.Cos(theta);
        float sin = MathF.Sin(theta);
        return new Vector3(profilePoint.X * cos, profilePoint.Y, profilePoint.X * sin);
    }

    private static Vector3 Normal(Vector2 profilePoint, Vector2 normal2, float theta)
    {
        float cos = MathF.Cos(theta);
        float sin = MathF.Sin(theta);
        return Vector3.Normalize(new Vector3(normal2.X * cos, normal2.Y, normal2.X * sin));
    }

    private static void AddVertex(MeshBuilder builder, Vector3 position, Vector3 normal, Vector2 uv) =>
        builder.AddVertex(position, normal, uv);
}
