using System.Numerics;
using System.Text.Json.Serialization;

namespace Plenum.Core.Scene;

/// <summary>Scale * rotation * translation, using System.Numerics row-vector conventions.</summary>
[JsonConverter(typeof(TransformJsonConverter))]
public readonly record struct Transform(Vector3 Translation, Quaternion Rotation, float Scale)
{
    public static Transform Identity => new(Vector3.Zero, Quaternion.Identity, 1f);

    public Matrix4x4 ToMatrix() =>
        Matrix4x4.CreateScale(Scale) *
        Matrix4x4.CreateFromQuaternion(Rotation) *
        Matrix4x4.CreateTranslation(Translation);
}
