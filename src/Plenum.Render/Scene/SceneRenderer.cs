using System;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Render.Camera;
using Plenum.Render.Gl;
using Plenum.Render.Lighting;
using Plenum.Render.Meshes;
using Plenum.Render.Passes;
using Plenum.Render.Shaders;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Vessel;
using Raylib_cs;

namespace Plenum.Render.Scene;

/// <summary>
/// Renders the sky, vessel base plate, glass shell, bloom, and composite output.
/// Call inside Raylib BeginDrawing/EndDrawing.
/// </summary>
public sealed class SceneRenderer : IDisposable
{
    private readonly RenderSettings _settings;
    private readonly ShaderProgram _skyShader;
    private readonly ShaderProgram _glassShader;
    private readonly ShaderProgram _litShader;
    private readonly BloomPass _bloomPass;
    private readonly CompositePass _compositePass;
    private readonly ParticlePass _particlePass;
    private readonly uint _fullscreenVao;

    private GpuMesh? _glassMesh;
    private GpuMesh? _baseMesh;
    private SceneTarget? _sceneTarget;
    private BloomChain? _bloomChain;
    private VesselSpec _vessel = new();
    private bool _disposed;

    public SceneRenderer(RenderSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _skyShader = new ShaderProgram("fullscreen.vs", "sky.fs");
        _glassShader = new ShaderProgram("glass.vs", "glass.fs");
        _litShader = new ShaderProgram("lit.vs", "lit.fs");
        _fullscreenVao = Rlgl.LoadVertexArray();
        _bloomPass = new BloomPass(_fullscreenVao);
        _compositePass = new CompositePass(_fullscreenVao);
        _particlePass = new ParticlePass();
    }

    public RenderSettings Settings => _settings;

    public VesselSpec Vessel => _vessel;

    public void SetVessel(VesselSpec vessel)
    {
        ArgumentNullException.ThrowIfNull(vessel);
        vessel.Validate();
        ObjectDisposedException.ThrowIf(_disposed, this);

        _vessel = vessel;
        _glassMesh?.Dispose();
        _baseMesh?.Dispose();

        _glassMesh = new GpuMesh(VesselMeshFactory.CreateGlass(vessel));
        _baseMesh = vessel.Type == VesselType.DomeWithBase
            ? new GpuMesh(VesselMeshFactory.CreateBase(vessel))
            : null;
    }

    public void Draw(OrbitCamera camera, in VesselPose pose, int width, int height) =>
        DrawCore(camera, pose, null, width, height);

    public void Draw(OrbitCamera camera, in ParticleSnapshot snapshot, int width, int height) =>
        DrawCore(camera, snapshot.Pose, snapshot.Field, width, height);

    public void DrawFrame(OrbitCamera camera, in VesselPose pose, int width, int height) =>
        DrawCore(camera, pose, null, width, height);

    private void DrawCore(OrbitCamera camera, in VesselPose pose, ParticleField? particles, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_glassMesh is null)
        {
            throw new InvalidOperationException("SetVessel must be called before drawing.");
        }

        if (width <= 0 || height <= 0)
        {
            return;
        }

        EnsureTargets(width, height);
        GlState.FlushBatch();

        _sceneTarget!.Begin();
        Raylib.ClearBackground(new Color(6, 8, 13, 255));

        DrawSky(camera, width, height);

        Matrix4x4 model = pose.ToMatrix();
        DrawOpaqueBase(camera, model);
        DrawGlass(camera, model, backFaces: true);

        if (particles is not null && _settings.ShowParticles)
        {
            _particlePass.Draw(particles, camera, (float)Raylib.GetTime(), _settings);
        }

        DrawGlass(camera, model, backFaces: false);
        _sceneTarget.End();

        if (_settings.BloomEnabled)
        {
            _bloomPass.Run(_sceneTarget, _bloomChain!, _settings);
        }

        _compositePass.Draw(_sceneTarget, _bloomChain, _settings, width, height);
        GlState.ResetForOverlay();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _glassMesh?.Dispose();
        _baseMesh?.Dispose();
        _sceneTarget?.Dispose();
        _bloomChain?.Dispose();
        _bloomPass.Dispose();
        _compositePass.Dispose();
        _particlePass.Dispose();
        _skyShader.Dispose();
        _glassShader.Dispose();
        _litShader.Dispose();
        Rlgl.UnloadVertexArray(_fullscreenVao);
    }

    private void EnsureTargets(int width, int height)
    {
        if (_sceneTarget is null)
        {
            _sceneTarget = new SceneTarget(width, height);
            _bloomChain = new BloomChain(width, height);
            return;
        }

        if (_sceneTarget.Width != width || _sceneTarget.Height != height)
        {
            _sceneTarget.Resize(width, height);
            _bloomChain!.Resize(width, height);
        }
    }

    private void DrawSky(OrbitCamera camera, int width, int height)
    {
        GlState.SetDepthTest(false);
        GlState.SetDepthMask(false);
        GlState.SetCullEnabled(false);
        GlState.SetBlendEnabled(false);

        float aspect = height > 0 ? (float)width / height : camera.Aspect;
        _skyShader.Set("uAspect", aspect);
        _skyShader.Use();

        GlState.BindVertexArray(_fullscreenVao);
        GlState.DrawArrays(0, 3);
        GlState.UnbindVertexArray();
    }

    private void DrawOpaqueBase(OrbitCamera camera, Matrix4x4 model)
    {
        if (_baseMesh is null)
        {
            return;
        }

        GlState.SetDepthTest(true);
        GlState.SetDepthMask(true);
        GlState.SetCullEnabled(true);
        GlState.SetCullFace(GlState.CullBack);
        GlState.SetBlendEnabled(false);

        SetCameraUniforms(_litShader, camera);
        _litShader.Set("uModel", model);
        _litShader.Set("uBaseColor", LightRig.BasePlateAlbedo);
        _litShader.Set("uEmissive", Vector3.Zero);
        _litShader.Set("uAlpha", 1f);
        _litShader.Set("uSpecularStrength", 0.22f);
        _litShader.Set("uShininess", 24f);
        _litShader.Use();

        _baseMesh.Draw();
    }

    private void DrawGlass(OrbitCamera camera, Matrix4x4 model, bool backFaces)
    {
        if (_glassMesh is null || !_settings.ShowGlass)
        {
            return;
        }

        GlState.SetDepthTest(true);
        GlState.SetDepthMask(false);
        GlState.SetCullEnabled(true);
        GlState.SetCullFace(backFaces ? GlState.CullFront : GlState.CullBack);
        GlState.SetBlendEnabled(true);
        GlState.SetBlendFactors(GlState.BlendOne, GlState.BlendOneMinusSrcAlpha, GlState.BlendFuncAdd);

        SetCameraUniforms(_glassShader, camera);
        _glassShader.Set("uModel", model);
        _glassShader.Set("uTint", new Vector3(0.92f, 0.96f, 1.00f));
        _glassShader.Set("uAlphaBase", 0.035f);
        _glassShader.Set("uIsBackFace", backFaces ? 1f : 0f);
        _glassShader.Use();

        _glassMesh.Draw();
    }

    private void SetCameraUniforms(ShaderProgram program, OrbitCamera camera)
    {
        program.Set("uCameraPos", camera.Position);
        program.Set("uView", camera.ViewMatrix);
        program.Set("uProjection", camera.ProjectionMatrix);
        program.Set("uKeyDir", LightRig.KeyDirection);
        program.Set("uKeyColor", LightRig.KeyColor);
        program.Set("uFillDir", LightRig.FillDirection);
        program.Set("uFillColor", LightRig.FillColor);
        program.Set("uAmbientSky", LightRig.AmbientSky);
        program.Set("uAmbientGround", LightRig.AmbientGround);
    }
}
