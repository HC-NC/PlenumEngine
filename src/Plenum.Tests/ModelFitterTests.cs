using System.Numerics;
using Plenum.Core.Geometry;
using Plenum.Core.Vessel;
using Xunit;

namespace Plenum.Tests;

public sealed class ModelFitterTests
{
    [Fact]
    public void Sphere_CentresModelByVolume()
    {
        var vessel = new VesselSpec { Type = VesselType.Sphere, Radius = 1f };
        var bounds = new Bounds3(new Vector3(2f, 5f, -1f), new Vector3(4f, 6.5f, 0.5f));

        ModelPlacement placement = ModelFitter.Fit(bounds, vessel);

        float expectedScale = ModelFitter.FillFraction * vessel.Radius / bounds.BoundingRadius;
        Assert.Equal(expectedScale, placement.UniformScale, 5);
        Vector3 mappedCenter = bounds.Center * placement.UniformScale + placement.Translation;
        Assert.True(mappedCenter.Length() < 1e-5f, $"Sphere placement should centre the model, got {mappedCenter}.");
    }

    [Fact]
    public void DomeWithBase_StandsOnBaseAndCentresOnAxis()
    {
        var vessel = new VesselSpec { Type = VesselType.DomeWithBase, Radius = 1f };
        var bounds = new Bounds3(new Vector3(10f, 20f, 5f), new Vector3(12f, 22.5f, 7f));

        ModelPlacement placement = ModelFitter.Fit(bounds, vessel);

        float bottom = bounds.Min.Y * placement.UniformScale + placement.Translation.Y;
        Assert.Equal(vessel.FloorY, bottom, 5);

        Vector3 mappedCenter = bounds.Center * placement.UniformScale + placement.Translation;
        Assert.Equal(0f, mappedCenter.X, 5);
        Assert.Equal(0f, mappedCenter.Z, 5);

        float top = bounds.Max.Y * placement.UniformScale + placement.Translation.Y;
        Assert.True(top <= vessel.Radius, $"Dome placement should keep the model under the dome top, got {top}.");
        Assert.True(placement.UniformScale > 0f);
    }

    [Fact]
    public void FlatModel_FallsBackToEnvelopeCentre()
    {
        var vessel = new VesselSpec { Type = VesselType.DomeWithBase, Radius = 1f };
        var bounds = new Bounds3(new Vector3(3f, 4f, 5f), new Vector3(3f, 4f, 5f));

        ModelPlacement placement = ModelFitter.Fit(bounds, vessel);

        Assert.Equal(1f, placement.UniformScale);
        Vector3 mapped = bounds.Center + placement.Translation;
        Assert.True(Vector3.Distance(vessel.GetEnvelope().Center, mapped) < 1e-5f);
    }
}
