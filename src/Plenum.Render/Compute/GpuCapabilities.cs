using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace Plenum.Render.Compute;

/// <summary>
/// Runtime OpenGL capability probe for the compute-shader particle backend. Raylib creates an
/// OpenGL 3.3 context by default; compute shaders and SSBOs require 4.3+, so the probe reports the
/// actual context version and only declares support after loading the 4.3 entry points and
/// compiling/linking a trivial compute shader.
/// </summary>
public sealed unsafe class GpuCapabilities
{
    private const uint GlVendor = 0x1F00;
    private const uint GlRenderer = 0x1F01;
    private const uint GlVersion = 0x1F02;
    private const uint GlComputeShader = 0x91B9;
    private const uint GlCompileStatus = 0x8B81;
    private const uint GlLinkStatus = 0x8B82;
    private const uint GlInfoLogLength = 0x8B84;
    private const uint GlMaxComputeWorkGroupCount = 0x91BE;
    private const uint GlMaxComputeWorkGroupSize = 0x91BF;
    private const uint GlMaxComputeWorkGroupInvocations = 0x90EB;
    private const uint GlMaxShaderStorageBlockSize = 0x90DE;
    private const uint GlMaxShaderStorageBufferBindings = 0x90DD;

    private const string ProbeComputeSource =
        "#version 430 core\n" +
        "layout(local_size_x = 1) in;\n" +
        "layout(std430, binding = 0) buffer ProbeBuffer { float value; };\n" +
        "void main() { value += 1.0; }\n";

    public bool ComputeShaderSupported { get; private set; }

    /// <summary>Human-readable reason compute shaders are unavailable, or null when supported.</summary>
    public string? UnavailableReason { get; private set; }

    /// <summary>Version reported by <see cref="Rlgl.GetVersion"/> for Raylib's GL backend.</summary>
    public string ContextVersion { get; private set; } = "";

    public string VersionString { get; private set; } = "";

    public string Renderer { get; private set; } = "";

    public string Vendor { get; private set; } = "";

    public int Major { get; private set; }

    public int Minor { get; private set; }

    public int MaxComputeWorkGroupInvocations { get; private set; }

    public int MaxComputeWorkGroupSizeX { get; private set; }

    public int MaxComputeWorkGroupSizeY { get; private set; }

    public int MaxComputeWorkGroupSizeZ { get; private set; }

    public int MaxComputeWorkGroupCountX { get; private set; }

    public int MaxComputeWorkGroupCountY { get; private set; }

    public int MaxComputeWorkGroupCountZ { get; private set; }

    public long MaxShaderStorageBlockSize { get; private set; }

    public int MaxShaderStorageBufferBindings { get; private set; }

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
                ComputeShaderSupported ? "OpenGL {0}.{1} compute" : "OpenGL {0}.{1} (no compute)",
                Major,
                Minor);
        }
    }

    public static unsafe GpuCapabilities Probe()
    {
        var capabilities = new GpuCapabilities();
        if (!Raylib.IsWindowReady())
        {
            capabilities.UnavailableReason = "no active OpenGL context";
            return capabilities;
        }

        capabilities.ContextVersion = Rlgl.GetVersion().ToString();

        GlGetString? getString = GetProc<GlGetString>("glGetString");
        if (getString is null)
        {
            capabilities.UnavailableReason = "glGetString entry point not available";
            return capabilities;
        }

        capabilities.VersionString = ReadString(getString, GlVersion);
        capabilities.Renderer = ReadString(getString, GlRenderer);
        capabilities.Vendor = ReadString(getString, GlVendor);

        if (!TryParseVersion(capabilities.VersionString, out int major, out int minor))
        {
            capabilities.UnavailableReason = $"could not parse OpenGL version '{capabilities.VersionString}'";
            return capabilities;
        }

        capabilities.Major = major;
        capabilities.Minor = minor;

        if (major < 4 || (major == 4 && minor < 3))
        {
            capabilities.UnavailableReason =
                $"OpenGL {major}.{minor} context (4.3+ required for compute shaders)";
            return capabilities;
        }

        GlCreateShader? createShader = GetProc<GlCreateShader>("glCreateShader");
        GlShaderSource? shaderSource = GetProc<GlShaderSource>("glShaderSource");
        GlCompileShader? compileShader = GetProc<GlCompileShader>("glCompileShader");
        GlGetShaderiv? getShaderiv = GetProc<GlGetShaderiv>("glGetShaderiv");
        GlGetShaderInfoLog? getShaderInfoLog = GetProc<GlGetShaderInfoLog>("glGetShaderInfoLog");
        GlDeleteShader? deleteShader = GetProc<GlDeleteShader>("glDeleteShader");
        GlCreateProgram? createProgram = GetProc<GlCreateProgram>("glCreateProgram");
        GlAttachShader? attachShader = GetProc<GlAttachShader>("glAttachShader");
        GlLinkProgram? linkProgram = GetProc<GlLinkProgram>("glLinkProgram");
        GlGetProgramiv? getProgramiv = GetProc<GlGetProgramiv>("glGetProgramiv");
        GlGetProgramInfoLog? getProgramInfoLog = GetProc<GlGetProgramInfoLog>("glGetProgramInfoLog");
        GlDeleteProgram? deleteProgram = GetProc<GlDeleteProgram>("glDeleteProgram");

        if (createShader is null || shaderSource is null || compileShader is null || getShaderiv is null ||
            deleteShader is null || createProgram is null || attachShader is null || linkProgram is null ||
            getProgramiv is null || deleteProgram is null)
        {
            capabilities.UnavailableReason = "OpenGL 4.3 compute shader entry points could not be resolved";
            return capabilities;
        }

        string? failure = VerifyComputeShader(
            createShader,
            shaderSource,
            compileShader,
            getShaderiv,
            getShaderInfoLog,
            deleteShader,
            createProgram,
            attachShader,
            linkProgram,
            getProgramiv,
            getProgramInfoLog,
            deleteProgram);
        if (failure is not null)
        {
            capabilities.UnavailableReason = failure;
            return capabilities;
        }

        ReadLimits(capabilities);
        capabilities.ComputeShaderSupported = true;
        return capabilities;
    }

    private static unsafe string? VerifyComputeShader(
        GlCreateShader createShader,
        GlShaderSource shaderSource,
        GlCompileShader compileShader,
        GlGetShaderiv getShaderiv,
        GlGetShaderInfoLog? getShaderInfoLog,
        GlDeleteShader deleteShader,
        GlCreateProgram createProgram,
        GlAttachShader attachShader,
        GlLinkProgram linkProgram,
        GlGetProgramiv getProgramiv,
        GlGetProgramInfoLog? getProgramInfoLog,
        GlDeleteProgram deleteProgram)
    {
        IntPtr sourcePtr = Marshal.StringToHGlobalAnsi(ProbeComputeSource);
        uint shader = 0;
        uint program = 0;
        try
        {
            byte* source = (byte*)sourcePtr;
            shader = createShader(GlComputeShader);
            if (shader == 0)
            {
                return "glCreateShader(GL_COMPUTE_SHADER) returned 0";
            }

            shaderSource(shader, 1, &source, null);
            compileShader(shader);

            int status = 0;
            getShaderiv(shader, GlCompileStatus, &status);
            if (status == 0)
            {
                string log = ReadShaderLog(getShaderInfoLog, getShaderiv, shader);
                return string.IsNullOrWhiteSpace(log)
                    ? "trivial compute shader failed to compile"
                    : $"trivial compute shader failed to compile: {log}";
            }

            program = createProgram();
            if (program == 0)
            {
                return "glCreateProgram returned 0";
            }

            attachShader(program, shader);
            linkProgram(program);
            status = 0;
            getProgramiv(program, GlLinkStatus, &status);
            if (status == 0)
            {
                string log = ReadProgramLog(getProgramInfoLog, getProgramiv, program);
                return string.IsNullOrWhiteSpace(log)
                    ? "trivial compute program failed to link"
                    : $"trivial compute program failed to link: {log}";
            }

            return null;
        }
        finally
        {
            if (program != 0)
            {
                deleteProgram(program);
            }

            if (shader != 0)
            {
                deleteShader(shader);
            }

            Marshal.FreeHGlobal(sourcePtr);
        }
    }

    private static unsafe string ReadShaderLog(GlGetShaderInfoLog? getLog, GlGetShaderiv getIv, uint shader)
    {
        if (getLog is null)
        {
            return "";
        }

        int length = 0;
        getIv(shader, GlInfoLogLength, &length);
        if (length <= 1)
        {
            return "";
        }

        byte[] buffer = new byte[Math.Min(length, 4096)];
        fixed (byte* pointer = buffer)
        {
            getLog(shader, buffer.Length, &length, pointer);
        }

        return System.Text.Encoding.ASCII.GetString(buffer, 0, Math.Clamp(length - 1, 0, buffer.Length)).Trim();
    }

    private static unsafe string ReadProgramLog(GlGetProgramInfoLog? getLog, GlGetProgramiv getIv, uint program)
    {
        if (getLog is null)
        {
            return "";
        }

        int length = 0;
        getIv(program, GlInfoLogLength, &length);
        if (length <= 1)
        {
            return "";
        }

        byte[] buffer = new byte[Math.Min(length, 4096)];
        fixed (byte* pointer = buffer)
        {
            getLog(program, buffer.Length, &length, pointer);
        }

        return System.Text.Encoding.ASCII.GetString(buffer, 0, Math.Clamp(length - 1, 0, buffer.Length)).Trim();
    }

    private static unsafe void ReadLimits(GpuCapabilities capabilities)
    {
        GlGetIntegerv? getIntegerv = GetProc<GlGetIntegerv>("glGetIntegerv");
        if (getIntegerv is null)
        {
            return;
        }

        int value = 0;
        getIntegerv(GlMaxComputeWorkGroupInvocations, &value);
        capabilities.MaxComputeWorkGroupInvocations = value;
        value = 0;
        getIntegerv(GlMaxShaderStorageBufferBindings, &value);
        capabilities.MaxShaderStorageBufferBindings = value;
        value = 0;
        getIntegerv(GlMaxShaderStorageBlockSize, &value);
        capabilities.MaxShaderStorageBlockSize = value;

        GlGetIntegeriV? getIntegeriV = GetProc<GlGetIntegeriV>("glGetIntegeri_v");
        if (getIntegeriV is null)
        {
            return;
        }

        int[] sizes = new int[3];
        int[] counts = new int[3];
        for (uint axis = 0; axis < 3; axis++)
        {
            fixed (int* pointer = sizes)
            {
                getIntegeriV(GlMaxComputeWorkGroupSize, axis, pointer + axis);
            }

            fixed (int* pointer = counts)
            {
                getIntegeriV(GlMaxComputeWorkGroupCount, axis, pointer + axis);
            }
        }

        capabilities.MaxComputeWorkGroupSizeX = sizes[0];
        capabilities.MaxComputeWorkGroupSizeY = sizes[1];
        capabilities.MaxComputeWorkGroupSizeZ = sizes[2];
        capabilities.MaxComputeWorkGroupCountX = counts[0];
        capabilities.MaxComputeWorkGroupCountY = counts[1];
        capabilities.MaxComputeWorkGroupCountZ = counts[2];
    }

    private static unsafe T? GetProc<T>(string name) where T : Delegate
    {
        IntPtr namePtr = Marshal.StringToHGlobalAnsi(name);
        try
        {
            void* pointer = Rlgl.GetProcAddress((sbyte*)namePtr);
            return pointer is null ? null : Marshal.GetDelegateForFunctionPointer<T>((nint)pointer);
        }
        finally
        {
            Marshal.FreeHGlobal(namePtr);
        }
    }

    private static unsafe string ReadString(GlGetString getString, uint name)
    {
        byte* pointer = getString(name);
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

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte* GlGetString(uint name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGetIntegerv(uint name, int* data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGetIntegeriV(uint name, uint index, int* data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint GlCreateShader(uint type);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlShaderSource(uint shader, int count, byte** strings, int* length);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlCompileShader(uint shader);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGetShaderiv(uint shader, uint name, int* parameters);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGetShaderInfoLog(uint shader, int bufferSize, int* length, byte* infoLog);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlDeleteShader(uint shader);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint GlCreateProgram();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlAttachShader(uint program, uint shader);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlLinkProgram(uint program);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGetProgramiv(uint program, uint name, int* parameters);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGetProgramInfoLog(uint program, int bufferSize, int* length, byte* infoLog);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlDeleteProgram(uint program);
}
