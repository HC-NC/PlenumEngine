using System;
using System.Numerics;
using Plenum.Core.Vessel;

namespace Plenum.Core.Geometry;

/// <summary>
/// Computes the canonical placement that puts a model's enclosing sphere at <see cref="FillFraction"/>
/// of the vessel's usable interior envelope.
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
        Vector3 translation = envelope.Center - bounds.Center * scale;
        return new ModelPlacement(translation, scale);
    }
}
