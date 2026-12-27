using System;
using Raylib_cs;

namespace Plenum.Render.Passes;

/// <summary>A resizable offscreen colour+depth render target backed by a Raylib RenderTexture2D.</summary>
public sealed class SceneTarget : IDisposable
{
    private bool _disposed;

    public SceneTarget(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        Target = Create(Width, Height);
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public Texture2D Texture => Target.Texture;

    internal RenderTexture2D Target { get; private set; }

    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int w = Math.Max(1, width);
        int h = Math.Max(1, height);
        if (w == Width && h == Height)
        {
            return;
        }

        Raylib.UnloadRenderTexture(Target);
        Target = Create(w, h);
        Width = w;
        Height = h;
    }

    public void Begin()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Raylib.BeginTextureMode(Target);
    }

    public void End()
    {
        Raylib.EndTextureMode();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Raylib.UnloadRenderTexture(Target);
        Target = default;
    }

    private static RenderTexture2D Create(int width, int height)
    {
        RenderTexture2D target = Raylib.LoadRenderTexture(width, height);
        if (target.Id == 0 || target.Texture.Id == 0)
        {
            throw new InvalidOperationException($"Failed to create a render texture of size {width}x{height}.");
        }

        return target;
    }
}
