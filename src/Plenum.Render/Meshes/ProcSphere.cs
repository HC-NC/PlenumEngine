using System;
using System.Numerics;

namespace Plenum.Render.Meshes;

/// <summary>UV sphere, optionally trimmed by a horizontal plane, emitted as an unindexed triangle list with outward winding.</summary>
public static class ProcSphere
{
    public static MeshData CreateFull(float radius, int longitudeSegments = 64, int latitudeSegments = 32) =>
        CreateFromMinY(radius, -radius, longitudeSegments, latitudeSegments);

    public static MeshData CreateFromMinY(float radius, float minY, int longitudeSegments = 64, int latitudeSegments = 32)
    {
        if (radius <= 0f || !float.IsFinite(radius))
        {
            throw new ArgumentOutOfRangeException(nameof(radius));
        }

        if (longitudeSegments < 3 || latitudeSegments < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(longitudeSegments));
        }

        float startLatitude = MathF.Asin(Math.Clamp(minY / radius, -1f, 1f));
        const float EndLatitude = MathF.PI * 0.5f;
        float latitudeStep = (EndLatitude - startLatitude) / latitudeSegments;
        var builder = new MeshBuilder();

        for (int i = 0; i < latitudeSegments; i++)
        {
            float t0 = (float)i / latitudeSegments;
            float t1 = (float)(i + 1) / latitudeSegments;
            float latitude0 = startLatitude + latitudeStep * i;
            float latitude1 = latitude0 + latitudeStep;

            for (int j = 0; j < longitudeSegments; j++)
            {
                float u0 = (float)j / longitudeSegments;
                float u1 = (float)(j + 1) / longitudeSegments;
                float theta0 = u0 * MathF.PI * 2f;
                float theta1 = u1 * MathF.PI * 2f;

                Vector3 a = Point(radius, latitude0, theta0);
                Vector3 b = Point(radius, latitude0, theta1);
                Vector3 c = Point(radius, latitude1, theta0);
                Vector3 d = Point(radius, latitude1, theta1);

                AddVertex(builder, a, new Vector2(u0, t0));
                AddVertex(builder, c, new Vector2(u0, t1));
                AddVertex(builder, b, new Vector2(u1, t0));

                AddVertex(builder, b, new Vector2(u1, t0));
                AddVertex(builder, c, new Vector2(u0, t1));
                AddVertex(builder, d, new Vector2(u1, t1));
            }
        }

        return builder.ToMeshData();
    }

    private static Vector3 Point(float radius, float latitude, float theta)
    {
        float cosLatitude = MathF.Cos(latitude);
        return new Vector3(
            radius * cosLatitude * MathF.Cos(theta),
            radius * MathF.Sin(latitude),
            radius * cosLatitude * MathF.Sin(theta));
    }

    private static void AddVertex(MeshBuilder builder, Vector3 position, Vector2 uv)
    {
        builder.AddVertex(position, Vector3.Normalize(position), uv);
    }
}
