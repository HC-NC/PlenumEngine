using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace Plenum.Render.Compute;

/// <summary>
/// Runtime-resolved OpenGL 3.3 Core entry points used by the transform-feedback particle backend.
/// Raylib's rlgl bindings do not expose transform feedback, 3D textures, or buffer readback, so
/// these are fetched once with <see cref="Rlgl.GetProcAddress"/>.
/// </summary>
public sealed unsafe class Gl33
{
    // Primitive / pipeline state
    public const uint GlPoints = 0x0000;
    public const uint GlFloat = 0x1406;
    public const uint GlNoError = 0;

    // Buffers
    public const uint GlArrayBuffer = 0x8892;
    public const uint GlDynamicDraw = 0x88E8;
    public const uint GlStaticDraw = 0x88E4;
    public const uint GlTransformFeedbackBuffer = 0x8C8E;

    // Transform feedback
    public const uint GlTransformFeedback = 0x8E22;
    public const uint GlRasterizerDiscard = 0x8C89;
    public const uint GlInterleavedAttribs = 0x8C8C;

    // Textures
    public const uint GlTexture3D = 0x806F;
    public const uint GlTexture0 = 0x84C0;
    public const uint GlR32F = 0x822E;
    public const uint GlRgba16F = 0x881A;
    public const uint GlRed = 0x1903;
    public const uint GlRgba = 0x1908;
    public const uint GlLinear = 0x2601;
    public const uint GlClampToEdge = 0x812F;
    public const uint GlTextureMinFilter = 0x2801;
    public const uint GlTextureMagFilter = 0x2800;
    public const uint GlTextureWrapS = 0x2802;
    public const uint GlTextureWrapT = 0x2803;
    public const uint GlTextureWrapR = 0x8072;
    public const uint GlUnpackAlignment = 0x0CF5;

    // Shaders / programs
    public const uint GlVertexShader = 0x8B31;
    public const uint GlFragmentShader = 0x8B30;
    public const uint GlCompileStatus = 0x8B81;
    public const uint GlLinkStatus = 0x8B82;
    public const uint GlInfoLogLength = 0x8B84;

    // Limits / queries
    public const uint GlVersion = 0x1F02;
    public const uint GlRenderer = 0x1F01;
    public const uint GlVendor = 0x1F00;
    public const uint GlMax3DTextureSize = 0x8073;
    public const uint GlMaxTransformFeedbackInterleavedComponents = 0x8C8A;
    public const uint GlMaxTransformFeedbackSeparateAttribs = 0x8C8B;
    public const uint GlMaxVertexTextureImageUnits = 0x8B4C;

    private static bool _attempted;

    public static bool IsLoaded { get; private set; }

    public static string? LoadError { get; private set; }

    public static GlEnable Enable { get; private set; } = null!;
    public static GlDisable Disable { get; private set; } = null!;
    public static GlGetIntegerv GetIntegerv { get; private set; } = null!;
    public static GlGetString GetString { get; private set; } = null!;
    public static GlGetError GetError { get; private set; } = null!;
    public static GlDrawArrays DrawArrays { get; private set; } = null!;
    public static GlUseProgram UseProgram { get; private set; } = null!;
    public static GlGetUniformLocation GetUniformLocation { get; private set; } = null!;
    public static GlUniform1f Uniform1f { get; private set; } = null!;
    public static GlUniform1i Uniform1i { get; private set; } = null!;
    public static GlUniform3f Uniform3f { get; private set; } = null!;
    public static GlUniform4f Uniform4f { get; private set; } = null!;

    public static GlGenVertexArrays GenVertexArrays { get; private set; } = null!;
    public static GlBindVertexArray BindVertexArray { get; private set; } = null!;
    public static GlDeleteVertexArrays DeleteVertexArrays { get; private set; } = null!;
    public static GlEnableVertexAttribArray EnableVertexAttribArray { get; private set; } = null!;
    public static GlVertexAttribPointer VertexAttribPointer { get; private set; } = null!;
    public static GlVertexAttribDivisor VertexAttribDivisor { get; private set; } = null!;

    public static GlGenBuffers GenBuffers { get; private set; } = null!;
    public static GlDeleteBuffers DeleteBuffers { get; private set; } = null!;
    public static GlBindBuffer BindBuffer { get; private set; } = null!;
    public static GlBufferData BufferData { get; private set; } = null!;
    public static GlBufferSubData BufferSubData { get; private set; } = null!;
    public static GlGetBufferSubData GetBufferSubData { get; private set; } = null!;

    public static GlGenTransformFeedbacks GenTransformFeedbacks { get; private set; } = null!;
    public static GlDeleteTransformFeedbacks DeleteTransformFeedbacks { get; private set; } = null!;
    public static GlBindTransformFeedback BindTransformFeedback { get; private set; } = null!;
    public static GlBeginTransformFeedback BeginTransformFeedback { get; private set; } = null!;
    public static GlEndTransformFeedback EndTransformFeedback { get; private set; } = null!;
    public static GlTransformFeedbackVaryings TransformFeedbackVaryings { get; private set; } = null!;
    public static GlBindBufferBase BindBufferBase { get; private set; } = null!;

    public static GlGenTextures GenTextures { get; private set; } = null!;
    public static GlDeleteTextures DeleteTextures { get; private set; } = null!;
    public static GlActiveTexture ActiveTexture { get; private set; } = null!;
    public static GlBindTexture BindTexture { get; private set; } = null!;
    public static GlTexParameteri TexParameteri { get; private set; } = null!;
    public static GlPixelStorei PixelStorei { get; private set; } = null!;
    public static GlTexImage3D TexImage3D { get; private set; } = null!;
    public static GlTexSubImage3D TexSubImage3D { get; private set; } = null!;

    public static GlCreateShader CreateShader { get; private set; } = null!;
    public static GlShaderSource ShaderSource { get; private set; } = null!;
    public static GlCompileShader CompileShader { get; private set; } = null!;
    public static GlGetShaderiv GetShaderiv { get; private set; } = null!;
    public static GlGetShaderInfoLog GetShaderInfoLog { get; private set; } = null!;
    public static GlDeleteShader DeleteShader { get; private set; } = null!;
    public static GlCreateProgram CreateProgram { get; private set; } = null!;
    public static GlAttachShader AttachShader { get; private set; } = null!;
    public static GlLinkProgram LinkProgram { get; private set; } = null!;
    public static GlGetProgramiv GetProgramiv { get; private set; } = null!;
    public static GlGetProgramInfoLog GetProgramInfoLog { get; private set; } = null!;
    public static GlDeleteProgram DeleteProgram { get; private set; } = null!;

    /// <summary>
    /// Resolves every entry point once per process. Returns false when any required function is
    /// missing; <see cref="LoadError"/> then lists the missing names.
    /// </summary>
    public static bool TryLoad()
    {
        if (_attempted)
        {
            return IsLoaded;
        }

        _attempted = true;
        var missing = new List<string>();

        T? Resolve<T>(string name)
            where T : Delegate
        {
            IntPtr namePtr = Marshal.StringToHGlobalAnsi(name);
            try
            {
                void* pointer = Rlgl.GetProcAddress((sbyte*)namePtr);
                if (pointer is null)
                {
                    missing.Add(name);
                    return null;
                }

                return Marshal.GetDelegateForFunctionPointer<T>((nint)pointer);
            }
            finally
            {
                Marshal.FreeHGlobal(namePtr);
            }
        }

        Enable = Resolve<GlEnable>("glEnable")!;
        Disable = Resolve<GlDisable>("glDisable")!;
        GetIntegerv = Resolve<GlGetIntegerv>("glGetIntegerv")!;
        GetString = Resolve<GlGetString>("glGetString")!;
        GetError = Resolve<GlGetError>("glGetError")!;
        DrawArrays = Resolve<GlDrawArrays>("glDrawArrays")!;
        UseProgram = Resolve<GlUseProgram>("glUseProgram")!;
        GetUniformLocation = Resolve<GlGetUniformLocation>("glGetUniformLocation")!;
        Uniform1f = Resolve<GlUniform1f>("glUniform1f")!;
        Uniform1i = Resolve<GlUniform1i>("glUniform1i")!;
        Uniform3f = Resolve<GlUniform3f>("glUniform3f")!;
        Uniform4f = Resolve<GlUniform4f>("glUniform4f")!;

        GenVertexArrays = Resolve<GlGenVertexArrays>("glGenVertexArrays")!;
        BindVertexArray = Resolve<GlBindVertexArray>("glBindVertexArray")!;
        DeleteVertexArrays = Resolve<GlDeleteVertexArrays>("glDeleteVertexArrays")!;
        EnableVertexAttribArray = Resolve<GlEnableVertexAttribArray>("glEnableVertexAttribArray")!;
        VertexAttribPointer = Resolve<GlVertexAttribPointer>("glVertexAttribPointer")!;
        VertexAttribDivisor = Resolve<GlVertexAttribDivisor>("glVertexAttribDivisor")!;

        GenBuffers = Resolve<GlGenBuffers>("glGenBuffers")!;
        DeleteBuffers = Resolve<GlDeleteBuffers>("glDeleteBuffers")!;
        BindBuffer = Resolve<GlBindBuffer>("glBindBuffer")!;
        BufferData = Resolve<GlBufferData>("glBufferData")!;
        BufferSubData = Resolve<GlBufferSubData>("glBufferSubData")!;
        GetBufferSubData = Resolve<GlGetBufferSubData>("glGetBufferSubData")!;

        GenTransformFeedbacks = Resolve<GlGenTransformFeedbacks>("glGenTransformFeedbacks")!;
        DeleteTransformFeedbacks = Resolve<GlDeleteTransformFeedbacks>("glDeleteTransformFeedbacks")!;
        BindTransformFeedback = Resolve<GlBindTransformFeedback>("glBindTransformFeedback")!;
        BeginTransformFeedback = Resolve<GlBeginTransformFeedback>("glBeginTransformFeedback")!;
        EndTransformFeedback = Resolve<GlEndTransformFeedback>("glEndTransformFeedback")!;
        TransformFeedbackVaryings = Resolve<GlTransformFeedbackVaryings>("glTransformFeedbackVaryings")!;
        BindBufferBase = Resolve<GlBindBufferBase>("glBindBufferBase")!;

        GenTextures = Resolve<GlGenTextures>("glGenTextures")!;
        DeleteTextures = Resolve<GlDeleteTextures>("glDeleteTextures")!;
        ActiveTexture = Resolve<GlActiveTexture>("glActiveTexture")!;
        BindTexture = Resolve<GlBindTexture>("glBindTexture")!;
        TexParameteri = Resolve<GlTexParameteri>("glTexParameteri")!;
        PixelStorei = Resolve<GlPixelStorei>("glPixelStorei")!;
        TexImage3D = Resolve<GlTexImage3D>("glTexImage3D")!;
        TexSubImage3D = Resolve<GlTexSubImage3D>("glTexSubImage3D")!;

        CreateShader = Resolve<GlCreateShader>("glCreateShader")!;
        ShaderSource = Resolve<GlShaderSource>("glShaderSource")!;
        CompileShader = Resolve<GlCompileShader>("glCompileShader")!;
        GetShaderiv = Resolve<GlGetShaderiv>("glGetShaderiv")!;
        GetShaderInfoLog = Resolve<GlGetShaderInfoLog>("glGetShaderInfoLog")!;
        DeleteShader = Resolve<GlDeleteShader>("glDeleteShader")!;
        CreateProgram = Resolve<GlCreateProgram>("glCreateProgram")!;
        AttachShader = Resolve<GlAttachShader>("glAttachShader")!;
        LinkProgram = Resolve<GlLinkProgram>("glLinkProgram")!;
        GetProgramiv = Resolve<GlGetProgramiv>("glGetProgramiv")!;
        GetProgramInfoLog = Resolve<GlGetProgramInfoLog>("glGetProgramInfoLog")!;
        DeleteProgram = Resolve<GlDeleteProgram>("glDeleteProgram")!;

        IsLoaded = missing.Count == 0;
        LoadError = IsLoaded
            ? null
            : $"missing OpenGL 3.3 entry points: {string.Join(", ", missing)}";
        return IsLoaded;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlEnable(uint capability);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDisable(uint capability);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGetIntegerv(uint name, int* data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate byte* GlGetString(uint name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate uint GlGetError();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDrawArrays(uint mode, int first, int count);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlUseProgram(uint program);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int GlGetUniformLocation(uint program, byte* name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlUniform1f(int location, float v0);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlUniform1i(int location, int v0);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlUniform3f(int location, float v0, float v1, float v2);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlUniform4f(int location, float v0, float v1, float v2, float v3);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGenVertexArrays(int count, uint* arrays);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBindVertexArray(uint array);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDeleteVertexArrays(int count, uint* arrays);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlEnableVertexAttribArray(uint index);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlVertexAttribPointer(uint index, int size, uint type, byte normalized, int stride, void* pointer);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlVertexAttribDivisor(uint index, uint divisor);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGenBuffers(int count, uint* buffers);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDeleteBuffers(int count, uint* buffers);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBindBuffer(uint target, uint buffer);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBufferData(uint target, nint size, void* data, uint usage);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBufferSubData(uint target, nint offset, nint size, void* data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGetBufferSubData(uint target, nint offset, nint size, void* data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGenTransformFeedbacks(int count, uint* ids);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDeleteTransformFeedbacks(int count, uint* ids);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBindTransformFeedback(uint target, uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBeginTransformFeedback(uint primitiveMode);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlEndTransformFeedback();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlTransformFeedbackVaryings(uint program, int count, byte** varyings, uint bufferMode);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBindBufferBase(uint target, uint index, uint buffer);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGenTextures(int count, uint* textures);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDeleteTextures(int count, uint* textures);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlActiveTexture(uint texture);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlBindTexture(uint target, uint texture);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlTexParameteri(uint target, uint name, int parameter);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlPixelStorei(uint name, int parameter);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlTexImage3D(
        uint target,
        int level,
        int internalFormat,
        int width,
        int height,
        int depth,
        int border,
        uint format,
        uint type,
        void* pixels);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlTexSubImage3D(
        uint target,
        int level,
        int xOffset,
        int yOffset,
        int zOffset,
        int width,
        int height,
        int depth,
        uint format,
        uint type,
        void* pixels);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate uint GlCreateShader(uint type);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlShaderSource(uint shader, int count, byte** strings, int* length);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlCompileShader(uint shader);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGetShaderiv(uint shader, uint name, int* parameters);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGetShaderInfoLog(uint shader, int bufferSize, int* length, byte* infoLog);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDeleteShader(uint shader);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate uint GlCreateProgram();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlAttachShader(uint program, uint shader);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlLinkProgram(uint program);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGetProgramiv(uint program, uint name, int* parameters);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlGetProgramInfoLog(uint program, int bufferSize, int* length, byte* infoLog);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void GlDeleteProgram(uint program);
}
