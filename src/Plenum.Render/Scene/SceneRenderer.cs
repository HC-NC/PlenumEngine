using System;
using System.Collections.Generic;
using System.Numerics;
using Plenum.Core.Vessel;
using Plenum.Render.Camera;
using Plenum.Render.Gl;
using Plenum.Render.Lighting;
using Plenum.Render.Meshes;
using Plenum.Render.Import;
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
    private readonly ShaderProgram _modelShader;
    private readonly BloomPass _bloomPass;
    private readonly CompositePass _compositePass;
    private readonly ParticlePass _particlePass;
    private readonly uint _fullscreenVao;

    private GpuMesh? _glassMesh;
    private GpuMesh? _baseMesh;
    private RenderScene? _scene;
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
        _modelShader = new ShaderProgram("model_lit.vs", "model_lit.fs");
        _fullscreenVao = Rlgl.LoadVertexArray();
        _bloomPass = new BloomPass(_fullscreenVao);
        _compositePass = new CompositePass(_fullscreenVao);
        _particlePass = new ParticlePass();
    }

    public RenderSettings Settings => _settings;

    public VesselSpec Vessel => _vessel;

    public RenderScene? Scene => _scene;

    /// <summary>Sets the interior model scene. Ownership stays with the caller.</summary>
    public void SetScene(RenderScene? scene)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _scene = scene;
    }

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
        DrawCore(camera, pose, null, 0, 0, width, height);

    public void Draw(OrbitCamera camera, in ParticleSnapshot snapshot, int width, int height) =>
        DrawCore(
            camera,
            snapshot.Pose,
            snapshot.Field,
            snapshot.GpuVertexBufferId,
            snapshot.GpuVertexCount,
            width,
            height);

    public void DrawFrame(OrbitCamera camera, in VesselPose pose, int width, int height) =>
        DrawCore(camera, pose, null, 0, 0, width, height);

    private void DrawCore(
        OrbitCamera camera,
        in VesselPose pose,
        ParticleField? particles,
        uint gpuVertexBufferId,
        int gpuVertexCount,
        int width,
        int height)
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
        float time = (float)Raylib.GetTime();
        DrawOpaqueBase(camera, model);
        DrawModels(camera, model, transparentPass: false, time);
        DrawGlass(camera, model, backFaces: true);
        DrawModels(camera, model, transparentPass: true, time);

        if (_settings.ShowParticles)
        {
            if (gpuVertexBufferId != 0 && gpuVertexCount > 0)
            {
                _particlePass.DrawFromBuffer(gpuVertexBufferId, gpuVertexCount, camera, time, _settings);
            }
            else if (particles is not null)
            {
                _particlePass.Draw(particles, camera, time, _settings);
            }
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
        _modelShader.Dispose();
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

    private void DrawModels(OrbitCamera camera, Matrix4x4 vesselMatrix, bool transparentPass, float time)
    {
        if (_scene is null || _scene.Nodes.Count == 0)
        {
            return;
        }

        if (transparentPass)
        {
            GlState.SetDepthTest(true);
            GlState.SetDepthMask(false);
            GlState.SetCullEnabled(false);
            GlState.SetBlendEnabled(true);
            GlState.SetBlendFactors(GlState.BlendSrcAlpha, GlState.BlendOneMinusSrcAlpha, GlState.BlendFuncAdd);
        }
        else
        {
            GlState.SetDepthTest(true);
            GlState.SetDepthMask(true);
            GlState.SetCullEnabled(true);
            GlState.SetCullFace(GlState.CullBack);
            GlState.SetBlendEnabled(false);
        }

        SetCameraUniforms(_modelShader, camera);
        _modelShader.Set("uAlbedo", 0);
        _modelShader.Set("uShininess", 48f);

        if (transparentPass)
        {
            DrawTransparentModels(camera, vesselMatrix, time);
            return;
        }

        GlState.SetCullEnabled(true);
        GlState.SetCullFace(GlState.CullBack);

        bool anyDrawn = false;
        foreach (SceneNodeInstance node in _scene.Nodes)
        {
            Matrix4x4 world = node.LocalTransform * vesselMatrix;
            float pulse = GetPulse(node, time);
            Matrix4x4 normalMatrix = NormalMatrix(world);

            foreach (ModelSubMesh part in node.Model.Parts)
            {
                ModelMaterial material = part.Material;
                if (material.IsTransparent)
                {
                    continue;
                }

                // glTF doubleSided geometry must not be culled; the shader flips the normal for
                // back faces so both sides shade correctly.
                GlState.SetCullEnabled(!material.DoubleSided);
                DrawPart(part, world, normalMatrix, pulse);
                anyDrawn = true;
            }
        }

        if (anyDrawn)
        {
            GlState.ActiveTextureSlot(0);
            GlState.UnbindTexture();
        }
    }

    private void DrawTransparentModels(OrbitCamera camera, Matrix4x4 vesselMatrix, float time)
    {
        if (_scene is null || _scene.Nodes.Count == 0)
        {
            return;
        }

        var drawList = new List<TransparentDraw>();
        foreach (SceneNodeInstance node in _scene.Nodes)
        {
            Matrix4x4 world = node.LocalTransform * vesselMatrix;
            float pulse = GetPulse(node, time);
            Matrix4x4 normalMatrix = NormalMatrix(world);
            var worldOrigin = new Vector3(world.M41, world.M42, world.M43);
            float distanceSquared = Vector3.DistanceSquared(camera.Position, worldOrigin);

            foreach (ModelSubMesh part in node.Model.Parts)
            {
                if (!part.Material.IsTransparent)
                {
                    continue;
                }

                drawList.Add(new TransparentDraw(distanceSquared, world, normalMatrix, part, pulse));
            }
        }

        if (drawList.Count == 0)
        {
            return;
        }

        // Back-to-front so overlapping blended surfaces composite in the expected order.
        drawList.Sort(static (left, right) => right.DistanceSquared.CompareTo(left.DistanceSquared));

        GlState.SetCullEnabled(false);
        foreach (TransparentDraw draw in drawList)
        {
            DrawPart(draw.Part, draw.World, draw.NormalMatrix, draw.Pulse);
        }

        GlState.ActiveTextureSlot(0);
        GlState.UnbindTexture();
    }

    private void DrawPart(ModelSubMesh part, Matrix4x4 world, Matrix4x4 normalMatrix, float pulse)
    {
        ModelMaterial material = part.Material;
        _modelShader.Set("uModel", world);
        _modelShader.Set("uNormalMatrix", normalMatrix);
        _modelShader.Set("uBaseColor", new Vector3(material.BaseColor.X, material.BaseColor.Y, material.BaseColor.Z));
        _modelShader.Set("uEmissive", material.Emissive * pulse);
        _modelShader.Set("uAlpha", material.BaseColor.W);
        _modelShader.Set("uAlphaMode", (int)material.AlphaMode);
        _modelShader.Set("uAlphaCutoff", material.AlphaCutoff);
        _modelShader.Set("uSpecularStrength", 0.30f);
        _modelShader.Set("uHasTexture", material.HasAlbedoTexture ? 1f : 0f);

        if (material.HasAlbedoTexture)
        {
            GlState.ActiveTextureSlot(0);
            GlState.BindTexture(material.AlbedoTexture);
        }

        _modelShader.Use();
        part.Mesh.Draw();
    }

    private static float GetPulse(SceneNodeInstance node, float time) =>
        node.Behavior.Type == Plenum.Core.Scene.NodeBehaviorType.EmissivePulse
            ? 0.70f + 0.30f * MathF.Sin(time * 2.4f)
            : 1f;

    private static Matrix4x4 NormalMatrix(Matrix4x4 model)
    {
        if (!Matrix4x4.Invert(model, out Matrix4x4 inverse))
        {
            return Matrix4x4.Identity;
        }

        Matrix4x4 normal = Matrix4x4.Transpose(inverse);
        normal.M41 = 0f;
        normal.M42 = 0f;
        normal.M43 = 0f;
        return normal;
    }

    private readonly record struct TransparentDraw(
        float DistanceSquared,
        Matrix4x4 World,
        Matrix4x4 NormalMatrix,
        ModelSubMesh Part,
        float Pulse);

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
