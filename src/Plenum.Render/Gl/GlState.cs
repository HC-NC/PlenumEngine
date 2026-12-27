using Raylib_cs;

namespace Plenum.Render.Gl;

/// <summary>Thin wrappers around rlgl state and draw calls. All direct pipeline state changes go through this class.</summary>
public static class GlState
{
    public const int CullBack = 0x0405;
    public const int CullFront = 0x0404;

    public const int BlendZero = 0x0000;
    public const int BlendOne = 0x0001;
    public const int BlendSrcAlpha = 0x0302;
    public const int BlendOneMinusSrcAlpha = 0x0303;
    public const int BlendFuncAdd = 0x8006;

    public static void DrawArrays(int first, int count) => Rlgl.DrawVertexArray(first, count);

    public static void DrawArraysInstanced(int first, int count, int instanceCount) =>
        Rlgl.DrawVertexArrayInstanced(first, count, instanceCount);

    public static void SetVertexAttribDivisor(uint index, uint divisor) =>
        Rlgl.SetVertexAttributeDivisor(index, (int)divisor);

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

    public static void SetBlendFactors(int sourceFactor, int destinationFactor, int equation)
    {
        // rlSetBlendFactors only records the requested factors; switching to RL_BLEND_CUSTOM is
        // what actually uploads them to OpenGL.
        Rlgl.SetBlendFactors(sourceFactor, destinationFactor, equation);
        Rlgl.SetBlendMode(BlendMode.Custom);
    }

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
}
