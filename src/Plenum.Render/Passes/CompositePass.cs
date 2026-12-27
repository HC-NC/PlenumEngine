using System;
using Plenum.Render.Gl;
using Plenum.Render.Shaders;
using Raylib_cs;

namespace Plenum.Render.Passes;

/// <summary>Combines the scene target with the two bloom levels and writes the final image to the backbuffer.</summary>
public sealed class CompositePass : IDisposable
{
    private readonly ShaderProgram _shader;
    private readonly uint _fullscreenVao;
    private bool _disposed;

    public CompositePass(uint fullscreenVao)
    {
        _fullscreenVao = fullscreenVao;
        _shader = new ShaderProgram("fullscreen.vs", "composite.fs");
    }

    public void Draw(SceneTarget scene, BloomChain? bloom, RenderSettings settings, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(settings);
        ObjectDisposedException.ThrowIf(_disposed, this);

        GlState.FlushBatch();
        GlState.SetDepthTest(false);
        GlState.SetDepthMask(false);
        GlState.SetCullEnabled(false);
        GlState.SetBlendEnabled(false);

        bool useBloom = settings.BloomEnabled && bloom is not null;
        Texture2D sceneTexture = scene.Texture;
        Texture2D halfTexture = useBloom ? bloom!.Half.Texture : sceneTexture;
        Texture2D quarterTexture = useBloom ? bloom!.Quarter.Texture : sceneTexture;

        float aspect = height > 0 ? (float)width / height : 1f;

        _shader.Set("uScene", 0);
        _shader.Set("uBloomHalf", 1);
        _shader.Set("uBloomQuarter", 2);
        _shader.Set("uHalfWeight", settings.BloomHalfWeight);
        _shader.Set("uQuarterWeight", settings.BloomQuarterWeight);
        _shader.Set("uUseBloom", useBloom ? 1f : 0f);
        _shader.Set("uAspect", aspect);

        GlState.ActiveTextureSlot(0);
        GlState.BindTexture(sceneTexture);
        GlState.ActiveTextureSlot(1);
        GlState.BindTexture(halfTexture);
        GlState.ActiveTextureSlot(2);
        GlState.BindTexture(quarterTexture);

        _shader.Use();
        GlState.BindVertexArray(_fullscreenVao);
        GlState.DrawArrays(0, 3);
        GlState.UnbindVertexArray();

        for (int slot = 2; slot >= 0; slot--)
        {
            GlState.ActiveTextureSlot(slot);
            GlState.UnbindTexture();
        }

        GlState.ActiveTextureSlot(0);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shader.Dispose();
    }
}
