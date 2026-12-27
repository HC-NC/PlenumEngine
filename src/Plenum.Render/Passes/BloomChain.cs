using System;

namespace Plenum.Render.Passes;

/// <summary>Half-resolution and quarter-resolution ping-pong targets used by the bloom blur passes.</summary>
public sealed class BloomChain : IDisposable
{
    private bool _disposed;

    public BloomChain(int width, int height)
    {
        int halfWidth = Math.Max(1, width / 2);
        int halfHeight = Math.Max(1, height / 2);
        int quarterWidth = Math.Max(1, width / 4);
        int quarterHeight = Math.Max(1, height / 4);

        Half = new SceneTarget(halfWidth, halfHeight);
        HalfScratch = new SceneTarget(halfWidth, halfHeight);
        Quarter = new SceneTarget(quarterWidth, quarterHeight);
        QuarterScratch = new SceneTarget(quarterWidth, quarterHeight);
    }

    /// <summary>Half-resolution bloom result (after horizontal and vertical blur).</summary>
    public SceneTarget Half { get; }

    /// <summary>Quarter-resolution bloom result (after horizontal and vertical blur).</summary>
    public SceneTarget Quarter { get; }

    internal SceneTarget HalfScratch { get; }

    internal SceneTarget QuarterScratch { get; }

    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int halfWidth = Math.Max(1, width / 2);
        int halfHeight = Math.Max(1, height / 2);
        int quarterWidth = Math.Max(1, width / 4);
        int quarterHeight = Math.Max(1, height / 4);

        Half.Resize(halfWidth, halfHeight);
        HalfScratch.Resize(halfWidth, halfHeight);
        Quarter.Resize(quarterWidth, quarterHeight);
        QuarterScratch.Resize(quarterWidth, quarterHeight);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Half.Dispose();
        HalfScratch.Dispose();
        Quarter.Dispose();
        QuarterScratch.Dispose();
    }
}
