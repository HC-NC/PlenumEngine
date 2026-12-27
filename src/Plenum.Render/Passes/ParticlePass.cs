using System;
using Plenum.Render.Camera;
using Plenum.Render.Gl;
using Plenum.Render.Shaders;
using Plenum.Simulation.Particles;
using Raylib_cs;

namespace Plenum.Render.Passes;

/// <summary>
/// Draws every particle as a camera-facing additive billboard using GPU instancing. Particle columns
/// are uploaded straight from the simulation's structure-of-arrays storage as scalar instanced attributes.
/// </summary>
public sealed unsafe class ParticlePass : IDisposable
{
    private const int FloatType = 0x1406;
    private const int AttributeCount = 11;
    private const int VertexCount = 6;

    private readonly ShaderProgram _shader;
    private readonly uint[] _vertexBuffers = new uint[AttributeCount];

    private uint _vaoId;
    private int _capacity;
    private bool _disposed;

    public ParticlePass()
    {
        _shader = new ShaderProgram("particle.vs", "particle.fs");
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

        GlState.SetDepthTest(true);
        GlState.SetDepthMask(false);
        GlState.SetCullEnabled(false);
        GlState.SetBlendEnabled(true);
        GlState.SetBlendFactors(GlState.BlendOne, GlState.BlendOne, GlState.BlendFuncAdd);

        _shader.Set("uView", camera.ViewMatrix);
        _shader.Set("uProjection", camera.ProjectionMatrix);
        _shader.Set("uCameraRight", camera.Right);
        _shader.Set("uCameraUp", camera.Up);
        _shader.Set("uTime", timeSeconds);
        _shader.Set("uSizeScale", settings.ParticleSizeScale);
        _shader.Set("uIntensity", settings.ParticleIntensity);
        _shader.Use();

        GlState.BindVertexArray(_vaoId);
        GlState.DrawArraysInstanced(0, VertexCount, field.Count);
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
        _shader.Dispose();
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
