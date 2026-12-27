namespace Plenum.Simulation.Backends;

/// <summary>
/// Exposes a GPU-owned particle vertex buffer so the renderer can draw the authoritative state
/// directly without reading particles back to CPU memory.
/// </summary>
public interface IGpuParticleBuffer
{
    /// <summary>OpenGL vertex buffer id of the current particle state, or 0 when unavailable.</summary>
    uint VertexBufferId { get; }

    /// <summary>Number of live particles stored in <see cref="VertexBufferId"/>.</summary>
    int VertexCount { get; }
}
