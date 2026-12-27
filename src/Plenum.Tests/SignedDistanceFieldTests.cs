using System.Numerics;
using Plenum.Core.Geometry;
using Plenum.Simulation.Config;
using Plenum.Simulation.Solver;
using Xunit;

namespace Plenum.Tests;

public sealed class SignedDistanceFieldTests
{
    [Fact]
    public void Sample_OpenQuadReturnsUnsignedDistanceAndAwayGradient()
    {
        SignedDistanceField field = SignedDistanceField.Create([TestGeometry.Quad(0f, 1f)])!;

        Assert.Equal(0.05f, field.Sample(new Vector3(0f, 0.05f, 0f)), 3);
        Assert.Equal(0.05f, field.Sample(new Vector3(0f, -0.05f, 0f)), 3);

        Vector3 above = field.Gradient(new Vector3(0f, 0.01f, 0f));
        Assert.Equal(1f, above.Y, 2);
        Vector3 below = field.Gradient(new Vector3(0f, -0.01f, 0f));
        Assert.Equal(-1f, below.Y, 2);
    }

    [Fact]
    public void Sample_BoxIsSignedInsideAndOutside()
    {
        SignedDistanceField field = SignedDistanceField.Create([TestGeometry.Box(0.5f)])!;

        Assert.InRange(field.Sample(new Vector3(0.55f, 0f, 0f)), 0.04f, 0.06f);
        Assert.InRange(field.Sample(new Vector3(0.45f, 0f, 0f)), -0.06f, -0.04f);
        Assert.True(field.Sample(Vector3.Zero) < 0f, "Box centre should be inside (negative).");
    }

    [Fact]
    public void Resolve_PushesParticleOutOfBoxInterior()
    {
        MeshCollisionScene scene = MeshCollisionScene.Create([TestGeometry.Box(0.5f)])!;
        Assert.NotNull(scene.Field);

        var config = new SimulationConfig
        {
            ParticleRadius = 0.02f,
            ModelRestitution = 0.2f,
            ModelFriction = 0.3f,
        };
        Vector3 position = new(0.49f, 0f, 0f);
        Vector3 velocity = new(-1f, 0f, 0f);

        bool hit = scene.Resolve(new Vector3(0.495f, 0f, 0f), ref position, ref velocity, config);

        Assert.True(hit);
        Assert.True(position.X >= 0.52f - 1e-3f, $"Particle should be pushed outside the box, was x={position.X}.");
        Assert.True(velocity.X >= 0f, $"Velocity should be reflected off the box face, was vx={velocity.X}.");
    }
}
