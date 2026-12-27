using System;
using System.Runtime.InteropServices;
using System.Text;
using Raylib_cs;

namespace Plenum.Render.Gl;

/// <summary>
/// Thin wrappers around rlgl plus the few GL entry points rlgl does not expose (draw calls and
/// per-instance attribute divisors). All direct state changes go through this class.
/// </summary>
public static unsafe class GlState
{
    public const int Triangles = 0x0004;

    public const int CullBack = 0x0405;
    public const int CullFront = 0x0404;

    public const int BlendZero = 0x0000;
    public const int BlendOne = 0x0001;
    public const int BlendSrcAlpha = 0x0302;
    public const int BlendOneMinusSrcAlpha = 0x0303;
    public const int BlendFuncAdd = 0x8006;

    private static readonly DrawArraysFn? DrawArraysFnPtr = LoadDrawArrays();
    private static readonly DrawArraysInstancedFn? DrawArraysInstancedFnPtr = LoadDrawArraysInstanced();
    private static readonly VertexAttribDivisorFn? VertexAttribDivisorFnPtr = LoadVertexAttribDivisor();

    public static bool InstancingAvailable => DrawArraysInstancedFnPtr is not null && VertexAttribDivisorFnPtr is not null;

    public static void DrawArrays(int first, int count)
    {
        if (DrawArraysFnPtr is null)
        {
            throw new InvalidOperationException("glDrawArrays is not available in the current OpenGL context.");
        }

        DrawArraysFnPtr(Triangles, first, count);
    }

    public static void DrawArraysInstanced(int first, int count, int instanceCount)
    {
        if (DrawArraysInstancedFnPtr is null)
        {
            throw new InvalidOperationException("glDrawArraysInstanced is not available in the current OpenGL context.");
        }

        DrawArraysInstancedFnPtr(Triangles, first, count, instanceCount);
    }

    public static void SetVertexAttribDivisor(uint index, uint divisor)
    {
        if (VertexAttribDivisorFnPtr is null)
        {
            throw new InvalidOperationException("glVertexAttribDivisor is not available in the current OpenGL context.");
        }

        VertexAttribDivisorFnPtr(index, divisor);
    }

    public static void SetDepthTest(bool enabled)
    {
        if (enabled)
        {
            Rlgl.EnableDepthTest();
        }
        else
        {
            Rlgl.DisableDepthTest();
        }
    }

    public static void SetDepthMask(bool enabled)
    {
        if (enabled)
        {
            Rlgl.EnableDepthMask();
        }
        else
        {
            Rlgl.DisableDepthMask();
        }
    }

    public static void SetCullEnabled(bool enabled)
    {
        if (enabled)
        {
            Rlgl.EnableBackfaceCulling();
        }
        else
        {
            Rlgl.DisableBackfaceCulling();
        }
    }

    public static void SetCullFace(int mode) => Rlgl.SetCullFace(mode);

    public static void SetBlendEnabled(bool enabled)
    {
        if (enabled)
        {
            Rlgl.EnableColorBlend();
        }
        else
        {
            Rlgl.DisableColorBlend();
        }
    }

    public static void SetBlendFactors(int sourceFactor, int destinationFactor, int equation) =>
        Rlgl.SetBlendFactors(sourceFactor, destinationFactor, equation);

    public static void UseShader(Shader shader) => Rlgl.EnableShader(shader.Id);

    public static void DisableShader() => Rlgl.DisableShader();

    public static void BindVertexArray(uint vertexArrayId) => Rlgl.EnableVertexArray(vertexArrayId);

    public static void UnbindVertexArray() => Rlgl.DisableVertexArray();

    public static void ActiveTextureSlot(int slot) => Rlgl.ActiveTextureSlot(slot);

    public static void BindTexture(Texture2D texture) => Rlgl.EnableTexture(texture.Id);

    public static void UnbindTexture() => Rlgl.DisableTexture();

    public static void FlushBatch() => Rlgl.DrawRenderBatchActive();

    /// <summary>Restores the fixed-function state Raylib expects before drawing 2D overlays or the next pass.</summary>
    public static void ResetForOverlay()
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableVertexArray();
        Rlgl.DisableShader();
        Rlgl.EnableDepthTest();
        Rlgl.EnableDepthMask();
        Rlgl.EnableBackfaceCulling();
        Rlgl.SetCullFace(CullBack);
        Rlgl.EnableColorBlend();
        Rlgl.SetBlendFactors(BlendSrcAlpha, BlendOneMinusSrcAlpha, BlendFuncAdd);
        Rlgl.SetBlendMode(BlendMode.Alpha);
    }

    private static IntPtr GetProc(string name)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* pointer = bytes)
        {
            return (IntPtr)Rlgl.GetProcAddress((sbyte*)pointer);
        }
    }

    private static DrawArraysFn? LoadDrawArrays()
    {
        IntPtr pointer = GetProc("glDrawArrays");
        return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<DrawArraysFn>(pointer);
    }

    private static DrawArraysInstancedFn? LoadDrawArraysInstanced()
    {
        IntPtr pointer = GetProc("glDrawArraysInstanced");
        return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<DrawArraysInstancedFn>(pointer);
    }

    private static VertexAttribDivisorFn? LoadVertexAttribDivisor()
    {
        IntPtr pointer = GetProc("glVertexAttribDivisor");
        return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<VertexAttribDivisorFn>(pointer);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DrawArraysFn(int mode, int first, int count);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DrawArraysInstancedFn(int mode, int first, int count, int instanceCount);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void VertexAttribDivisorFn(uint index, uint divisor);
}
