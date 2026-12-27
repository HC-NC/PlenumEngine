using System;
using System.Numerics;

namespace Plenum.Core.Geometry;

/// <summary>Axis-aligned bounding box in canonical world units.</summary>
public readonly record struct Bounds3(Vector3 Min, Vector3 Max)
{
    public static Bounds3 Empty => new(
        new Vector3(float.PositiveInfinity),
        new Vector3(float.NegativeInfinity));

    public bool IsEmpty =>
        Min.X > Max.X || Min.Y > Max.Y || Min.Z > Max.Z ||
        !float.IsFinite(Min.X) || !float.IsFinite(Max.X) ||
        !float.IsFinite(Min.Y) || !float.IsFinite(Max.Y) ||
        !float.IsFinite(Min.Z) || !float.IsFinite(Max.Z);

    public Vector3 Center => (Min + Max) * 0.5f;

    public Vector3 Size => Max - Min;

    /// <summary>Radius of the sphere centred at <see cref="Center"/> that encloses the box.</summary>
    public float BoundingRadius => Size.Length() * 0.5f;

    public Bounds3 Inflate(float amount) =>
        IsEmpty ? this : new Bounds3(Min - new Vector3(amount), Max + new Vector3(amount));

    public bool Intersects(Bounds3 other) =>
        !IsEmpty && !other.IsEmpty &&
        Min.X <= other.Max.X && Max.X >= other.Min.X &&
        Min.Y <= other.Max.Y && Max.Y >= other.Min.Y &&
        Min.Z <= other.Max.Z && Max.Z >= other.Min.Z;

    public Bounds3 Encapsulate(Vector3 point)
    {
        if (IsEmpty)
        {
            return new Bounds3(point, point);
        }

        return new Bounds3(Vector3.Min(Min, point), Vector3.Max(Max, point));
    }

    public Bounds3 Union(Bounds3 other)
    {
        if (IsEmpty)
        {
            return other;
        }

        if (other.IsEmpty)
        {
            return this;
        }

        return new Bounds3(Vector3.Min(Min, other.Min), Vector3.Max(Max, other.Max));
    }

    public Bounds3 Transform(Matrix4x4 matrix)
    {
        if (IsEmpty)
        {
            return Empty;
        }

        Bounds3 result = Empty;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(
                (i & 1) == 0 ? Min.X : Max.X,
                (i & 2) == 0 ? Min.Y : Max.Y,
                (i & 4) == 0 ? Min.Z : Max.Z);
            result = result.Encapsulate(Vector3.Transform(corner, matrix));
        }

        return result;
    }
}
