using System.Numerics;
using Plenum.Simulation.Config;
using Plenum.Simulation.Solver;
using Xunit;

namespace Plenum.Tests;

public sealed class MeshColliderTests
{
    private static readonly SimulationConfig Config = new()
    {
        ParticleRadius = 0.02f,
        ModelRestitution = 0.2f,
        ModelFriction = 0.3f,
    };

    [Fact]
    public void Resolve_StopsSlowParticleOnUpwardFace()
    {
        MeshCollisionScene scene = MeshCollisionScene.Create([TestGeometry.Quad(0f, 1f)])!;
        Vector3 position = new(0f, 0.0195f, 0f);
        Vector3 velocity = new(0f, -0.01f, 0f);

        bool hit = scene.Resolve(new Vector3(0f, 0.02f, 0f), ref position, ref velocity, Config);

        Assert.True(hit);
        Assert.Equal(0.02f, position.Y, 4);
        Assert.Equal(0f, velocity.Y, 4);
    }

    [Fact]
    public void Resolve_BouncesFastParticle()
    {
        MeshCollisionScene scene = MeshCollisionScene.Create([TestGeometry.Quad(0f, 1f)])!;
        Vector3 position = new(0f, 0.0195f, 0f);
        Vector3 velocity = new(0f, -0.5f, 0f);

        scene.Resolve(new Vector3(0f, 0.02f, 0f), ref position, ref velocity, Config);

        Assert.Equal(0.02f, position.Y, 4);
        Assert.Equal(0.1f, velocity.Y, 4);
    }

    [Fact]
    public void Resolve_AppliesFrictionTangentially()
    {
        MeshCollisionScene scene = MeshCollisionScene.Create([TestGeometry.Quad(0f, 1f)])!;
        Vector3 position = new(0f, 0.0195f, 0f);
        Vector3 velocity = new(1f, -0.01f, 0f);

        scene.Resolve(new Vector3(0f, 0.02f, 0f), ref position, ref velocity, Config);

        Assert.Equal(0.02f, position.Y, 4);
        Assert.Equal(0.7f, velocity.X, 4);
        Assert.Equal(0f, velocity.Y, 4);
    }

    [Fact]
    public void Resolve_UndersidePushesDown()
    {
        MeshCollisionScene scene = MeshCollisionScene.Create([TestGeometry.Quad(0f, 1f)])!;
        Vector3 position = new(0f, -0.0195f, 0f);
        Vector3 velocity = new(0f, 0.01f, 0f);

        scene.Resolve(new Vector3(0f, -0.02f, 0f), ref position, ref velocity, Config);

        Assert.Equal(-0.02f, position.Y, 4);
        Assert.True(velocity.Y <= 0f);
    }

    [Fact]
    public void Resolve_PreventsTunnellingThroughThinSurface()
    {
        MeshCollisionScene scene = MeshCollisionScene.Create([TestGeometry.Quad(0f, 1f)])!;
        Vector3 position = new(0f, -0.05f, 0f);
        Vector3 velocity = new(0f, -3f, 0f);

        bool hit = scene.Resolve(new Vector3(0f, 0.05f, 0f), ref position, ref velocity, Config);

        Assert.True(hit);
        Assert.Equal(0.02f, position.Y, 4);
        Assert.True(velocity.Y > 0f);
    }
}
