using System;
using System.Numerics;
using Plenum.Render.Gl;
using Plenum.Render.Shaders;
using Raylib_cs;

namespace Plenum.Render.Passes;

/// <summary>
/// Builds two blurred bloom levels from the scene target: threshold + separable blur at 1/2 and 1/4 resolution.
/// </summary>
public sealed class BloomPass : IDisposable
{
    private readonly ShaderProgram _thresholdShader;
    private readonly ShaderProgram _blurShader;
    private readonly uint _fullscreenVao;
    private bool _disposed;

    public BloomPass(uint fullscreenVao)
    {
        _fullscreenVao = fullscreenVao;
        _thresholdShader = new ShaderProgram("fullscreen.vs", "bloom_threshold.fs");
        _blurShader = new ShaderProgram("fullscreen.vs", "blur.fs");
    }

    public void Run(SceneTarget scene, BloomChain chain, RenderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(settings);
        ObjectDisposedException.ThrowIf(_disposed, this);

        Threshold(scene.Texture, chain.Half, settings);
        Blur(chain.Half, chain.HalfScratch, new Vector2(1f, 0f), settings);
        Blur(chain.HalfScratch, chain.Half, new Vector2(0f, 1f), settings);

        Threshold(scene.Texture, chain.Quarter, settings);
        Blur(chain.Quarter, chain.QuarterScratch, new Vector2(1f, 0f), settings);
        Blur(chain.QuarterScratch, chain.Quarter, new Vector2(0f, 1f), settings);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _thresholdShader.Dispose();
        _blurShader.Dispose();
    }

    private void Threshold(Texture2D source, SceneTarget destination, RenderSettings settings)
    {
        destination.Begin();
        PrepareFullscreenState();

        _thresholdShader.Set("uThreshold", settings.BloomThreshold);
        _thresholdShader.Set("uKnee", settings.BloomKnee);
        _thresholdShader.Set("uScene", 0);
        BindSource(source);
        _thresholdShader.Use();
        DrawFullscreen();

        UnbindSource();
        destination.End();
    }

    private void Blur(SceneTarget source, SceneTarget destination, Vector2 direction, RenderSettings settings)
    {
        destination.Begin();
        PrepareFullscreenState();

        _blurShader.Set("uTexture", 0);
        _blurShader.Set("uDirection", direction);
        _blurShader.Set("uTexelSize", new Vector2(1f / source.Width, 1f / source.Height));
        _blurShader.Set("uSpread", settings.BlurSpread);
        BindSource(source.Texture);
        _blurShader.Use();
        DrawFullscreen();

        UnbindSource();
        destination.End();
    }

    private void PrepareFullscreenState()
    {
        GlState.FlushBatch();
        GlState.SetDepthTest(false);
        GlState.SetDepthMask(false);
        GlState.SetCullEnabled(false);
        GlState.SetBlendEnabled(false);
    }

    private void DrawFullscreen()
    {
        GlState.BindVertexArray(_fullscreenVao);
        GlState.DrawArrays(0, 3);
        GlState.UnbindVertexArray();
    }

    private static void BindSource(Texture2D texture)
    {
        GlState.ActiveTextureSlot(0);
        GlState.BindTexture(texture);
    }

    private static void UnbindSource()
    {
        GlState.ActiveTextureSlot(0);
        GlState.UnbindTexture();
    }
}
