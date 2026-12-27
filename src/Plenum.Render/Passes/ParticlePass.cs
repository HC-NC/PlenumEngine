using System;
using Plenum.Render.Camera;
using Plenum.Render.Compute;
using Plenum.Render.Gl;
using Plenum.Render.Shaders;
using Plenum.Simulation.Particles;
using Raylib_cs;

namespace Plenum.Render.Passes;

/// <summary>
/// Draws every particle as a camera-facing additive billboard using GPU instancing. CPU fields are
/// uploaded as scalar instanced attributes; GPU-backend particles are drawn straight from the
/// transform-feedback vertex buffer with no readback.
/// </summary>
public sealed unsafe class ParticlePass : IDisposable
{
    private const int FloatType = 0x1406;
    private const int AttributeCount = 11;
    private const int VertexCount = 6;
    private const int GpuStrideBytes = 48;

    private readonly ShaderProgram _shader;
    private readonly ShaderProgram _gpuShader;
    private readonly uint[] _vertexBuffers = new uint[AttributeCount];

    private uint _vaoId;
    private uint _gpuVao;
    private uint _gpuVaoBufferId;
    private int _capacity;
    private bool _disposed;

    public ParticlePass()
    {
        _shader = new ShaderProgram("particle.vs", "particle.fs");
        _gpuShader = new ShaderProgram("particle_gpu.vs", "particle.fs");
    }

    public void Draw(ParticleField field, OrbitCamera camera, float timeSeconds, RenderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(settings);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (field.Count == 0)
        {
            return;
        }

        EnsureBuffers(field);
        Upload(field);

        SetDrawState();
        SetParticleUniforms(_shader, camera, timeSeconds, settings);

        GlState.BindVertexArray(_vaoId);
        GlState.DrawArraysInstanced(0, VertexCount, field.Count);
        GlState.UnbindVertexArray();
    }

    /// <summary>Draws directly from a GPU backend particle buffer (interleaved 48-byte particles).</summary>
    public void DrawFromBuffer(
        uint vertexBufferId,
        int particleCount,
        OrbitCamera camera,
        float timeSeconds,
        RenderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(settings);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (vertexBufferId == 0 || particleCount <= 0)
        {
            return;
        }

        EnsureGpuVao(vertexBufferId);
        SetDrawState();
        SetParticleUniforms(_gpuShader, camera, timeSeconds, settings);

        GlState.BindVertexArray(_gpuVao);
        GlState.DrawArraysInstanced(0, VertexCount, particleCount);
        GlState.UnbindVertexArray();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseBuffers();
        ReleaseGpuVao();
        _shader.Dispose();
        _gpuShader.Dispose();
    }

    private static void SetDrawState()
    {
        GlState.SetDepthTest(true);
        GlState.SetDepthMask(false);
        GlState.SetCullEnabled(false);
        GlState.SetBlendEnabled(true);
        GlState.SetBlendFactors(GlState.BlendOne, GlState.BlendOne, GlState.BlendFuncAdd);
    }

    private static void SetParticleUniforms(ShaderProgram shader, OrbitCamera camera, float timeSeconds, RenderSettings settings)
    {
        shader.Set("uView", camera.ViewMatrix);
        shader.Set("uProjection", camera.ProjectionMatrix);
        shader.Set("uCameraRight", camera.Right);
        shader.Set("uCameraUp", camera.Up);
        shader.Set("uTime", timeSeconds);
        shader.Set("uSizeScale", settings.ParticleSizeScale);
        shader.Set("uIntensity", settings.ParticleIntensity);
        shader.Use();
    }

    private void EnsureGpuVao(uint vertexBufferId)
    {
        if (_gpuVao != 0 && _gpuVaoBufferId == vertexBufferId)
        {
            return;
        }

        ReleaseGpuVao();
        uint vao = 0;
        Gl33.GenVertexArrays(1, &vao);
        Gl33.BindVertexArray(vao);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, vertexBufferId);
        for (uint attribute = 0; attribute < 3; attribute++)
        {
            Gl33.EnableVertexAttribArray(attribute);
            Gl33.VertexAttribPointer(
                attribute,
                4,
                Gl33.GlFloat,
                0,
                GpuStrideBytes,
                (void*)(attribute * 4 * sizeof(float)));
            Gl33.VertexAttribDivisor(attribute, 1);
        }

        Gl33.BindVertexArray(0);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);
        Rlgl.DisableVertexArray();
        Rlgl.DisableVertexBuffer();
        _gpuVao = vao;
        _gpuVaoBufferId = vertexBufferId;
    }

    private void ReleaseGpuVao()
    {
        if (_gpuVao != 0)
        {
            uint vao = _gpuVao;
            Gl33.DeleteVertexArrays(1, &vao);
            _gpuVao = 0;
            _gpuVaoBufferId = 0;
        }
    }

    private void EnsureBuffers(ParticleField field)
    {
        if (_vaoId != 0 && _capacity == field.Capacity)
        {
            return;
        }

        ReleaseBuffers();
        _capacity = field.Capacity;
        int byteSize = _capacity * sizeof(float);

        _vaoId = Rlgl.LoadVertexArray();
        Rlgl.EnableVertexArray(_vaoId);
        for (int i = 0; i < AttributeCount; i++)
        {
            _vertexBuffers[i] = Rlgl.LoadVertexBuffer(null, byteSize, true);
            Rlgl.EnableVertexBuffer(_vertexBuffers[i]);
            Rlgl.EnableVertexAttribute((uint)i);
            Rlgl.SetVertexAttribute((uint)i, 1, FloatType, false, 0, 0);
            Rlgl.SetVertexAttributeDivisor((uint)i, 1);
        }

        Rlgl.DisableVertexBuffer();
        Rlgl.DisableVertexArray();
    }

    private void ReleaseBuffers()
    {
        if (_vaoId != 0)
        {
            Rlgl.UnloadVertexArray(_vaoId);
            _vaoId = 0;
        }

        for (int i = 0; i < _vertexBuffers.Length; i++)
        {
            if (_vertexBuffers[i] != 0)
            {
                Rlgl.UnloadVertexBuffer(_vertexBuffers[i]);
                _vertexBuffers[i] = 0;
            }
        }

        _capacity = 0;
    }

    private void Upload(ParticleField field)
    {
        int byteSize = field.Capacity * sizeof(float);
        UploadColumn(0, field.X, byteSize);
        UploadColumn(1, field.Y, byteSize);
        UploadColumn(2, field.Z, byteSize);
        UploadColumn(3, field.Vx, byteSize);
        UploadColumn(4, field.Vy, byteSize);
        UploadColumn(5, field.Vz, byteSize);
        UploadColumn(6, field.Size, byteSize);
        UploadColumn(7, field.Phase, byteSize);
        UploadColumn(8, field.TintR, byteSize);
        UploadColumn(9, field.TintG, byteSize);
        UploadColumn(10, field.TintB, byteSize);
    }

    private void UploadColumn(int index, float[] values, int byteSize)
    {
        fixed (float* pointer = values)
        {
            Rlgl.UpdateVertexBuffer(_vertexBuffers[index], pointer, byteSize, 0);
        }
    }
}
