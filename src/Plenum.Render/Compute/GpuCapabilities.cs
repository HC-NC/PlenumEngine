using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace Plenum.Render.Compute;

/// <summary>
/// Runtime OpenGL capability probe for the transform-feedback particle backend. Raylib creates an
/// OpenGL 3.3 Core context, which has Transform Feedback, 3D textures, and vertex-shader texture
/// sampling but no compute shaders. Support is only declared after resolving the GL 3.3 entry
/// points, linking a trivial transform-feedback program, and completing a one-point capture
/// round-trip.
/// </summary>
public sealed unsafe class GpuCapabilities
{
    private const string ProbeVertexSource =
        "#version 330 core\n" +
        "layout(location = 0) in vec4 aPos;\n" +
        "out vec4 oPos;\n" +
        "void main() { oPos = aPos * 2.0; }\n";

    private const string ProbeFragmentSource =
        "#version 330 core\n" +
        "out vec4 fragColor;\n" +
        "void main() { fragColor = vec4(1.0); }\n";

    public bool TransformFeedbackSupported { get; private set; }

    /// <summary>Human-readable reason the GPU backend is unavailable, or null when supported.</summary>
    public string? UnavailableReason { get; private set; }

    /// <summary>Version reported by <see cref="Rlgl.GetVersion"/> for Raylib's GL backend.</summary>
    public string ContextVersion { get; private set; } = "";

    public string VersionString { get; private set; } = "";

    public string Renderer { get; private set; } = "";

    public string Vendor { get; private set; } = "";

    public int Major { get; private set; }

    public int Minor { get; private set; }

    public int Max3DTextureSize { get; private set; }

    public int MaxTransformFeedbackInterleavedComponents { get; private set; }

    public int MaxTransformFeedbackSeparateAttribs { get; private set; }

    public int MaxVertexTextureImageUnits { get; private set; }

    /// <summary>Short status string for the control panel and performance HUD.</summary>
    public string Summary
    {
        get
        {
            if (Major == 0 && Minor == 0)
            {
                return "unavailable";
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                TransformFeedbackSupported
                    ? "OpenGL {0}.{1} transform feedback"
                    : "OpenGL {0}.{1} (no transform feedback)",
                Major,
                Minor);
        }
    }

    public static GpuCapabilities Probe()
    {
        var capabilities = new GpuCapabilities();
        if (!Raylib.IsWindowReady())
        {
            capabilities.UnavailableReason = "no active OpenGL context";
            return capabilities;
        }

        capabilities.ContextVersion = Rlgl.GetVersion().ToString();

        if (!Gl33.TryLoad())
        {
            capabilities.UnavailableReason = Gl33.LoadError ?? "OpenGL 3.3 entry points unavailable";
            return capabilities;
        }

        capabilities.VersionString = ReadString(Gl33.GlVersion);
        capabilities.Renderer = ReadString(Gl33.GlRenderer);
        capabilities.Vendor = ReadString(Gl33.GlVendor);

        if (!TryParseVersion(capabilities.VersionString, out int major, out int minor))
        {
            capabilities.UnavailableReason = $"could not parse OpenGL version '{capabilities.VersionString}'";
            return capabilities;
        }

        capabilities.Major = major;
        capabilities.Minor = minor;

        if (major < 3 || (major == 3 && minor < 3))
        {
            capabilities.UnavailableReason =
                $"OpenGL {major}.{minor} context (3.3+ required for transform feedback)";
            return capabilities;
        }

        int value = 0;
        Gl33.GetIntegerv(Gl33.GlMax3DTextureSize, &value);
        capabilities.Max3DTextureSize = value;
        value = 0;
        Gl33.GetIntegerv(Gl33.GlMaxTransformFeedbackInterleavedComponents, &value);
        capabilities.MaxTransformFeedbackInterleavedComponents = value;
        value = 0;
        Gl33.GetIntegerv(Gl33.GlMaxTransformFeedbackSeparateAttribs, &value);
        capabilities.MaxTransformFeedbackSeparateAttribs = value;
        value = 0;
        Gl33.GetIntegerv(Gl33.GlMaxVertexTextureImageUnits, &value);
        capabilities.MaxVertexTextureImageUnits = value;

        if (capabilities.Max3DTextureSize < 2)
        {
            capabilities.UnavailableReason = "3D textures are not supported";
            return capabilities;
        }

        if (capabilities.MaxTransformFeedbackInterleavedComponents < 12)
        {
            capabilities.UnavailableReason = "Transform Feedback supports fewer than 12 interleaved components";
            return capabilities;
        }

        if (capabilities.MaxVertexTextureImageUnits < 2)
        {
            capabilities.UnavailableReason = "vertex shader needs at least two texture units for SDF and curl noise";
            return capabilities;
        }

        string? failure = VerifyTransformFeedback();
        if (failure is not null)
        {
            capabilities.UnavailableReason = failure;
            return capabilities;
        }

        capabilities.TransformFeedbackSupported = true;
        return capabilities;
    }

    private static string? VerifyTransformFeedback()
    {
        DrainErrors();

        uint vertexShader = 0;
        uint fragmentShader = 0;
        uint program = 0;
        uint vao = 0;
        uint inputBuffer = 0;
        uint outputBuffer = 0;
        uint feedback = 0;

        try
        {
            vertexShader = CompileShader(Gl33.GlVertexShader, ProbeVertexSource, out string vertexLog);
            if (vertexShader == 0)
            {
                return string.IsNullOrWhiteSpace(vertexLog)
                    ? "trivial transform-feedback vertex shader failed to compile"
                    : $"trivial transform-feedback vertex shader failed to compile: {vertexLog}";
            }

            fragmentShader = CompileShader(Gl33.GlFragmentShader, ProbeFragmentSource, out string fragmentLog);
            if (fragmentShader == 0)
            {
                return string.IsNullOrWhiteSpace(fragmentLog)
                    ? "trivial transform-feedback fragment shader failed to compile"
                    : $"trivial transform-feedback fragment shader failed to compile: {fragmentLog}";
            }

            program = Gl33.CreateProgram();
            if (program == 0)
            {
                return "glCreateProgram returned 0";
            }

            Gl33.AttachShader(program, vertexShader);
            Gl33.AttachShader(program, fragmentShader);

            IntPtr varyingNamePtr = Marshal.StringToHGlobalAnsi("oPos");
            try
            {
                byte* varyingName = (byte*)varyingNamePtr;
                Gl33.TransformFeedbackVaryings(program, 1, &varyingName, Gl33.GlInterleavedAttribs);
            }
            finally
            {
                Marshal.FreeHGlobal(varyingNamePtr);
            }

            Gl33.LinkProgram(program);
            int status = 0;
            Gl33.GetProgramiv(program, Gl33.GlLinkStatus, &status);
            if (status == 0)
            {
                string log = ReadProgramLog(program);
                return string.IsNullOrWhiteSpace(log)
                    ? "trivial transform-feedback program failed to link"
                    : $"trivial transform-feedback program failed to link: {log}";
            }

            Gl33.GenVertexArrays(1, &vao);
            Gl33.BindVertexArray(vao);
            Gl33.GenBuffers(1, &inputBuffer);
            Gl33.GenBuffers(1, &outputBuffer);

            float* input = stackalloc float[4];
            input[0] = 1f;
            input[1] = 2f;
            input[2] = 3f;
            input[3] = 4f;

            Gl33.BindBuffer(Gl33.GlArrayBuffer, inputBuffer);
            Gl33.BufferData(Gl33.GlArrayBuffer, 16, input, Gl33.GlStaticDraw);
            Gl33.EnableVertexAttribArray(0);
            Gl33.VertexAttribPointer(0, 4, Gl33.GlFloat, 0, 0, null);

            Gl33.BindBuffer(Gl33.GlArrayBuffer, outputBuffer);
            Gl33.BufferData(Gl33.GlArrayBuffer, 16, null, Gl33.GlDynamicDraw);

            // Transform feedback buffer bindings live on the transform feedback object, so the
            // object must be bound before BindBufferBase.
            Gl33.GenTransformFeedbacks(1, &feedback);
            Gl33.BindTransformFeedback(Gl33.GlTransformFeedback, feedback);
            Gl33.BindBufferBase(Gl33.GlTransformFeedbackBuffer, 0, outputBuffer);
            Gl33.UseProgram(program);

            Gl33.Enable(Gl33.GlRasterizerDiscard);
            Gl33.BeginTransformFeedback(Gl33.GlPoints);
            Gl33.DrawArrays(Gl33.GlPoints, 0, 1);
            Gl33.EndTransformFeedback();
            Gl33.Disable(Gl33.GlRasterizerDiscard);
            Gl33.UseProgram(0);

            float* result = stackalloc float[4];
            result[0] = result[1] = result[2] = result[3] = 0f;
            Gl33.BindBuffer(Gl33.GlArrayBuffer, outputBuffer);
            Gl33.GetBufferSubData(Gl33.GlArrayBuffer, 0, 16, result);

            uint error = Gl33.GetError();
            if (error != Gl33.GlNoError)
            {
                return $"transform feedback capture raised GL error 0x{error:X}";
            }

            const float tolerance = 1e-4f;
            if (MathF.Abs(result[0] - 2f) > tolerance ||
                MathF.Abs(result[1] - 4f) > tolerance ||
                MathF.Abs(result[2] - 6f) > tolerance ||
                MathF.Abs(result[3] - 8f) > tolerance)
            {
                return "transform feedback capture round-trip produced unexpected values";
            }

            return null;
        }
        finally
        {
            Gl33.UseProgram(0);
            Gl33.Disable(Gl33.GlRasterizerDiscard);
            Gl33.BindBuffer(Gl33.GlArrayBuffer, 0);
            Gl33.BindBufferBase(Gl33.GlTransformFeedbackBuffer, 0, 0);
            Gl33.BindTransformFeedback(Gl33.GlTransformFeedback, 0);
            Gl33.BindVertexArray(0);

            if (feedback != 0)
            {
                Gl33.DeleteTransformFeedbacks(1, &feedback);
            }

            if (inputBuffer != 0)
            {
                Gl33.DeleteBuffers(1, &inputBuffer);
            }

            if (outputBuffer != 0)
            {
                Gl33.DeleteBuffers(1, &outputBuffer);
            }

            if (vao != 0)
            {
                Gl33.DeleteVertexArrays(1, &vao);
            }

            if (program != 0)
            {
                Gl33.DeleteProgram(program);
            }

            if (vertexShader != 0)
            {
                Gl33.DeleteShader(vertexShader);
            }

            if (fragmentShader != 0)
            {
                Gl33.DeleteShader(fragmentShader);
            }

            DrainErrors();
        }
    }

    private static uint CompileShader(uint type, string source, out string log)
    {
        log = "";
        IntPtr sourcePtr = Marshal.StringToHGlobalAnsi(source);
        uint shader = Gl33.CreateShader(type);
        if (shader == 0)
        {
            log = "glCreateShader returned 0";
            Marshal.FreeHGlobal(sourcePtr);
            return 0;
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
                log = ReadShaderLog(shader);
                Gl33.DeleteShader(shader);
                return 0;
            }

            return shader;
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

    private static void DrainErrors()
    {
        for (int i = 0; i < 32; i++)
        {
            if (Gl33.GetError() == Gl33.GlNoError)
            {
                return;
            }
        }
    }

    private static string ReadString(uint name)
    {
        byte* pointer = Gl33.GetString(name);
        return pointer is null ? "" : Marshal.PtrToStringAnsi((nint)pointer) ?? "";
    }

    private static bool TryParseVersion(string version, out int major, out int minor)
    {
        major = 0;
        minor = 0;
        int index = 0;
        while (index < version.Length && !char.IsDigit(version[index]))
        {
            index++;
        }

        int start = index;
        while (index < version.Length && char.IsDigit(version[index]))
        {
            index++;
        }

        if (start == index ||
            !int.TryParse(version.AsSpan(start, index - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out major))
        {
            return false;
        }

        if (index >= version.Length || version[index] != '.')
        {
            return false;
        }

        index++;
        start = index;
        while (index < version.Length && char.IsDigit(version[index]))
        {
            index++;
        }

        return start != index &&
               int.TryParse(version.AsSpan(start, index - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out minor);
    }
}
