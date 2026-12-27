using System;
using System.Text.Json.Serialization;

namespace Plenum.Core.Vessel;

/// <summary>
/// Describes the vessel form factor. All lengths are in canonical world units where the glass radius is <see cref="Radius"/>.
/// </summary>
public sealed record VesselSpec
{
    public VesselType Type { get; init; } = VesselType.Sphere;

    public float Radius { get; init; } = 1f;

    /// <summary>Dome only: interior floor height relative to the sphere centre, as a fraction of <see cref="Radius"/>. Floor is at -Radius * ratio.</summary>
    public float FloorOffsetRatio { get; init; } = 0.35f;

    /// <summary>Dome only: cylindrical base height as a fraction of <see cref="Radius"/>.</summary>
    public float BaseHeight { get; init; } = 0.30f;

    /// <summary>Dome only: base plate bevel size as a fraction of <see cref="Radius"/>.</summary>
    public float BaseBevel { get; init; } = 0.04f;

    /// <summary>Dome only: radial overhang of the base plate past the dome chord, as a fraction of <see cref="Radius"/>.</summary>
    public float BaseMargin { get; init; } = 0.04f;

    public void Validate()
    {
        if (!float.IsFinite(Radius) || Radius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(Radius), Radius, "Vessel radius must be finite and positive.");
        }

        if (!float.IsFinite(FloorOffsetRatio) || FloorOffsetRatio <= 0f || FloorOffsetRatio >= 0.9f)
        {
            throw new ArgumentOutOfRangeException(nameof(FloorOffsetRatio), FloorOffsetRatio, "Floor offset ratio must be within (0, 0.9).");
        }

        if (!float.IsFinite(BaseHeight) || BaseHeight < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(BaseHeight), BaseHeight, "Base height must be finite and non-negative.");
        }

        if (!float.IsFinite(BaseBevel) || BaseBevel < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(BaseBevel), BaseBevel, "Base bevel must be finite and non-negative.");
        }

        if (!float.IsFinite(BaseMargin) || BaseMargin < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(BaseMargin), BaseMargin, "Base margin must be finite and non-negative.");
        }
    }

    public VesselEnvelope GetEnvelope()
    {
        Validate();

        if (Type == VesselType.Sphere)
        {
            return new VesselEnvelope(System.Numerics.Vector3.Zero, Radius, false, -Radius);
        }

        float floorY = -Radius * FloorOffsetRatio;
        float centerY = (Radius + floorY) * 0.5f;
        float innerRadius = (Radius - floorY) * 0.5f;
        return new VesselEnvelope(new System.Numerics.Vector3(0f, centerY, 0f), innerRadius, true, floorY);
    }

    [JsonIgnore]
    public float FloorY => Type == VesselType.DomeWithBase ? -Radius * FloorOffsetRatio : -Radius;

    [JsonIgnore]
    public float BaseTopRadius => Type == VesselType.DomeWithBase
        ? MathF.Sqrt(MathF.Max(0f, Radius * Radius - FloorY * FloorY)) + Radius * BaseMargin
        : 0f;
}
