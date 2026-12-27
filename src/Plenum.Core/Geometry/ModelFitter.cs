using System;
using System.Numerics;
using Plenum.Core.Vessel;

namespace Plenum.Core.Geometry;

/// <summary>
/// Computes the canonical placement that puts a model's enclosing sphere at <see cref="FillFraction"/>
/// of the vessel's usable interior envelope. Spheres centre the model by volume; the dome with a
/// base stands the model's bounding-box bottom on the base plate.
/// </summary>
public static class ModelFitter
{
    public const float FillFraction = 0.85f;

    public static ModelPlacement Fit(Bounds3 bounds, VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(vessel);

        if (bounds.IsEmpty)
        {
            throw new ArgumentException("Cannot fit an empty bounding box.", nameof(bounds));
        }

        VesselEnvelope envelope = vessel.GetEnvelope();
        float boundingRadius = bounds.BoundingRadius;

        // A degenerate (flat or single-point) model cannot be scaled to fill the envelope.
        if (!float.IsFinite(boundingRadius) || boundingRadius <= 1e-6f)
        {
            return new ModelPlacement(envelope.Center - bounds.Center, 1f);
        }

        float scale = FillFraction * envelope.Radius / boundingRadius;
        if (!envelope.HasFloor)
        {
            Vector3 translation = envelope.Center - bounds.Center * scale;
            return new ModelPlacement(translation, scale);
        }

        // Dome with base: keep the model under the dome top, rest its bottom on the base plate,
        // and centre it on the vessel axis.
        float usableHeight = vessel.Radius - envelope.FloorY;
        float height = bounds.Size.Y;
        if (height > 1e-6f && height * scale > usableHeight)
        {
            scale = usableHeight / height;
        }

        Vector3 scaledCenter = bounds.Center * scale;
        float translationY = envelope.FloorY - bounds.Min.Y * scale;
        var domeTranslation = new Vector3(-scaledCenter.X, translationY, -scaledCenter.Z);
        return new ModelPlacement(domeTranslation, scale);
    }
}
