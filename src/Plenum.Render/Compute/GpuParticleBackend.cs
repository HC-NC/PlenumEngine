using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Plenum.Core.Geometry;
using Plenum.Core.Vessel;
using Plenum.Render.Shaders;
using Plenum.Simulation.Backends;
using Plenum.Simulation.Config;
using Plenum.Simulation.Noise;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Solver;
using Plenum.Simulation.Vessel;
using Raylib_cs;

namespace Plenum.Render.Compute;

/// <summary>
/// OpenGL 3.3 Core particle backend using Transform Feedback. Particle state lives in a ping-pong
/// pair of interleaved VBOs (position+size, velocity+phase, tint) and the vertex shader mirrors the
/// CPU solver. The SDF and curl-noise grids are sampled from 3D textures with hardware trilinear
/// filtering; CPU readback only happens in <see cref="SyncToField"/>.
/// </summary>
public sealed unsafe class GpuParticleBackend : IParticleBackend, IGpuParticleBuffer
{
    private const int StrideFloats = 12;
    private const int StrideBytes = StrideFloats * sizeof(float);
    private const int SdfTextureUnit = 2;
    private const int NoiseTextureUnit = 3;

    private readonly uint _program;
    private readonly uint _feedbackObject;
    private readonly Dictionary<string, int> _uniforms = new(StringComparer.Ordinal);

    private uint _bufferA;
    private uint _bufferB;
    private uint _vaoA;
    private uint _vaoB;
    private bool _currentIsA = true;
    private int _capacity;
    private int _count;

    private uint _sdfTexture;
    private uint _noiseTexture;
    private SignedDistanceField? _sdfField;
    private SignedDistanceField? _uploadedSdf;
    private int _noiseResolution;
    private int _uploadedNoiseVersion = -1;

    private SimulationConfig _config = new();
    private VesselSpec _vessel = new();
    private CurlNoiseField? _noise;
    private bool _disposed;

    public GpuParticleBackend()
    {
        if (!Gl33.IsLoaded)
        {
            throw new InvalidOperationException("OpenGL 3.3 entry points are not loaded.");
        }

        _program = CreateProgram();
        uint feedback = 0;
        Gl33.GenTransformFeedbacks(1, &feedback);
        _feedbackObject = feedback;
        RestoreRlglState();
    }

    public SimulationBackendStatus Status => SimulationBackendStatus.Gpu;

    public string? UnavailableReason => null;

    public uint VertexBufferId => _currentIsA ? _bufferA : _bufferB;

    public int VertexCount => _count;

    public void Load(ParticleField field, SimulationConfig config, VesselSpec vessel, CurlNoiseField noise)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(vessel);
        ArgumentNullException.ThrowIfNull(noise);
        ObjectDisposedException.ThrowIf(_disposed, this);

        _config = config;
        _vessel = vessel;
        _noise = noise;
        _count = field.Count;
        EnsureBuffers(field.Capacity);
        UploadField(field);
        _uploadedNoiseVersion = -1;
    }

    public void SetCollisionScene(MeshCollisionScene? scene)
    {
        SignedDistanceField? field = scene?.Field;
        _sdfField = field;
        if (field is null && _uploadedSdf is not null)
        {
            ReleaseSdfTexture();
            _uploadedSdf = null;
        }
    }

    public void Step(
        ParticleField field,
        in VesselPose pose,
        Vector3 vesselVelocity,
        Vector3 angularVelocity,
        Vector3 fluidLinearVelocity,
        Vector3 fluidAngularVelocity,
        float h)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (h <= 0f || !float.IsFinite(h) || _bufferA == 0 || _count <= 0)
        {
            return;
        }

        EnsureTextures();

        uint destinationBuffer = _currentIsA ? _bufferB : _bufferA;
        uint sourceVao = _currentIsA ? _vaoA : _vaoB;

        float gain = MathF.Min(1f, _config.ParticleDragRate * h);
        float keep = 1f - gain;
        float gravityStep = -_config.Gravity * h;
        Quaternion rotation = pose.Rotation;
        Quaternion inverseRotation = Quaternion.Conjugate(rotation);
        float wallRadius = MathF.Max(1e-4f, _vessel.Radius - _config.ParticleRadius);
        bool hasFloor = _vessel.Type == VesselType.DomeWithBase;
        float floorPlaneY = _vessel.FloorY + _config.ParticleRadius;
        bool hasSdf = _uploadedSdf is not null;

        Gl33.UseProgram(_program);

        SetFloat("uTimeStep", h);
        SetFloat("uGain", gain);
        SetFloat("uKeep", keep);
        SetFloat("uGravityStep", gravityStep);
        SetFloat("uMaxSpeed", _config.MaxSpeed);
        SetFloat("uParticleRadius", _config.ParticleRadius);
        SetFloat("uResetY", _vessel.FloorY + 0.05f);
        SetInt("uEnableModelCollision", _config.EnableModelCollision ? 1 : 0);
        SetFloat("uModelRestitution", _config.ModelRestitution);
        SetFloat("uModelFriction", _config.ModelFriction);

        SetVector3("uPosePosition", pose.Position);
        SetVector4("uPoseRotation", new Vector4(rotation.X, rotation.Y, rotation.Z, rotation.W));
        SetVector4("uPoseInvRotation", new Vector4(inverseRotation.X, inverseRotation.Y, inverseRotation.Z, inverseRotation.W));
        SetVector3("uVesselVelocity", vesselVelocity);
        SetVector3("uAngularVelocity", angularVelocity);
        SetVector3("uFluidLinearVelocity", fluidLinearVelocity);
        SetVector3("uFluidAngularVelocity", fluidAngularVelocity);

        SetFloat("uWallRadius", wallRadius);
        SetInt("uHasFloor", hasFloor ? 1 : 0);
        SetFloat("uFloorPlaneY", floorPlaneY);
        SetFloat("uWallRestitution", _config.WallRestitution);
        SetFloat("uWallFriction", _config.WallFriction);
        SetFloat("uFloorRestitution", _config.FloorRestitution);
        SetFloat("uFloorFriction", _config.FloorFriction);

        SetInt("uHasSdf", hasSdf ? 1 : 0);
        if (_uploadedSdf is { } sdf)
        {
            float cell = sdf.CellSize;
            SetVector3("uSdfOrigin", sdf.Origin);
            SetVector3(
                "uSdfInvCellSize",
                new Vector3(
                    1f / (cell * sdf.SizeX),
                    1f / (cell * sdf.SizeY),
                    1f / (cell * sdf.SizeZ)));
            SetVector3(
                "uSdfHalfTexel",
                new Vector3(
                    0.5f / sdf.SizeX,
                    0.5f / sdf.SizeY,
                    0.5f / sdf.SizeZ));
            SetFloat("uSdfCell", cell);
        }

        if (_noise is { } noise)
        {
            SetFloat("uNoiseGridMin", noise.GridMin);
            SetFloat("uNoiseInvCell", 1f / noise.CellSize);
            SetFloat("uNoiseResolution", noise.Resolution);
        }

        Rlgl.ActiveTextureSlot(SdfTextureUnit);
        Gl33.BindTexture(Gl33.GlTexture3D, _sdfTexture);
        Rlgl.ActiveTextureSlot(NoiseTextureUnit);
        Gl33.BindTexture(Gl33.GlTexture3D, _noiseTexture);
        Rlgl.ActiveTextureSlot(0);

        try
        {
            Gl33.BindVertexArray(sourceVao);
            // Transform feedback buffer bindings belong to the feedback object, so bind it first.
            Gl33.BindTransformFeedback(Gl33.GlTransformFeedback, _feedbackObject);
            Gl33.BindBufferBase(Gl33.GlTransformFeedbackBuffer, 0, destinationBuffer);
            Gl33.Enable(Gl33.GlRasterizerDiscard);
            Gl33.BeginTransformFeedback(Gl33.GlPoints);
            Gl33.DrawArrays(Gl33.GlPoints, 0, _count);
            Gl33.EndTransformFeedback();
        }
        finally
        {
            Gl33.Disable(Gl33.GlRasterizerDiscard);
            RestoreRlglState();
        }

        _currentIsA = !_currentIsA;
    }

    public void SyncToField(ParticleField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_capacity == 0 || _bufferA == 0)
        {
            return;
        }

        int count = Math.Min(_count, field.Count);
        if (count <= 0)
        {
            return;
        }

        int floats = count * StrideFloats;
        float[] staging = new float[floats];
        uint current = VertexBufferId;
        fixed (float* pointer = staging)
        {
            Gl33.BindBuffer(Gl33.GlArrayBuffer, current);
            Gl33.GetBufferSubData(Gl33.GlArrayBuffer, 0, floats * sizeof(float), pointer);
            Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);
        }

        for (int i = 0; i < count; i++)
        {
            int offset = i * StrideFloats;
            field.X[i] = staging[offset];
            field.Y[i] = staging[offset + 1];
            field.Z[i] = staging[offset + 2];
            field.Size[i] = staging[offset + 3];
            field.Vx[i] = staging[offset + 4];
            field.Vy[i] = staging[offset + 5];
            field.Vz[i] = staging[offset + 6];
            field.Phase[i] = staging[offset + 7];
            field.TintR[i] = staging[offset + 8];
            field.TintG[i] = staging[offset + 9];
            field.TintB[i] = staging[offset + 10];
        }

        RestoreRlglState();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseSdfTexture();
        if (_noiseTexture != 0)
        {
            uint texture = _noiseTexture;
            Gl33.DeleteTextures(1, &texture);
            _noiseTexture = 0;
        }

        ReleaseBuffers();

        if (_feedbackObject != 0)
        {
            uint feedback = _feedbackObject;
            Gl33.DeleteTransformFeedbacks(1, &feedback);
        }

        if (_program != 0)
        {
            uint program = _program;
            Gl33.DeleteProgram(program);
        }

        RestoreRlglState();
    }

    private void EnsureBuffers(int capacity)
    {
        if (_capacity == capacity && _bufferA != 0)
        {
            return;
        }

        ReleaseBuffers();
        _capacity = capacity;
        int byteSize = capacity * StrideBytes;

        uint* buffers = stackalloc uint[2];
        Gl33.GenBuffers(2, buffers);
        _bufferA = buffers[0];
        _bufferB = buffers[1];
        Gl33.BindBuffer(Gl33.GlArrayBuffer, _bufferA);
        Gl33.BufferData(Gl33.GlArrayBuffer, byteSize, null, Gl33.GlDynamicDraw);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, _bufferB);
        Gl33.BufferData(Gl33.GlArrayBuffer, byteSize, null, Gl33.GlDynamicDraw);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);

        _vaoA = CreateVao(_bufferA);
        _vaoB = CreateVao(_bufferB);
        _currentIsA = true;
        RestoreRlglState();
    }

    private static uint CreateVao(uint buffer)
    {
        uint vao = 0;
        Gl33.GenVertexArrays(1, &vao);
        Gl33.BindVertexArray(vao);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, buffer);
        // Simulation draws are non-instanced point draws, so attributes advance per vertex
        // (divisor 0). The renderer's VAO uses divisor 1 for instanced billboards.
        for (uint attribute = 0; attribute < 3; attribute++)
        {
            Gl33.EnableVertexAttribArray(attribute);
            Gl33.VertexAttribPointer(
                attribute,
                4,
                Gl33.GlFloat,
                0,
                StrideBytes,
                (void*)(attribute * 4 * sizeof(float)));
        }

        Gl33.BindVertexArray(0);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);
        return vao;
    }

    private void UploadField(ParticleField field)
    {
        int count = field.Count;
        float[] staging = new float[count * StrideFloats];
        for (int i = 0; i < count; i++)
        {
            int offset = i * StrideFloats;
            staging[offset] = field.X[i];
            staging[offset + 1] = field.Y[i];
            staging[offset + 2] = field.Z[i];
            staging[offset + 3] = field.Size[i];
            staging[offset + 4] = field.Vx[i];
            staging[offset + 5] = field.Vy[i];
            staging[offset + 6] = field.Vz[i];
            staging[offset + 7] = field.Phase[i];
            staging[offset + 8] = field.TintR[i];
            staging[offset + 9] = field.TintG[i];
            staging[offset + 10] = field.TintB[i];
            staging[offset + 11] = 0f;
        }

        fixed (float* pointer = staging)
        {
            Gl33.BindBuffer(Gl33.GlArrayBuffer, _bufferA);
            Gl33.BufferSubData(Gl33.GlArrayBuffer, 0, staging.Length * sizeof(float), pointer);
            Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);
        }

        _currentIsA = true;
        RestoreRlglState();
    }

    private void EnsureTextures()
    {
        if (_sdfField is not null && !ReferenceEquals(_sdfField, _uploadedSdf))
        {
            UploadSdfTexture(_sdfField);
            _uploadedSdf = _sdfField;
        }

        if (_noise is { } noise &&
            (_noiseTexture == 0 || _noiseResolution != noise.Resolution || _uploadedNoiseVersion != noise.Version))
        {
            UploadNoiseTexture(noise);
            _noiseResolution = noise.Resolution;
            _uploadedNoiseVersion = noise.Version;
        }
    }

    private void UploadSdfTexture(SignedDistanceField field)
    {
        ReleaseSdfTexture();
        uint texture = 0;
        Gl33.GenTextures(1, &texture);
        Rlgl.ActiveTextureSlot(SdfTextureUnit);
        Gl33.BindTexture(Gl33.GlTexture3D, texture);
        SetTextureParameters();
        Gl33.PixelStorei(Gl33.GlUnpackAlignment, 1);
        fixed (float* pointer = field.Distances)
        {
            Gl33.TexImage3D(
                Gl33.GlTexture3D,
                0,
                (int)Gl33.GlR32F,
                field.SizeX,
                field.SizeY,
                field.SizeZ,
                0,
                Gl33.GlRed,
                Gl33.GlFloat,
                pointer);
        }

        Rlgl.ActiveTextureSlot(0);
        _sdfTexture = texture;
    }

    private void UploadNoiseTexture(CurlNoiseField noise)
    {
        int resolution = noise.Resolution;
        int nodes = noise.NodeCount;
        ReadOnlySpan<float> ux = noise.GridUx;
        ReadOnlySpan<float> uy = noise.GridUy;
        ReadOnlySpan<float> uz = noise.GridUz;
        float[] staging = new float[nodes * 4];
        for (int i = 0; i < nodes; i++)
        {
            int offset = i * 4;
            staging[offset] = ux[i];
            staging[offset + 1] = uy[i];
            staging[offset + 2] = uz[i];
            staging[offset + 3] = 0f;
        }

        bool recreate = _noiseTexture == 0 || _noiseResolution != resolution;
        if (recreate)
        {
            if (_noiseTexture != 0)
            {
                uint old = _noiseTexture;
                Gl33.DeleteTextures(1, &old);
                _noiseTexture = 0;
            }

            uint texture = 0;
            Gl33.GenTextures(1, &texture);
            Rlgl.ActiveTextureSlot(NoiseTextureUnit);
            Gl33.BindTexture(Gl33.GlTexture3D, texture);
            SetTextureParameters();
            Gl33.PixelStorei(Gl33.GlUnpackAlignment, 1);
            Gl33.TexImage3D(
                Gl33.GlTexture3D,
                0,
                (int)Gl33.GlRgba16F,
                resolution,
                resolution,
                resolution,
                0,
                Gl33.GlRgba,
                Gl33.GlFloat,
                null);
            _noiseTexture = texture;
        }

        Rlgl.ActiveTextureSlot(NoiseTextureUnit);
        Gl33.BindTexture(Gl33.GlTexture3D, _noiseTexture);
        Gl33.PixelStorei(Gl33.GlUnpackAlignment, 1);
        fixed (float* pointer = staging)
        {
            Gl33.TexSubImage3D(
                Gl33.GlTexture3D,
                0,
                0,
                0,
                0,
                resolution,
                resolution,
                resolution,
                Gl33.GlRgba,
                Gl33.GlFloat,
                pointer);
        }

        Rlgl.ActiveTextureSlot(0);
    }

    private static void SetTextureParameters()
    {
        Gl33.TexParameteri(Gl33.GlTexture3D, Gl33.GlTextureMinFilter, (int)Gl33.GlLinear);
        Gl33.TexParameteri(Gl33.GlTexture3D, Gl33.GlTextureMagFilter, (int)Gl33.GlLinear);
        Gl33.TexParameteri(Gl33.GlTexture3D, Gl33.GlTextureWrapS, (int)Gl33.GlClampToEdge);
        Gl33.TexParameteri(Gl33.GlTexture3D, Gl33.GlTextureWrapT, (int)Gl33.GlClampToEdge);
        Gl33.TexParameteri(Gl33.GlTexture3D, Gl33.GlTextureWrapR, (int)Gl33.GlClampToEdge);
    }

    private void ReleaseSdfTexture()
    {
        if (_sdfTexture != 0)
        {
            uint texture = _sdfTexture;
            Gl33.DeleteTextures(1, &texture);
            _sdfTexture = 0;
        }
    }

    private void ReleaseBuffers()
    {
        if (_vaoA != 0)
        {
            uint vao = _vaoA;
            Gl33.DeleteVertexArrays(1, &vao);
            _vaoA = 0;
        }

        if (_vaoB != 0)
        {
            uint vao = _vaoB;
            Gl33.DeleteVertexArrays(1, &vao);
            _vaoB = 0;
        }

        if (_bufferA != 0)
        {
            uint buffer = _bufferA;
            Gl33.DeleteBuffers(1, &buffer);
            _bufferA = 0;
        }

        if (_bufferB != 0)
        {
            uint buffer = _bufferB;
            Gl33.DeleteBuffers(1, &buffer);
            _bufferB = 0;
        }

        _capacity = 0;
    }

    private static uint CreateProgram()
    {
        string vertexSource = ShaderSources.Read("particle_tf.vs");
        string fragmentSource = ShaderSources.Read("particle_tf.fs");
        uint vertexShader = CompileShader(Gl33.GlVertexShader, vertexSource, "particle_tf.vs");
        uint fragmentShader = 0;
        uint program = 0;
        try
        {
            fragmentShader = CompileShader(Gl33.GlFragmentShader, fragmentSource, "particle_tf.fs");
            program = Gl33.CreateProgram();
            if (program == 0)
            {
                throw new InvalidOperationException("glCreateProgram returned 0.");
            }

            Gl33.AttachShader(program, vertexShader);
            Gl33.AttachShader(program, fragmentShader);

            IntPtr posPtr = Marshal.StringToHGlobalAnsi("oPos");
            IntPtr velPtr = Marshal.StringToHGlobalAnsi("oVel");
            IntPtr tintPtr = Marshal.StringToHGlobalAnsi("oTint");
            try
            {
                byte** varyings = stackalloc byte*[3];
                varyings[0] = (byte*)posPtr;
                varyings[1] = (byte*)velPtr;
                varyings[2] = (byte*)tintPtr;
                Gl33.TransformFeedbackVaryings(program, 3, varyings, Gl33.GlInterleavedAttribs);
            }
            finally
            {
                Marshal.FreeHGlobal(posPtr);
                Marshal.FreeHGlobal(velPtr);
                Marshal.FreeHGlobal(tintPtr);
            }

            Gl33.LinkProgram(program);
            int status = 0;
            Gl33.GetProgramiv(program, Gl33.GlLinkStatus, &status);
            if (status == 0)
            {
                string log = ReadProgramLog(program);
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(log)
                        ? "particle_tf program failed to link."
                        : $"particle_tf program failed to link: {log}");
            }

            Gl33.UseProgram(program);
            SetUniformLocation(program, "uSdfTex", SdfTextureUnit);
            SetUniformLocation(program, "uNoiseTex", NoiseTextureUnit);
            Gl33.UseProgram(0);
            return program;
        }
        catch
        {
            if (program != 0)
            {
                uint p = program;
                Gl33.DeleteProgram(p);
            }

            throw;
        }
        finally
        {
            if (vertexShader != 0)
            {
                uint shader = vertexShader;
                Gl33.DeleteShader(shader);
            }

            if (fragmentShader != 0)
            {
                uint shader = fragmentShader;
                Gl33.DeleteShader(shader);
            }
        }
    }

    private static void SetUniformLocation(uint program, string name, int value)
    {
        IntPtr namePtr = Marshal.StringToHGlobalAnsi(name);
        try
        {
            int location = Gl33.GetUniformLocation(program, (byte*)namePtr);
            if (location >= 0)
            {
                Gl33.Uniform1i(location, value);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(namePtr);
        }
    }

    private static uint CompileShader(uint type, string source, string label)
    {
        IntPtr sourcePtr = Marshal.StringToHGlobalAnsi(source);
        uint shader = Gl33.CreateShader(type);
        if (shader == 0)
        {
            Marshal.FreeHGlobal(sourcePtr);
            throw new InvalidOperationException($"glCreateShader failed for {label}.");
        }

        try
        {
            byte* text = (byte*)sourcePtr;
            Gl33.ShaderSource(shader, 1, &text, null);
            Gl33.CompileShader(shader);
            int status = 0;
            Gl33.GetShaderiv(shader, Gl33.GlCompileStatus, &status);
            if (status == 0)
            {
                string log = ReadShaderLog(shader);
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(log)
                        ? $"{label} failed to compile."
                        : $"{label} failed to compile: {log}");
            }

            return shader;
        }
        catch
        {
            uint shaderToDelete = shader;
            Gl33.DeleteShader(shaderToDelete);
            throw;
        }
        finally
        {
            Marshal.FreeHGlobal(sourcePtr);
        }
    }

    private static string ReadShaderLog(uint shader)
    {
        int length = 0;
        Gl33.GetShaderiv(shader, Gl33.GlInfoLogLength, &length);
        if (length <= 1)
        {
            return "";
        }

        byte[] buffer = new byte[Math.Min(length, 4096)];
        fixed (byte* pointer = buffer)
        {
            Gl33.GetShaderInfoLog(shader, buffer.Length, &length, pointer);
        }

        return System.Text.Encoding.ASCII.GetString(buffer, 0, Math.Clamp(length - 1, 0, buffer.Length)).Trim();
    }

    private static string ReadProgramLog(uint program)
    {
        int length = 0;
        Gl33.GetProgramiv(program, Gl33.GlInfoLogLength, &length);
        if (length <= 1)
        {
            return "";
        }

        byte[] buffer = new byte[Math.Min(length, 4096)];
        fixed (byte* pointer = buffer)
        {
            Gl33.GetProgramInfoLog(program, buffer.Length, &length, pointer);
        }

        return System.Text.Encoding.ASCII.GetString(buffer, 0, Math.Clamp(length - 1, 0, buffer.Length)).Trim();
    }

    private int Uniform(string name)
    {
        if (_uniforms.TryGetValue(name, out int location))
        {
            return location;
        }

        IntPtr namePtr = Marshal.StringToHGlobalAnsi(name);
        try
        {
            location = Gl33.GetUniformLocation(_program, (byte*)namePtr);
        }
        finally
        {
            Marshal.FreeHGlobal(namePtr);
        }

        _uniforms[name] = location;
        return location;
    }

    private void SetFloat(string name, float value)
    {
        int location = Uniform(name);
        if (location >= 0)
        {
            Gl33.Uniform1f(location, value);
        }
    }

    private void SetInt(string name, int value)
    {
        int location = Uniform(name);
        if (location >= 0)
        {
            Gl33.Uniform1i(location, value);
        }
    }

    private void SetVector3(string name, Vector3 value)
    {
        int location = Uniform(name);
        if (location >= 0)
        {
            Gl33.Uniform3f(location, value.X, value.Y, value.Z);
        }
    }

    private void SetVector4(string name, Vector4 value)
    {
        int location = Uniform(name);
        if (location >= 0)
        {
            Gl33.Uniform4f(location, value.X, value.Y, value.Z, value.W);
        }
    }

    private static void RestoreRlglState()
    {
        Gl33.UseProgram(0);
        Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);
        Gl33.BindTransformFeedback(Gl33.GlTransformFeedback, 0);
        Rlgl.DisableShader();
        Rlgl.DisableVertexArray();
        Rlgl.DisableVertexBuffer();
        Rlgl.ActiveTextureSlot(0);
    }
}
